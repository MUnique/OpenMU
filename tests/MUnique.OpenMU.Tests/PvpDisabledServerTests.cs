// <copyright file="PvpDisabledServerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Runtime.InteropServices;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Bots;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.PlugIns;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests which attacks on players are possible on a server where PvP is disabled.
/// </summary>
[TestFixture]
public class PvpDisabledServerTests
{
    /// <summary>
    /// Verifies that a player can't attack another player on a regular map.
    /// </summary>
    [Test]
    public async Task PlayerCantAttackPlayerAsync()
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);

        var hitInfo = await target.AttackByAsync(attacker, null, false).ConfigureAwait(false);

        Assert.That(hitInfo, Is.Null);
    }

    /// <summary>
    /// Verifies that the pet of a player can't attack another player.
    /// </summary>
    [Test]
    public async Task PetOfPlayerCantAttackPlayerAsync()
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        var pet = new AttackerSurrogate(attacker, new RavenAttributeSystem(attacker));

        var hitInfo = await target.AttackByAsync(pet, null, false).ConfigureAwait(false);

        Assert.That(hitInfo, Is.Null);
    }

    /// <summary>
    /// Verifies that a player can still be hit by its own attacks, e.g. when they are reflected.
    /// </summary>
    [Test]
    public async Task PlayerCanHitItselfAsync()
    {
        var (_, target) = await CreatePlayersAsync().ConfigureAwait(false);

        var hitInfo = await target.AttackByAsync(target, null, false).ConfigureAwait(false);

        Assert.That(hitInfo, Is.Not.Null);
    }

    /// <summary>
    /// Verifies that a monster can attack a player, on a regular map as well as in a mini game.
    /// </summary>
    /// <param name="isInMiniGame">If set to <c>true</c>, the player is in a mini game which doesn't allow player killing.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task MonsterCanAttackPlayerAsync(bool isInMiniGame)
    {
        var (_, target) = await CreatePlayersAsync().ConfigureAwait(false);
        await using var miniGame = CreateMiniGame(target, false);
        if (isInMiniGame)
        {
            target.CurrentMiniGame = miniGame;
        }

        var hitInfo = await target.AttackByAsync(CreateMonster(target), null, false).ConfigureAwait(false);

        Assert.That(hitInfo, Is.Not.Null);
    }

    /// <summary>
    /// Verifies that players can attack each other in a mini game only if it allows player killing.
    /// </summary>
    /// <param name="allowPlayerKilling">If set to <c>true</c>, the mini game allows player killing.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task MiniGameDecidesAboutAttacksAsync(bool allowPlayerKilling)
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        await using var miniGame = CreateMiniGame(target, allowPlayerKilling);
        target.CurrentMiniGame = miniGame;

        var hitInfo = await target.AttackByAsync(attacker, null, false).ConfigureAwait(false);

        Assert.That(hitInfo.HasValue, Is.EqualTo(allowPlayerKilling));
    }

    /// <summary>
    /// Verifies that players can attack each other on a map with a battle zone.
    /// </summary>
    [Test]
    public async Task PlayerCanAttackPlayerInBattleZoneAsync()
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        target.CurrentMap!.Definition.BattleZone = new BattleZoneDefinition();

        var hitInfo = await target.AttackByAsync(attacker, null, false).ConfigureAwait(false);

        Assert.That(hitInfo, Is.Not.Null);
    }

    /// <summary>
    /// Verifies that duelists can attack each other.
    /// </summary>
    [Test]
    public async Task DuelistCanAttackOpponentAsync()
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        var duelRoom = new DuelRoom(null, attacker, target) { State = DuelState.DuelStarted };
        attacker.DuelRoom = duelRoom;
        target.DuelRoom = duelRoom;

        var hitInfo = await target.AttackByAsync(attacker, null, false).ConfigureAwait(false);

        Assert.That(hitInfo, Is.Not.Null);
    }

    /// <summary>
    /// Verifies that only the enemies of a started guild war can attack each other.
    /// </summary>
    /// <param name="state">The state of the guild war.</param>
    /// <param name="targetTeam">The team of the target. The attacker is in the first team.</param>
    /// <param name="expected">If set to <c>true</c>, the attack is expected to be possible.</param>
    [TestCase(GuildWarState.Started, GuildWarTeam.Second, true)]
    [TestCase(GuildWarState.Started, GuildWarTeam.First, false)]
    [TestCase(GuildWarState.Requested, GuildWarTeam.Second, false)]
    public async Task GuildWarEnemyCanBeAttackedAsync(GuildWarState state, GuildWarTeam targetTeam, bool expected)
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        var score = new GuildWarScore();
        attacker.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.First, attacker) { State = state };
        target.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, targetTeam, null) { State = state };

        var hitInfo = await target.AttackByAsync(attacker, null, false).ConfigureAwait(false);

        Assert.That(hitInfo.HasValue, Is.EqualTo(expected));
    }

    /// <summary>
    /// Verifies that attacks which are exempted from the player killer penalty, e.g. the ones of the castle siege, are possible.
    /// </summary>
    [Test]
    public async Task ExemptedPlayerCanAttackPlayerAsync()
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        attacker.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IPlayerKillPenaltyExemptionPlugIn>(new ExemptAllPlugIn());

        var hitInfo = await target.AttackByAsync(attacker, null, false).ConfigureAwait(false);

        Assert.That(hitInfo, Is.Not.Null);
    }

    /// <summary>
    /// Verifies that bots and offline players only select an outlaw as target when they are able to hit it.
    /// </summary>
    /// <param name="isInBattleZone">If set to <c>true</c>, the players are on a map with a battle zone, where fights are possible.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task OutlawIsOnlyTargetOfBotIfAttackIsPossibleAsync(bool isInBattleZone)
    {
        var (bot, outlaw) = await CreatePlayersAsync().ConfigureAwait(false);
        outlaw.SelectedCharacter!.State = HeroState.PlayerKiller2ndStage;
        outlaw.CurrentMap!.Definition.BattleZone = isInBattleZone ? new BattleZoneDefinition() : null;

        var hitInfo = await outlaw.AttackByAsync(bot, null, false).ConfigureAwait(false);

        Assert.That(BotPvpRules.IsLegalPvpTarget(bot, outlaw), Is.EqualTo(isInBattleZone));
        Assert.That(hitInfo.HasValue, Is.EqualTo(isInBattleZone));
    }

    private static async ValueTask<(Player Attacker, Player Target)> CreatePlayersAsync()
    {
        // PvP is disabled by default in the game context of the tests.
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);
        Assert.That(target.GameContext.PvpEnabled, Is.False);
        return (attacker, target);
    }

    private static Monster CreateMonster(Player target)
    {
        var definition = new Mock<MonsterDefinition>();
        definition.SetupAllProperties();
        definition.Setup(d => d.Attributes).Returns(new List<MonsterAttribute>());
        var spawnArea = new MonsterSpawnArea { MonsterDefinition = definition.Object, GameMap = target.CurrentMap!.Definition, Quantity = 1 };
        return new Monster(
            spawnArea,
            definition.Object,
            target.CurrentMap,
            NullDropGenerator.Instance,
            new Mock<INpcIntelligence>().Object,
            target.GameContext.PlugInManager,
            target.GameContext.PathFinderPool);
    }

    private static MiniGameContext CreateMiniGame(Player player, bool allowPlayerKilling)
    {
        var definition = new BasicModel.MiniGameDefinition
        {
            Entrance = new BasicModel.ExitGate { Map = player.CurrentMap!.Definition },
            EnterDuration = TimeSpan.FromHours(1),
        };
        var initializer = new Mock<IMapInitializer>();
        initializer.Setup(value => value.CreateGameMap(It.IsAny<GameMapDefinition>()))
            .Returns<GameMapDefinition>(map => new GameMap(map, TimeSpan.FromMinutes(1), 16));
        return new TestMiniGameContext(definition, player.GameContext, initializer.Object, allowPlayerKilling);
    }

    /// <summary>
    /// A mini game which either allows player killing or not.
    /// </summary>
    private sealed class TestMiniGameContext : MiniGameContext
    {
        private readonly bool _allowPlayerKilling;

        /// <summary>
        /// Initializes a new instance of the <see cref="TestMiniGameContext"/> class.
        /// </summary>
        /// <param name="definition">The definition of the mini game.</param>
        /// <param name="gameContext">The game context to which this game belongs.</param>
        /// <param name="mapInitializer">The map initializer, which is used when the event starts.</param>
        /// <param name="allowPlayerKilling">If set to <c>true</c>, the mini game allows player killing.</param>
        public TestMiniGameContext(MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer, bool allowPlayerKilling)
            : base(new MiniGameMapKey(0, 0, string.Empty), definition, gameContext, mapInitializer)
        {
            this._allowPlayerKilling = allowPlayerKilling;
        }

        /// <inheritdoc />
        public override bool AllowPlayerKilling => this._allowPlayerKilling;
    }

    /// <summary>
    /// A plug-in which exempts every attack on another player from the player killer penalty.
    /// </summary>
    [Guid("0B7D8C55-3B0E-4C0C-9C5B-6E7E9A1F4D21")]
    private sealed class ExemptAllPlugIn : IPlayerKillPenaltyExemptionPlugIn
    {
        /// <inheritdoc />
        public void CheckExemption(Player attacker, Player defender, PlayerKillPenaltyExemptionArgs eventArgs)
        {
            eventArgs.IsExempted = attacker != defender;
        }
    }
}
