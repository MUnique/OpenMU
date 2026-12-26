// <copyright file="IllusionTempleContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

using System.Collections.Concurrent;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The context of an illusion temple game.
/// </summary>
/// <remarks>
/// An illusion temple event works like that:
///   Up to 10 players enter one of the six temples (maps 45 to 50), each temple covering its own
///   character level bracket. Unlike the other mini games, this one is team based and player versus
///   player: the participants are split into two teams which fight each other for the whole match.
///
///   A "Stone Statue" (NPC 380) holds the holy relic - only one is up at a time, randomly picked from
///   a pool of possible positions on the map.
///   * A player talks to the statue and becomes the relic's carrier; the statue breaks and disappears.
///   * The carrier is announced to everyone in the temple, so both teams know whom to chase.
///   * Carrying the relic to his own team's item storage (NPC 383 for the allied forces, 384 for the
///     illusion forces) scores a point for the carrier's team and spawns the next statue.
///   * When the carrier dies or leaves the event, the relic is dropped on the ground and can be picked
///     up again by anyone.
/// The game has a time limit. When it's up, the team with more points wins.
/// While the game is running, the clients get a cyclic state update with the remaining time, the
/// points of both teams and the positions of the own team's members.
///
/// After the game ended, the players get their rewards:
///
/// Experience:
///   Each player receives experience, which is reported back in the result packet, so that the client
///   can show it in the score board next to the player's name, team and class.
/// Items:
///   The winners request their reward explicitly after the result has been shown, and it's usually
///   granted as an item drop.
///
/// Additionally, four special skills (210 to 213 - Order of Protection, Restraint, Tracking and
/// Weaken) can only be used inside this event. They are not paid with mana, but with an own pool of
/// skill points which is tracked per player and reported to the client separately.
/// </remarks>
public sealed class IllusionTempleContext : MiniGameContext
{
    /// <summary>
    /// The number of the stone statue, which holds the sacred relic during a match.
    /// </summary>
    private const short StatueNPC = 380;

    /// <summary>
    /// The item group of the sacred relic ("Cursed Castle Water").
    /// </summary>
    private const byte RelicItemGroup = 14;

    /// <summary>
    /// The item number of the sacred relic ("Cursed Castle Water").
    /// </summary>
    private const short RelicItemNumber = 64;

    /// <summary>
    /// The lowest NPC number of the roaming "Illusion Sorc. Spirit" arena monsters, across all temples.
    /// </summary>
    private const short ArenaMonsterRangeStart = 386;

    /// <summary>
    /// The highest NPC number of the roaming "Illusion Sorc. Spirit" arena monsters, across all temples.
    /// </summary>
    private const short ArenaMonsterRangeEnd = 403;

    /// <summary>
    /// The skill points a player starts a match with.
    /// </summary>
    private const byte InitialSkillPoints = 10;

    /// <summary>
    /// The maximum number of skill points a player can accumulate.
    /// </summary>
    private const byte MaximumSkillPoints = 90;

    /// <summary>
    /// The skill points awarded for killing an opposing player.
    /// </summary>
    private const byte SkillPointsPerPlayerKill = 1;

    /// <summary>
    /// The skill points awarded for killing one of the roaming arena monsters.
    /// </summary>
    private const byte SkillPointsPerMonsterKill = 2;

    /// <summary>
    /// The number of the "Order of Protection" special skill.
    /// </summary>
    private const ushort OrderOfProtectionSkillNumber = 210;

    /// <summary>
    /// The number of the "Restraint" special skill.
    /// </summary>
    private const ushort RestraintSkillNumber = 211;

    /// <summary>
    /// The number of the "Tracking" special skill.
    /// </summary>
    private const ushort TrackingSkillNumber = 212;

    /// <summary>
    /// The number of the "Weaken" special skill.
    /// </summary>
    private const ushort WeakenSkillNumber = 213;

    /// <summary>
    /// The skill point cost of the special skills, as in the original game: 5 for Order of
    /// Protection, Restraint and Weaken, 10 for Tracking (see <see cref="SkillCost"/>).
    /// </summary>
    private const byte SpecialSkillCost = 5;

    /// <summary>
    /// The skill point cost of the Tracking skill (212).
    /// </summary>
    private const byte TrackingSkillCost = 10;

    /// <summary>
    /// The team which reaches this score wins at once, as in the original game.
    /// </summary>
    private const int WinningScore = 7;

    /// <summary>
    /// The maximum distance from which the "Restraint" and "Weaken" special skills can target someone.
    /// </summary>
    private const int SpecialSkillMaximumDistance = 6;

    /// <summary>
    /// The fraction which the "Weaken" special skill takes from the current shield of its target.
    /// </summary>
    private const float WeakenShieldFactor = 0.5f;

    /// <summary>
    /// The number of the magic effect which the "Order of Protection" special skill applies to its
    /// caster. Matches the seeded magic effect of the same number - see
    /// <c>IllusionTempleInitializer.CreateSpecialSkillEffects</c>.
    /// </summary>
    private const short OrderOfProtectionEffectNumber = 210;

    /// <summary>
    /// The number of the magic effect which the "Restraint" special skill applies to its target.
    /// Matches the seeded magic effect of the same number - see
    /// <c>IllusionTempleInitializer.CreateSpecialSkillEffects</c>.
    /// </summary>
    private const short RestraintEffectNumber = 211;

    /// <summary>
    /// How long it takes after a scored point for the next stone statue to spawn - matches the
    /// original event's regen delay.
    /// </summary>
    private static readonly TimeSpan StatueRespawnDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Team A and Team B.
    /// </summary>
    private readonly ConcurrentDictionary<Player, IllusionTempleTeam> _teams = new();

    /// <summary>
    /// The skill points of each participant, which fuel the event's special skills (210 to 213) instead
    /// of mana.
    /// </summary>
    private readonly ConcurrentDictionary<Player, byte> _skillPoints = new();

    /// <summary>
    /// The experience granted to a winner, so that it can be reported back in the result packet.
    /// </summary>
    private readonly ConcurrentDictionary<Player, int> _grantedExperience = new();

    /// <summary>
    /// The rank of every winner at the moment the game ended, kept around so that <see cref="ClaimRewardAsync"/>
    /// can apply rank-restricted rewards whenever the player actually claims them.
    /// </summary>
    private readonly ConcurrentDictionary<Player, int> _winnerRanks = new();

    /// <summary>
    /// The players who already claimed their reward, so that clicking the result dialog's close button
    /// more than once can't be used to farm item rewards.
    /// </summary>
    private readonly ConcurrentDictionary<Player, bool> _claimedRewards = new();

    /// <summary>
    /// The spawn point of the allied forces, in the chamber which the map reserves for this team at the
    /// north western corner. It's the target of the map's spawn gates 148 to 153, one per temple.
    /// </summary>
    /// <remarks>
    /// The chamber is closed off from the battle ground - the barriers between them are hardcoded at
    /// client side and are only removed when the client is told that the battle started. So the players
    /// wait here until the event sends that state, and walk into the arena afterwards.
    /// </remarks>
    private readonly Point _alliedForcesCoordinates = new Point(141, 41);

    /// <summary>
    /// The spawn point of the illusion forces, in the chamber at the south eastern corner. It's the
    /// target of the map's spawn gates 154 to 159, one per temple.
    /// </summary>
    private readonly Point _illusionForcesCoordinates = new Point(194, 124);

    /// <summary>
    /// The time which is left until the match ends.
    /// </summary>
    private TimeSpan _remainingTime;

    /// <summary>
    /// The player who currently carries the holy relic, or <c>null</c> if nobody currently does.
    /// </summary>
    private Player? _relicCarrier;

    /// <summary>
    /// Initializes a new instance of the <see cref="IllusionTempleContext"/> class.
    /// </summary>
    /// <param name="key">The key of this context.</param>
    /// <param name="definition">The definition of the mini game.</param>
    /// <param name="gameContext">The game context, to which this game belongs.</param>
    /// <param name="mapInitializer">The map initializer, which is used when the event starts.</param>
    public IllusionTempleContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
        : base(key, definition, gameContext, mapInitializer)
    {
    }

    /// <inheritdoc />
    /// <remarks>
    /// The whole event is a fight between two teams, so killing another participant must never be
    /// punished as a regular player kill.
    /// </remarks>
    public override bool AllowPlayerKilling => true;

    /// <summary>
    /// Gets the score of both teams.
    /// </summary>
    public IllusionTempleScore Score { get; } = new();

    /// <summary>
    /// Gets or sets how long the players see the "Preparation" state (still behind the arena barriers)
    /// before the battle actually starts. Configurable so that tests, which drive the game start
    /// directly, don't have to wait out the real countdown.
    /// </summary>
    public TimeSpan PreparationDuration { get; set; } = TimeSpan.FromSeconds(20);

    /// <inheritdoc />
    protected override TimeSpan RemainingTime => this._remainingTime;

    /// <inheritdoc />
    /// <remarks>
    /// Returns any player of the leading team, so that the reward conditions which only ask whether a
    /// winner exists at all can be evaluated. Which players actually won is decided by
    /// <see cref="IsWinner"/> instead, since this event has a winning team rather than a single winner.
    /// </remarks>
    protected override Player? Winner => this.Score.LeadingTeam is { } leadingTeam
        ? this._teams.FirstOrDefault(entry => entry.Value == leadingTeam).Key
        : null;

    /// <inheritdoc />
    /// <remarks>
    /// Two teams fighting each other need at least 2 players - configurable per temple via
    /// <see cref="MiniGameDefinition.MinimumPlayerCount"/> in the admin panel.
    /// </remarks>
    protected override int MinimumPlayerCount => this.Definition.MinimumPlayerCount > 0 ? this.Definition.MinimumPlayerCount : 2;

    /// <summary>
    /// Gets the team of the player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The team of the player, or <c>null</c> if the player is not part of any team of this match.</returns>
    public IllusionTempleTeam? GetTeam(Player player)
        => this._teams.TryGetValue(player, out var team) ? team : null;

    /// <summary>
    /// Determines whether the player belongs to the team which currently leads the match.
    /// Once the match is over, these are the winners.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if the player is a member of the leading team; otherwise, <c>false</c>.</returns>
    public bool IsInWinningTeam(Player player)
        => this.Score.LeadingTeam is { } leadingTeam
           && this._teams.TryGetValue(player, out var team)
           && team == leadingTeam;

    /// <summary>
    /// Gets the spawn gate of the player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The gate where the player is teleported to.</returns>
    public override ExitGate? GetSpawnGate(Player player)
    {
        if (!this._teams.TryGetValue(player, out var team))
        {
            return null;
        }

        // The areas match the spawn gates which the map defines for the two teams: 148 to 153 for the
        // allied forces and 154 to 159 for the illusion forces, one of each per temple. They start at
        // the same point the players are placed at when the match begins.
        var (start, size) = team == IllusionTempleTeam.AlliedForces
            ? (this._alliedForcesCoordinates, new Point(5, 4))
            : (this._illusionForcesCoordinates, new Point(4, 3));

        return new ExitGate
        {
            Map = this.Map.Definition,
            X1 = start.X,
            Y1 = start.Y,
            X2 = (byte)(start.X + size.X),
            Y2 = (byte)(start.Y + size.Y),
        };
    }

    /// <summary>
    /// Handles a player talking to the stone statue (NPC 380) which holds the sacred relic.
    /// </summary>
    /// <param name="player">The player who talked to the statue.</param>
    public async ValueTask TalkToNpcStoneStatueAsync(Player player)
    {
        // Claim the carrier slot before the first await - otherwise two players talking to the same
        // statue at the same time could both pass the check and walk away with a relic each.
        if (Interlocked.CompareExchange(ref this._relicCarrier, player, null) is not null)
        {
            // Somebody already carries the relic - the statue that granted it must already be gone.
            return;
        }

        try
        {
            if (player.GameContext.Configuration.Items.FirstOrDefault(IsRelicDefinition) is not { } relicDefinition)
            {
                this.Logger.LogWarning(
                    "The sacred relic item (group {Group}, number {Number}) is missing in the configuration - the illusion temple can't be played.",
                    RelicItemGroup,
                    RelicItemNumber);
                this._relicCarrier = null;
                return;
            }

            var item = player.PersistenceContext.CreateNew<Item>();
            item.Definition = relicDefinition;

            if (player.Inventory?.CheckInvSpace(item) is null)
            {
                // Hand the claim back, and don't leave the unused item behind as an orphan entity.
                this._relicCarrier = null;
                await player.PersistenceContext.DeleteAsync(item).ConfigureAwait(false);
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InventoryFull)).ConfigureAwait(false);
                return;
            }

            await player.Inventory!.AddItemAsync(item).ConfigureAwait(false);
            await player.InvokeViewPlugInAsync<IItemAppearPlugIn>(p => p.ItemAppearAsync(item)).ConfigureAwait(false);
            await this.ShowGoldenMessageAsync(nameof(PlayerMessage.IllusionTempleRelicPickedUpFormat), player.Name).ConfigureAwait(false);

            if (player.OpenedNpc is { } statue)
            {
                await statue.DisposeAsync().ConfigureAwait(false);
            }

            await this.ForEachPlayerAsync(p => p.InvokeViewPlugInAsync<IIllusionTempleHolyItemRelicsViewPlugIn>(
                vp => vp.ShowHolyItemRelicsAsync(player.GetId(p), player.Name)).AsTask()).ConfigureAwait(false);
        }
        catch
        {
            // Never keep the claim on an error - otherwise the statue would stay locked for the rest
            // of the match, and nobody could pick up the relic anymore.
            this._relicCarrier = null;
            throw;
        }
    }

    /// <summary>
    /// Handles a player talking to the team storage (NPC 383/384) which gets the sacred relic.
    /// </summary>
    /// <param name="npcNumber">NPC number.</param>
    /// <param name="player">The player who talked to the statue.</param>
    public async ValueTask TalkToNpcTeamStorageAsync(int npcNumber, Player player)
    {
        if (player != this._relicCarrier)
        {
            return;
        }

        var relicItem = player.Inventory?.Items
            .FirstOrDefault(i => IsRelicDefinition(i.Definition));

        if (relicItem is null)
        {
            this._relicCarrier = null;
            return;
        }

        if (!this._teams.TryGetValue(player, out var playerTeam))
        {
            return;
        }

        if (npcNumber == 383 && playerTeam == IllusionTempleTeam.AlliedForces)
        {
            this.Score.IncreaseScore(IllusionTempleTeam.AlliedForces);
        }
        else if (npcNumber == 384 && playerTeam == IllusionTempleTeam.IllusionForces)
        {
            this.Score.IncreaseScore(IllusionTempleTeam.IllusionForces);
        }
        else
        {
            return;
        }

        await player.Inventory!.RemoveItemAsync(relicItem).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(relicItem.ItemSlot, true)).ConfigureAwait(false);
        this._relicCarrier = null;

        // Push the new score to the clients right away, instead of waiting for the next tick of
        // the cyclic state update (ShowRemainingTimeLoopAsync).
        await this.UpdateStateForAllAsync().ConfigureAwait(false);

        if (this.Score.GetScore(playerTeam) >= WinningScore)
        {
            // No next statue: the game ends with this point.
            this.FinishEvent();
            return;
        }

        // The next statue doesn't appear immediately - just like in the original event, there's a
        // short delay after a scored point. This runs in the background so the delivering player's
        // action isn't held up by it.
        _ = Task.Run(
            async () =>
            {
                try
                {
                    await Task.Delay(StatueRespawnDelay, this.GameEndedToken).ConfigureAwait(false);
                    await this.SpawnRandomStatueAsync().ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // The event ended before the respawn delay elapsed.
                }
            },
            this.GameEndedToken);
    }

    /// <summary>
    /// Handles a player's request to use one of the four special skills (210 to 213), which are paid
    /// with the event's own skill point pool instead of mana.
    /// </summary>
    /// <param name="player">The player who requests to use the skill.</param>
    /// <param name="skillNumber">The number of the requested skill.</param>
    /// <param name="targetObjectIndex">The map object index of the skill's target, if any.</param>
    public async ValueTask UseSkillAsync(Player player, ushort skillNumber, ushort targetObjectIndex)
    {
        if (!this.IsEventRunning || !player.IsAlive || !this._teams.ContainsKey(player))
        {
            return;
        }

        if (this._skillPoints.GetValueOrDefault(player, InitialSkillPoints) < SkillCost(skillNumber))
        {
            await player.InvokeViewPlugInAsync<IIllusionTempleSkillUsageResultViewPlugin>(
                p => p.ShowSkillUsageResultAsync(false, skillNumber, player.GetId(player), targetObjectIndex)).ConfigureAwait(false);
            return;
        }

        // The client names itself by the constant player id, not by the id of its player on this map.
        var target = player.GetObject(targetObjectIndex) as IAttackable;
        var success = skillNumber switch
        {
            OrderOfProtectionSkillNumber => await this.UseOrderOfProtectionAsync(player).ConfigureAwait(false),
            RestraintSkillNumber => await this.UseRestraintAsync(player, target).ConfigureAwait(false),
            TrackingSkillNumber => await this.UseTrackingAsync(player).ConfigureAwait(false),
            WeakenSkillNumber => await this.UseWeakenAsync(player, target).ConfigureAwait(false),
            _ => false,
        };

        if (!success)
        {
            await player.InvokeViewPlugInAsync<IIllusionTempleSkillUsageResultViewPlugin>(
                p => p.ShowSkillUsageResultAsync(false, skillNumber, player.GetId(player), target?.GetId(player) ?? 0)).ConfigureAwait(false);
            return;
        }

        await this.AwardSkillPointsAsync(player, -SkillCost(skillNumber)).ConfigureAwait(false);

        // The client of every player in the temple shows a successful skill: the caster turns towards the target,
        // and the target of Restraint stops walking. So the result goes to everyone, with the ids as each one knows them.
        await this.ForEachPlayerAsync(p => p.InvokeViewPlugInAsync<IIllusionTempleSkillUsageResultViewPlugin>(
            vp => vp.ShowSkillUsageResultAsync(true, skillNumber, player.GetId(p), target?.GetId(p) ?? 0)).AsTask()).ConfigureAwait(false);
    }

    /// <summary>
    /// Handles a player claiming his reward after the result dialog has been shown, in reaction to the
    /// <c>IllusionTempleRewardRequest</c> (0xBF05) packet - the client sends it when the player clicks the
    /// "Close" button on the result dialog. Experience has already been granted automatically in
    /// <see cref="GameEndedAsync"/>, so this only grants the remaining reward types (e.g. an item drop)
    /// to winners, and finally sends the requesting player to the map's configured safezone -
    /// regardless of whether he won, lost, or already claimed his reward before.
    /// </summary>
    /// <param name="player">The player who claims his reward.</param>
    public async ValueTask ClaimRewardAsync(Player player)
    {
        if (this._claimedRewards.TryAdd(player, true) && this.IsWinner(player))
        {
            var rank = this._winnerRanks.GetValueOrDefault(player, 1);
            await this.GiveRewardsAndGetBonusScoreAsync(player, rank, this._winnerRanks.Count, reward => !IsExperienceReward(reward)).ConfigureAwait(false);
        }

        await this.RemoveRelicFromInventoryAsync(player).ConfigureAwait(false);
        await player.WarpToSafezoneAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// This event decides its winners by team, not by party: every member of the leading team won.
    /// The temporary parties created at game start can't be used for that, because a party is disposed
    /// as soon as fewer than two of its members remain, which would silently drop the rewards of
    /// everyone but the first winner.
    /// </remarks>
    protected override bool IsWinner(Player player) => this.IsInWinningTeam(player);

    /// <inheritdoc />
    /// <remarks>
    /// The winning team takes the role of the winning party here - see <see cref="IsWinner"/>.
    /// </remarks>
    protected override bool IsInWinningParty(Player player) => this.IsWinner(player);

    /// <inheritdoc />
    /// <remarks>
    /// Split the players into the two teams and place them at their team's spawn point.
    /// </remarks>
    protected override async ValueTask OnGameStartAsync(ICollection<Player> players)
    {
        if (players.Count < this.MinimumPlayerCount)
        {
            // Not enough players made it into the arena (e.g. some left again during the countdown) -
            // there's nobody to split into two teams, so the match can't be played.
            this.FinishEvent();
            return;
        }

        var playersArray = players.ToArray();

        // Random players to add to the teams
        for (var i = playersArray.Length - 1; i > 0; i--)
        {
            var j = Rand.NextInt(0, i + 1);
            (playersArray[i], playersArray[j]) = (playersArray[j], playersArray[i]);
        }

        var gameContext = playersArray[0].GameContext;
        var alliedParty = gameContext.PartyManager.CreateParty();
        var illusionParty = gameContext.PartyManager.CreateParty();

        for (var i = 0; playersArray.Length > i; i++)
        {
            // Adding player to team AlliedForces or IllusionForces
            var player = playersArray[i];
            var team = i % 2 == 0 ? IllusionTempleTeam.AlliedForces : IllusionTempleTeam.IllusionForces;
            if (!this._teams.TryAdd(player, team))
            {
                this.Logger.LogWarning("Player {Player} was already assigned to a team.", player.Name);
                continue;
            }

            this._skillPoints[player] = InitialSkillPoints;
            var party = team == IllusionTempleTeam.AlliedForces ? alliedParty : illusionParty;
            if (!await party.AddAsync(player).ConfigureAwait(false))
            {
                // The player still takes part in the event and is assigned to a team - he just doesn't
                // show up in the party window of his team mates.
                this.Logger.LogWarning(
                    "Player {Player} doesn't fit into the party of team {Team}: the party is limited to {MaxPartySize} members, while the event allows {MaximumPlayerCount} players.",
                    player.Name,
                    team,
                    party.MaxPartySize,
                    this.Definition.MaximumPlayerCount);
            }

            // i / 2 is the player's index within his own team, since the teams alternate.
            await this.TeleportToStartCoordinatesAsync(team, player, i / 2).ConfigureAwait(false);
        }

        await base.OnGameStartAsync(players).ConfigureAwait(false);

        // The client keeps its event interface closed and the arena barriers up until it's told that
        // the battle started - that's the only way to open them at client side (the server's terrain is
        // opened by OpenArenaBarriers at the same time). The two states are deliberately separated by a short delay, so the players
        // actually get to see the preparation phase before the barriers drop - sending both back to
        // back made the client skip straight to the battle without any noticeable wait.
        var templeNumber = (byte)this.Definition.GameLevel;
        await this.ForEachPlayerAsync(player => player.InvokeViewPlugInAsync<IIllusionTempleEventStateViewPlugIn>(
            p => p.ChangeEventStateAsync(templeNumber, IllusionTempleEventStatus.Preparation)).AsTask()).ConfigureAwait(false);

        try
        {
            await Task.Delay(this.PreparationDuration, this.GameEndedToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The event was already finished (e.g. not enough players) while the preparation phase
            // was still running.
            return;
        }

        // Opened before the clients are told, so a player who walks off right away isn't set back.
        this.OpenArenaBarriers();
        await this.ForEachPlayerAsync(player => player.InvokeViewPlugInAsync<IIllusionTempleEventStateViewPlugIn>(
            p => p.ChangeEventStateAsync(templeNumber, IllusionTempleEventStatus.BattleStarted)).AsTask()).ConfigureAwait(false);
        await this.ShowGoldenMessageAsync(nameof(PlayerMessage.IllusionTempleBattleStartedMessage)).ConfigureAwait(false);

        await this.SpawnRandomStatueAsync().ConfigureAwait(false);

        await this.ForEachPlayerAsync(player => player.InvokeViewPlugInAsync<IIllusionTempleSkillPointUpdateViewPlugin>(
            p => p.UpdateSkillPointsAsync(this._skillPoints.GetValueOrDefault(player, InitialSkillPoints))).AsTask()).ConfigureAwait(false);

        // The cyclic state update runs until the game ends - the token makes sure that it doesn't
        // outlive the context and keeps sending to players who already left the event.
        _ = Task.Run(async () => await this.ShowRemainingTimeLoopAsync(this.GameEndedToken).ConfigureAwait(false), this.GameEndedToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// When the dead player carried the relic, drop it so that it can be picked up again. When the
    /// killer took part in the event on the opposing team, he's awarded skill points for the kill.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    protected override async void OnPlayerDied(object? sender, DeathInformation e)
    {
        base.OnPlayerDied(sender, e);

        try
        {
            if (sender is not Player deadPlayer)
            {
                return;
            }

            await this.DropRelicIfCarriedByAsync(deadPlayer).ConfigureAwait(false);

            if (deadPlayer.CurrentMap?.GetObject(e.KillerId) is Player killer
                && killer != deadPlayer
                && this._teams.TryGetValue(killer, out var killerTeam)
                && this._teams.TryGetValue(deadPlayer, out var deadPlayerTeam)
                && killerTeam != deadPlayerTeam)
            {
                await this.AwardSkillPointsAsync(killer, SkillPointsPerPlayerKill).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Unexpected error while dropping the illusion temple relic after a player died.");
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Killing one of the roaming "Illusion Sorc. Spirit" arena monsters (386 to 403) grants the killer
    /// skill points for the event's special skills.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    protected override async void OnMonsterDied(object? sender, DeathInformation e)
    {
        base.OnMonsterDied(sender, e);

        try
        {
            if (sender is not AttackableNpcBase monster
                || monster.Definition.Number < ArenaMonsterRangeStart
                || monster.Definition.Number > ArenaMonsterRangeEnd)
            {
                return;
            }

            if (monster.CurrentMap?.GetObject(e.KillerId) is Player killer && this._teams.ContainsKey(killer))
            {
                await this.AwardSkillPointsAsync(killer, SkillPointsPerMonsterKill).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Unexpected error while awarding illusion temple skill points for an arena monster kill.");
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// When the player who left carried the relic (character switch, disconnect or leaving the event
    /// on purpose), drop it so that it can be picked up again by the remaining participants, and remove
    /// him from the event's own bookkeeping. This handler deliberately does not warp the player
    /// anywhere: it runs from within <see cref="Player.WarpToAsync"/> (which removes the player from his
    /// current map before placing him at the target gate), so warping again from here would nest the
    /// warps and leave the player on two maps with duplicate map-change packets. Leaving the event is
    /// handled by <see cref="ClaimRewardAsync"/> and by the base class's exit handling, both of which
    /// respect the map's configured safezone. If fewer than <see cref="MinimumPlayerCount"/> players
    /// remain afterwards while the match is running, it can't continue and is ended right away. Before the
    /// start that's not checked here: a player may leave the waiting room again, and the others can still
    /// come in. If too few players are left at the start, the event isn't started.
    /// </remarks>
    protected override async ValueTask OnObjectRemovedFromMapAsync((GameMap Map, ILocateable Object) args)
    {
        if (args.Object is Player player)
        {
            await this.DropRelicIfCarriedByAsync(player).ConfigureAwait(false);

            if (player.Party is { } party)
            {
                await party.KickMySelfAsync(player).ConfigureAwait(false);
            }

            // Otherwise he'd keep showing up as an alive team mate on the mini map of his former team.
            this._teams.TryRemove(player, out _);
            this._skillPoints.TryRemove(player, out _);
        }

        await base.OnObjectRemovedFromMapAsync(args).ConfigureAwait(false);

        if (args.Object is Player && this.State == MiniGameState.Playing && this.PlayerCount < this.MinimumPlayerCount)
        {
            this.FinishEvent();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Catches every way the holy relic can end up on the ground - a voluntary drop through the normal
    /// drop-item action, as well as the ones triggered by <see cref="DropRelicIfCarriedByAsync"/> (death,
    /// leaving the event) - and is the single place that clears <see cref="_relicCarrier"/> and announces
    /// it, so a manual drop is tracked exactly like the other cases.
    /// </remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    protected override async void OnItemDroppedOnMap(DroppedItem item)
    {
        base.OnItemDroppedOnMap(item);

        try
        {
            if (this._relicCarrier is not { } carrier
                || !IsRelicDefinition(item.Item.Definition))
            {
                return;
            }

            this._relicCarrier = null;
            await this.ShowGoldenMessageAsync(nameof(PlayerMessage.IllusionTempleRelicDroppedFormat), carrier.Name).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Unexpected error while handling a dropped illusion temple relic.");
        }
    }

    /// <summary>
    /// Will be called when an item has been picked up by player.
    /// </summary>
    /// <param name="args">The event parameters.</param>
    protected async override ValueTask OnPlayerPickedUpItemAsync((Player Picker, ILocateable DroppedItem) args)
    {
        // Claimed the same way as at the statue, so that a pickup and a statue can't both hand out the
        // carrier role.
        if (args.DroppedItem is DroppedItem droppedItem
            && IsRelicDefinition(droppedItem.Item.Definition)
            && Interlocked.CompareExchange(ref this._relicCarrier, args.Picker, null) is null)
        {
            await this.ShowGoldenMessageAsync(nameof(PlayerMessage.IllusionTempleRelicPickedUpFormat), args.Picker.Name).ConfigureAwait(false);

            // The client needs to be told who the new carrier is - otherwise it keeps showing the
            // previous one (or nobody) as the hero on its mini map.
            await this.ForEachPlayerAsync(p => p.InvokeViewPlugInAsync<IIllusionTempleHolyItemRelicsViewPlugIn>(
                vp => vp.ShowHolyItemRelicsAsync(args.Picker.GetId(p), args.Picker.Name)).AsTask()).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Show the individual result of the player - his team, its score and the gained experience.
    /// </remarks>
    protected async override ValueTask ShowScoreAsync(Player player)
    {
        var results = this._teams
        .Select(entry => (
            entry.Key.Name,
            MapNumber: (byte)this.Map.Definition.Number,
            Team: entry.Value,
            CharacterClass: (byte)(entry.Key.SelectedCharacter?.CharacterClass?.Number ?? 0),
            AddedExperience: this._grantedExperience.GetValueOrDefault(entry.Key)))
        .ToList();

        if (this.Logger.IsEnabled(LogLevel.Debug))
        {
            foreach (var result in results)
            {
                this.Logger.LogDebug(
                    "Illusion temple result row: name={Name}, team={Team}, internal class number={ClassNumber}, experience={Experience}",
                    result.Name,
                    result.Team,
                    result.CharacterClass,
                    result.AddedExperience);
            }
        }

        await player.InvokeViewPlugInAsync<IIllusionTempleScoreTableViewPlugIn>(p => p.ShowScoreTableAsync(this.Score.AlliedForcesScore, this.Score.IllusionForcesScore, results)).ConfigureAwait(false);
        await base.ShowScoreAsync(player).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The rewards are only granted to the members of the leading team, which <see cref="IsWinner"/>
    /// reports to the reward conditions of the mini game definition - the definition then only decides
    /// what the winners receive. On a draw, nobody wins and nobody is rewarded.
    /// Experience is granted right away, so it can be reported in the result packet - the remaining
    /// reward types (e.g. an item drop) are granted later, when the player actually claims them via
    /// <see cref="ClaimRewardAsync"/>.
    /// </remarks>
    protected override async ValueTask GameEndedAsync(ICollection<Player> finishers)
    {
        var winners = finishers.Where(this.IsWinner).ToList();
        foreach (var winner in winners)
        {
            var rank = this._winnerRanks.Count + 1;
            this._winnerRanks[winner] = rank;

            // The granted amount is measured instead of calculated, so that the score board reports
            // what the player really got: the reward types multiply their amount by the remaining
            // seconds, and the experience itself still runs through the server's experience rates and
            // the maximum level.
            var experienceBefore = winner.SelectedCharacter?.Experience ?? 0;
            await this.GiveRewardsAndGetBonusScoreAsync(winner, rank, winners.Count, IsExperienceReward).ConfigureAwait(false);
            var experienceAfter = winner.SelectedCharacter?.Experience ?? 0;
            this._grantedExperience[winner] = (int)Math.Clamp(experienceAfter - experienceBefore, 0, int.MaxValue);
        }

        // base.GameEndedAsync() shows the score table to every finisher (via ShowScoreAsync), which
        // reads this._teams - so it has to run before anyone leaves the map. Warping a player off this
        // map fires OnObjectRemovedFromMapAsync, which removes him from _teams; doing that first would
        // leave the score table empty for everyone (and the client, unable to find itself in the
        // now-empty participant list, appears to fall back to declaring both sides victorious). Players
        // stay on this map afterward - they leave individually via ClaimRewardAsync when they close their
        // own result dialog, or automatically once the base class's exit duration elapses
        // (MiniGameContext.ShutdownGameAsync -> MovePlayersToSafezoneAsync).
        await base.GameEndedAsync(finishers).ConfigureAwait(false);

        // Only now that every finisher has his result on screen, the clients are told that the match
        // is over. Sending it earlier would close the event interface - and with it, possibly the
        // result dialog whose "Close" button is what triggers ClaimRewardAsync in the first place.
        var templeNumber = (byte)this.Definition.GameLevel;
        await this.ForEachPlayerAsync(player => player.InvokeViewPlugInAsync<IIllusionTempleEventStateViewPlugIn>(
            p => p.ChangeEventStateAsync(templeNumber, IllusionTempleEventStatus.Ended)).AsTask()).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the skill point cost of a special skill.
    /// </summary>
    /// <param name="skillNumber">The skill number.</param>
    /// <returns>The cost in skill points.</returns>
    private static byte SkillCost(ushort skillNumber) => skillNumber == TrackingSkillNumber ? TrackingSkillCost : SpecialSkillCost;

    /// <summary>
    /// Determines whether the given reward is one of the experience reward types, which are granted
    /// as soon as the game ends instead of when the player claims his reward.
    /// </summary>
    /// <param name="reward">The reward.</param>
    /// <returns><c>true</c>, if it's an experience reward; otherwise, <c>false</c>.</returns>
    private static bool IsExperienceReward(MiniGameReward reward)
        => reward.RewardType is MiniGameRewardType.Experience or MiniGameRewardType.ExperiencePerRemainingSeconds;

    /// <summary>
    /// Determines whether the given item definition is the event's sacred relic.
    /// </summary>
    /// <param name="itemDefinition">The item definition to check.</param>
    /// <returns><c>true</c>, if it's the sacred relic; otherwise, <c>false</c>.</returns>
    private static bool IsRelicDefinition(ItemDefinition? itemDefinition)
        => itemDefinition is { Group: RelicItemGroup, Number: RelicItemNumber };

    /// <summary>
    /// Spawns the stone statue at a random position from the map's pool of statue spawn points.
    /// </summary>
    private async ValueTask SpawnRandomStatueAsync()
    {
        try
        {
            var statueSpawns = this.Map.Definition.MonsterSpawns
                .Where(spawn => spawn.MonsterDefinition?.Number == StatueNPC)
                .ToList();
            if (statueSpawns.Count == 0)
            {
                this.Logger.LogWarning("No stone statue spawn points found on map {Map}.", this.Map.Definition.Name);
                return;
            }

            var spawnArea = statueSpawns[Rand.NextInt(0, statueSpawns.Count)];
            var statue = new NonPlayerCharacter(spawnArea, spawnArea.MonsterDefinition!, this.Map);
            statue.Initialize();
            await this.Map.AddAsync(statue).ConfigureAwait(false);
            statue.OnSpawn();

            await this.ShowGoldenMessageAsync(nameof(PlayerMessage.IllusionTempleStatueSpawnedMessage)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Unexpected error while spawning the illusion temple stone statue.");
        }
    }

    /// <summary>
    /// Skill 210 - grants the caster a temporary damage reduction.
    /// </summary>
    private async ValueTask<bool> UseOrderOfProtectionAsync(Player player)
    {
        var effectDefinition = player.GameContext.Configuration.MagicEffects.FirstOrDefault(e => e.Number == OrderOfProtectionEffectNumber);
        if (effectDefinition is null)
        {
            return false;
        }

        var elements = effectDefinition.PowerUpDefinitions
            .Select(powerUp => new MagicEffect.ElementWithTarget(player.Attributes!.CreateElement(powerUp), powerUp.TargetAttribute!))
            .ToArray();
        var duration = effectDefinition.Duration?.ConstantValue.Value ?? 15f;
        var magicEffect = new MagicEffect(TimeSpan.FromSeconds(duration), effectDefinition, elements);
        await player.MagicEffectList.AddEffectAsync(magicEffect).ConfigureAwait(false);

        // Subscribed only after the effect list accepted it: an effect which is replaced right away
        // would otherwise report itself as ended before it ever applied.
        this.NotifyWhenSkillEffectEnds(magicEffect, OrderOfProtectionSkillNumber, player);
        return true;
    }

    /// <summary>
    /// Skill 211 - roots the target in place for a while, within <see cref="SpecialSkillMaximumDistance"/>.
    /// </summary>
    private async ValueTask<bool> UseRestraintAsync(Player player, IAttackable? target)
    {
        if (target is null
            || !this.IsHostileTarget(player, target)
            || player.GetDistanceTo(target) > SpecialSkillMaximumDistance)
        {
            return false;
        }

        var effectDefinition = player.GameContext.Configuration.MagicEffects.FirstOrDefault(e => e.Number == RestraintEffectNumber);
        if (effectDefinition is null)
        {
            return false;
        }

        var elements = effectDefinition.PowerUpDefinitions
            .Select(powerUp => new MagicEffect.ElementWithTarget(target.Attributes.CreateElement(powerUp), powerUp.TargetAttribute!))
            .ToArray();
        var duration = effectDefinition.Duration?.ConstantValue.Value ?? 15f;
        var magicEffect = new MagicEffect(TimeSpan.FromSeconds(duration), effectDefinition, elements);
        await target.MagicEffectList.AddEffectAsync(magicEffect).ConfigureAwait(false);
        this.NotifyWhenSkillEffectEnds(magicEffect, RestraintSkillNumber, target);
        if (target is ISupportWalk { IsWalking: true } walkSupporter)
        {
            // The server stops the steps which are still queued, so the clients get the position where the target stays.
            await walkSupporter.StopWalkingAsync().ConfigureAwait(false);
            if (walkSupporter is IObservable observable)
            {
                await observable.ForEachWorldObserverAsync<IObjectMovedPlugIn>(p => p.ObjectMovedAsync(walkSupporter, MoveType.Instant), true).ConfigureAwait(false);
            }
        }

        return true;
    }

    /// <summary>
    /// Skill 212 - teleports the caster next to the current relic carrier. Fails if the caster is
    /// stunned or frozen, nobody currently carries the relic, or the caster is the carrier himself.
    /// </summary>
    private async ValueTask<bool> UseTrackingAsync(Player player)
    {
        if (this._relicCarrier is not { } carrier
            || carrier == player
            || player.Attributes![Stats.IsStunned] > 0
            || player.Attributes![Stats.IsFrozen] > 0)
        {
            return false;
        }

        await player.MoveAsync(carrier.Position).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Skill 213 - instantly halves the target's current shield, within <see cref="SpecialSkillMaximumDistance"/>.
    /// </summary>
    private async ValueTask<bool> UseWeakenAsync(Player player, IAttackable? target)
    {
        if (target is null
            || !this.IsHostileTarget(player, target)
            || player.GetDistanceTo(target) > SpecialSkillMaximumDistance)
        {
            return false;
        }

        await target.ScaleAsync(Stats.CurrentShield, WeakenShieldFactor).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Awards skill points to a player, capped at <see cref="MaximumSkillPoints"/>, and informs him
    /// about his new balance.
    /// </summary>
    /// <param name="player">The player who is awarded the points.</param>
    /// <param name="amount">The number of points to award.</param>
    private async ValueTask AwardSkillPointsAsync(Player player, int amount)
    {
        if (!this._teams.ContainsKey(player))
        {
            return;
        }

        var newBalance = (byte)Math.Clamp(this._skillPoints.GetValueOrDefault(player, InitialSkillPoints) + amount, 0, MaximumSkillPoints);
        this._skillPoints[player] = newBalance;

        await player.InvokeViewPlugInAsync<IIllusionTempleSkillPointUpdateViewPlugin>(p => p.UpdateSkillPointsAsync(newBalance)).ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the holy relic on the ground, if the specified player currently carries it. Works for any
    /// reason the player stops carrying it that isn't already a ground drop by itself (death, leaving
    /// the event) - a voluntary drop through the normal drop-item action is instead caught by
    /// <see cref="OnItemDroppedOnMap"/>, which is the single place that actually clears
    /// <see cref="_relicCarrier"/> and announces it, so that both paths behave the same and don't
    /// announce the drop twice.
    /// </summary>
    /// <param name="player">The player who might carry the relic.</param>
    private async ValueTask DropRelicIfCarriedByAsync(Player player)
    {
        if (player != this._relicCarrier)
        {
            return;
        }

        var relicItem = player.Inventory?.Items
            .FirstOrDefault(i => IsRelicDefinition(i.Definition));

        if (relicItem is null || player.CurrentMap is not { } map)
        {
            this._relicCarrier = null;
            return;
        }

        // Only the participants of the match may pick the relic up, during its whole lifetime on the ground.
        // Without that, anybody on the map could take it as soon as the owner pickup priority of the
        // dropped item is over.
        var participants = this._teams.Keys.Cast<object>().ToList();
        await player.Inventory!.RemoveItemAsync(relicItem).ConfigureAwait(false);
        var (itemToDrop, wasPersisted) = player.ReleaseItemForDrop(relicItem);
        var droppedItem = new DroppedItem(itemToDrop, player.Position, map, player, participants, wasPersisted)
        {
            OwnerOnly = true,
        };
        await map.AddAsync(droppedItem).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(relicItem.ItemSlot, true)).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the given target may be hit by one of the caster's offensive special skills:
    /// it must not be the caster himself, and - if it's another participant - it has to belong to the
    /// opposing team, so that team mates can't be frozen or drained.
    /// </summary>
    /// <param name="player">The caster.</param>
    /// <param name="target">The target of the skill.</param>
    /// <returns><c>true</c>, if the target may be hit; otherwise, <c>false</c>.</returns>
    private bool IsHostileTarget(Player player, IAttackable? target)
    {
        if (target is null || ReferenceEquals(target, player))
        {
            return false;
        }

        if (target is not Player targetPlayer)
        {
            // Not a participant (e.g. an arena monster) - always a valid target.
            return true;
        }

        return this._teams.TryGetValue(player, out var ownTeam)
               && this._teams.TryGetValue(targetPlayer, out var targetTeam)
               && ownTeam != targetTeam;
    }

    /// <summary>
    /// Announces to all participants that a timed special skill wore off on the given object, so their
    /// clients can drop the corresponding effect indicator.
    /// </summary>
    /// <param name="magicEffect">The magic effect which carries the skill.</param>
    /// <param name="skillNumber">The number of the special skill.</param>
    /// <param name="affectedObject">The object the effect was applied to.</param>
    private void NotifyWhenSkillEffectEnds(MagicEffect magicEffect, ushort skillNumber, IIdentifiable affectedObject)
    {
        magicEffect.EffectTimeOut += _ => this.ForEachPlayerAsync(
            p => p.InvokeViewPlugInAsync<IIllusionTempleSkillEndedViewPlugin>(
                view => view.ShowSkillEndedAsync(skillNumber, affectedObject.GetId(p))).AsTask());
    }

    /// <summary>
    /// Takes the sacred relic away from a player who still has it when he leaves the event, so it
    /// doesn't stay in his inventory forever - it only exists for the duration of a match.
    /// </summary>
    /// <param name="player">The player whose inventory should be cleaned up.</param>
    private async ValueTask RemoveRelicFromInventoryAsync(Player player)
    {
        if (player.Inventory?.Items.FirstOrDefault(i => IsRelicDefinition(i.Definition)) is not { } relicItem)
        {
            return;
        }

        if (ReferenceEquals(this._relicCarrier, player))
        {
            this._relicCarrier = null;
        }

        await player.Inventory.RemoveItemAsync(relicItem).ConfigureAwait(false);
        await player.PersistenceContext.DeleteAsync(relicItem).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(relicItem.ItemSlot, true)).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens the barriers between the bases of the teams and the arena on the server's terrain.
    /// </summary>
    /// <remarks>
    /// The barriers are the water tiles of the temple map. The client opens its own copy when it's told that
    /// the battle started, by clearing every water tile of the map; the server does the same, so that both
    /// agree on the configured terrain. Until then the tiles aren't walkable, and every step into the arena
    /// is set back. They aren't closed again: the map belongs to this game and is discarded with it.
    /// </remarks>
    private void OpenArenaBarriers()
    {
        var terrain = this.Map.Terrain;
        var attributes = terrain.AttributeMap;
        for (var x = 0; x < attributes.GetLength(0); x++)
        {
            for (var y = 0; y < attributes.GetLength(1); y++)
            {
                if ((attributes[x, y] & (byte)TerrainAttributeType.Water) != 0)
                {
                    terrain.ApplyTerrainAttribute((byte)x, (byte)y, TerrainAttributeType.Water, false);
                }
            }
        }
    }

    /// <summary>
    /// Moves a player to his team's starting chamber.
    /// </summary>
    /// <param name="team">The team of the player.</param>
    /// <param name="player">The player to move.</param>
    /// <param name="indexInTeam">
    /// The index of the player within his team, used to spread the members over consecutive tiles
    /// instead of stacking them all on the same spot.
    /// </param>
    private async ValueTask TeleportToStartCoordinatesAsync(IllusionTempleTeam team, Player player, int indexInTeam)
    {
        var teamStart = team == IllusionTempleTeam.AlliedForces
            ? this._alliedForcesCoordinates
            : this._illusionForcesCoordinates;

        var target = new Point((byte)(teamStart.X + indexInTeam), teamStart.Y);
        await player.MoveAsync(target).ConfigureAwait(false);
    }

    private async ValueTask ShowRemainingTimeLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            var timerInterval = TimeSpan.FromSeconds(1);
            using var timer = new PeriodicTimer(timerInterval);
            var maximumGameDuration = this.Definition.GameDuration;
            this._remainingTime = maximumGameDuration;

            await this.UpdateStateForAllAsync().ConfigureAwait(false);
            while (!cancellationToken.IsCancellationRequested
                   && this._remainingTime >= TimeSpan.Zero
                   && await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                this._remainingTime = this._remainingTime.Subtract(timerInterval);
                await this.UpdateStateForAllAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected exception when the game ends before running into the timeout.
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Unexpected error during update of the illusion temple state: {0}", ex.Message);
        }
    }

    private ValueTask UpdateStateForAllAsync()
    {
        return this.ForEachPlayerAsync(player => this.UpdateStateAsync(player).AsTask());
    }

    private ValueTask UpdateStateAsync(Player player)
    {
        if (!this._teams.TryGetValue(player, out var ownTeam))
        {
            // The player is on the map, but wasn't assigned to a team - there is nothing to tell him.
            return ValueTask.CompletedTask;
        }

        // Only the own team is reported: the client shows these players on its mini map, and knowing
        // where the enemies are would take the whole hunt out of the event.
        var teamMembers = this._teams
            .Where(entry => entry.Value == ownTeam && entry.Key != player)
            .Select(entry => (
                PlayerId: entry.Key.GetId(player),
                MapNumber: (byte)(entry.Key.CurrentMap?.Definition.Number ?? 0),
                PositionX: entry.Key.Position.X,
                PositionY: entry.Key.Position.Y))
            .ToList();

        (ushort PlayerId, byte PositionX, byte PositionY)? relicCarrier = this._relicCarrier is { } carrier
            ? (carrier.GetId(player), carrier.Position.X, carrier.Position.Y)
            : null;

        return player.InvokeViewPlugInAsync<IIllusionTempleStateViewPlugin>(
            p => p.UpdateStateAsync(
                this._remainingTime,
                this.Score.AlliedForcesScore,
                this.Score.IllusionForcesScore,
                ownTeam,
                teamMembers,
                relicCarrier));
    }
}
