// <copyright file="CastleSiegePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.CastleSiege;

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.CastleSiege.NPC;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Drives the weekly Castle Siege state cycle.
/// </summary>
/// <remarks>
/// During the battle, the attacks and kills between players of opposing sides are exempted from the player killer penalty.
/// During the battle, players of the same side can't damage each other.
/// Players can't teleport over a closed gate with a skill.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.CastleSiegePlugIn_Name), Description = nameof(PlugInResources.CastleSiegePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("B7F62FA9-59E6-49E9-B499-0358A14957CF")]
public class CastleSiegePlugIn : IPeriodicTaskPlugIn, IObjectAddedToMapPlugIn, IObjectRemovedFromMapPlugIn, IPlayerStateChangedPlugIn, IPlayerSpawnGateSelectionPlugIn, IPlayerKillPenaltyExemptionPlugIn, IPlayerTeleportRestrictionPlugIn, IPlayerAttackRestrictionPlugIn, IWarpGateEnteringPlugIn
{
    private static readonly TimeSpan EconomySaveInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan NpcSaveInterval = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ParticipantUpdateInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MiniMapUpdateInterval = TimeSpan.FromSeconds(3);

    private readonly ConditionalWeakTable<IGameContext, CastleSiegeContext> _contexts = new();
    private readonly CastleSiegeTaxProvider _taxProvider = new();
    private readonly TimeProvider _timeProvider;

    private int _forceRequestVersion;
    private int _forcedState = (int)CastleSiegeState.Start;

    /// <summary>
    /// Initializes a new instance of the <see cref="CastleSiegePlugIn"/> class.
    /// </summary>
    public CastleSiegePlugIn()
        : this(TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CastleSiegePlugIn"/> class.
    /// </summary>
    /// <param name="timeProvider">The time provider.</param>
    internal CastleSiegePlugIn(TimeProvider timeProvider)
    {
        this._timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public ValueTask ExecuteTaskAsync(GameContext gameContext) => this.ExecuteTaskAsync((IGameContext)gameContext);

    /// <inheritdoc />
    public void ForceStart() => this.ForceState(CastleSiegeState.Start);

    /// <inheritdoc />
    public async ValueTask ObjectAddedToMapAsync(GameMap map, ILocateable addedObject)
    {
        if (addedObject is Player player
            && this.GetContext(player.GameContext) is { } context)
        {
            context.TrackPlayer(player, map);
            await this.SynchronizePlayerAsync(player, map, context).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask ObjectRemovedFromMapAsync(GameMap map, ILocateable removedObject)
    {
        if (removedObject is CastleSiegeLifeStone lifeStone)
        {
            lifeStone.Context.RemoveLifeStone(lifeStone);
            return;
        }

        if (removedObject is not Player player
            || this.GetContext(player.GameContext) is not { } context)
        {
            return;
        }

        context.UntrackPlayer(player);
        if (context.Configuration.CastleSiegeMapDefinition?.Number != map.Definition.Number)
        {
            return;
        }

        CastleSiegeParticipantTracker.StopTracking(
            context,
            player,
            this._timeProvider.GetUtcNow().UtcDateTime);

        // See PlayerStateChangedAsync for why this doesn't take the ExecutionLock.
        context.NpcController.ClearMachineOperator(player);
        await context.ClearPlayerJoinSideAsync(player).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask PlayerStateChangedAsync(Player player, State previousState, State currentState)
    {
        var context = this.GetContext(player.GameContext);
        if (context is null)
        {
            return;
        }

        if (previousState == PlayerState.NpcDialogOpened
            && currentState == PlayerState.EnteredWorld
            && player.CurrentMap?.Definition.Number == context.Configuration.CastleSiegeMapDefinition?.Number)
        {
            // No ExecutionLock here: this also runs while the siege tick holds the lock, e.g. when
            // attackers are respawned after a Crown capture, and the lock isn't re-entrant.
            context.NpcController.ClearMachineOperator(player);
        }

        if (currentState == PlayerState.EnteredWorld
            && player.CurrentMap is { } map)
        {
            await this.SynchronizePlayerAsync(player, map, context).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public ValueTask SelectSpawnGateAsync(Player player, SpawnGateSelectionArgs args)
    {
        // During the battle, participants respawn in their side's area instead of the map's safezone,
        // so defenders stay behind their gates.
        if (args.Gate is null
            && this.GetContext(player.GameContext) is { CurrentState: CastleSiegeState.Start } context
            && context.GetRespawnGate(context.GetPlayerJoinSide(player)) is { } gate)
        {
            args.Gate = gate;
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public void CheckAttack(Player attacker, Player defender, CancelEventArgs eventArgs)
    {
        if (this.GetContext(attacker.GameContext) is { } context
            && context.AreOnSameSide(attacker, defender))
        {
            eventArgs.Cancel = true;
        }
    }

    /// <inheritdoc />
    public void CheckExemption(Player attacker, Player defender, PlayerKillPenaltyExemptionArgs eventArgs)
    {
        if (this.GetContext(attacker.GameContext) is { } context
            && context.AreOnOpposingSides(attacker, defender))
        {
            eventArgs.IsExempted = true;
        }
    }

    /// <inheritdoc />
    public void CheckTeleport(Player player, Point target, CancelEventArgs eventArgs)
    {
        if (this.GetContext(player.GameContext) is { } context
            && player.CurrentMap?.Definition.Number == context.Configuration.CastleSiegeMapDefinition?.Number
            && context.NpcController.IsLineBlockedByClosedGate(player.Position, target))
        {
            eventArgs.Cancel = true;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Warps which aren't through the configured gates, e.g. by the Talisman of Mobility, must not bypass the siege:
    /// During the battle, they can't lead onto the siege map, e.g. to a place saved behind the castle gates.
    /// The Land of Trials is entered through its guard, which only lets the alliance of the castle owner
    /// or, while the hunt zone is public, everyone else in who pays the hunt fee.
    /// </remarks>
    public async ValueTask WarpGateEnteringAsync(Player player, ExitGate targetGate, CancelEventArgs eventArgs)
    {
        if (this.GetContext(player.GameContext) is not { Configuration.Enabled: true } context
            || targetGate.Map is not { } targetMap)
        {
            return;
        }

        if (context.IsEventRunning
            && targetMap.Number == context.Configuration.CastleSiegeMapDefinition?.Number
            && !targetMap.ExitGates.Any(gate => ReferenceEquals(gate, targetGate)))
        {
            eventArgs.Cancel = true;
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.CastleSiegeWarpNotPossible)).ConfigureAwait(false);
            return;
        }

        if (targetMap.Number != context.Configuration.LandOfTrialsMapDefinition?.Number)
        {
            return;
        }

        // Like at the guard, everyone outside the owner alliance pays the hunt fee for each entrance.
        if (await this._taxProvider.TryPayHuntEntryFeeAsync(player, context).ConfigureAwait(false))
        {
            return;
        }

        eventArgs.Cancel = true;
        if (context.SiegeData.IsHuntZoneEnabled
            && await this._taxProvider.GetHuntEntryFeeAsync(player, context).ConfigureAwait(false) > player.Money)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.NotEnoughMoneyToEnter), targetMap.Name.GetTranslation(player.Culture)).ConfigureAwait(false);
            return;
        }

        await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.LandOfTrialsClosed)).ConfigureAwait(false);
    }

    /// <summary>
    /// Forces all Castle Siege contexts to enter a state on their next timer tick.
    /// </summary>
    /// <param name="state">The state to enter.</param>
    public void ForceState(CastleSiegeState state)
    {
        Volatile.Write(ref this._forcedState, (int)state);
        Interlocked.Increment(ref this._forceRequestVersion);
    }

    /// <summary>
    /// Gets the Castle Siege runtime context for a game context, if it has already been initialized.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The Castle Siege context, or <see langword="null"/>.</returns>
    public CastleSiegeContext? GetContext(IGameContext gameContext)
    {
        return this._contexts.TryGetValue(gameContext, out var context) ? context : null;
    }

    /// <summary>
    /// Persists accumulated Castle Siege economy changes when the batch interval is due.
    /// </summary>
    /// <param name="context">The Castle Siege context.</param>
    /// <param name="utcNow">The current UTC time.</param>
    internal static async ValueTask PersistEconomyIfDueAsync(CastleSiegeContext context, DateTime utcNow)
    {
        if (!context.IsEconomyPersistencePending || context.NextEconomySaveUtc > utcNow)
        {
            return;
        }

        await context.SaveOwnerAsync().ConfigureAwait(false);
        context.NextEconomySaveUtc = utcNow + EconomySaveInterval;
    }

    /// <summary>
    /// Executes the periodic task against an abstract game context.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    internal async ValueTask ExecuteTaskAsync(IGameContext gameContext)
    {
        var configuration = gameContext.Configuration.CastleSiegeConfiguration;
        if (configuration is not { Enabled: true })
        {
            return;
        }

        var logger = gameContext.LoggerFactory.CreateLogger(this.GetType().Name);
        using var scope = logger.BeginScope(gameContext);
        CastleSiegeContext context;
        try
        {
            context = this._contexts.GetValue(gameContext, key => new CastleSiegeContext(key, configuration, this._timeProvider));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The Castle Siege context could not be created.");
            return;
        }

        if (!await context.ExecutionLock.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            var utcNow = this._timeProvider.GetUtcNow().UtcDateTime;
            if (!context.IsInitialized)
            {
                await context.InitializeAsync(utcNow).ConfigureAwait(false);
                await CleanUpMissedCycleEndAsync(context, logger).ConfigureAwait(false);
                context.NextEconomySaveUtc = utcNow + EconomySaveInterval;
                this.ConfigureNotifications(context, utcNow);
                await this.OnEnterStateAsync(context, true).ConfigureAwait(false);
                await CastleSiegeEconomyNotifier.BroadcastTaxRatesAsync(context).ConfigureAwait(false);
                await this.BroadcastStateUpdateAsync(context).ConfigureAwait(false);
                logger.LogInformation(
                    "Castle Siege initialized in state {state}; the state ends at {stateEndUtc}.",
                    context.CurrentState,
                    context.StateEndTimeUtc);
            }

            var forceRequestVersion = Volatile.Read(ref this._forceRequestVersion);
            var contextStateRequested = context.TryTakeRequestedState(out var requestedState);
            if (contextStateRequested)
            {
                // A context-specific request takes precedence and consumes a simultaneous global request for this context.
                context.LastForceRequestVersion = forceRequestVersion;
                await this.ChangeStateAsync(context, context.Schedule.CreatePeriod(requestedState, utcNow), logger).ConfigureAwait(false);
            }

            if (!contextStateRequested && context.LastForceRequestVersion != forceRequestVersion)
            {
                context.LastForceRequestVersion = forceRequestVersion;
                var forcedState = (CastleSiegeState)Volatile.Read(ref this._forcedState);
                await this.ChangeStateAsync(context, context.Schedule.CreatePeriod(forcedState, utcNow), logger).ConfigureAwait(false);
            }

            await this.AdvanceExpiredStatesAsync(context, utcNow, logger).ConfigureAwait(false);
            await this.OnTickAsync(context, utcNow).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while executing the Castle Siege state machine.");
        }
        finally
        {
            context.ExecutionLock.Release();
        }
    }

    /// <summary>
    /// Broadcasts a state update to players on the Castle Siege map.
    /// </summary>
    /// <param name="context">The Castle Siege context.</param>
    /// <remarks>The packet-backed implementation is added with the Castle Siege network view phase.</remarks>
    protected virtual ValueTask BroadcastStateUpdateAsync(CastleSiegeContext context) => ValueTask.CompletedTask;

    /// <summary>
    /// Clears the registrations and the selected guilds of the previous cycle, if the server
    /// wasn't running when that cycle ended.
    /// </summary>
    /// <remarks>
    /// The selected guilds are only persisted from <see cref="CastleSiegeState.Notify"/> until <see cref="CastleSiegeState.EndCycle"/>,
    /// so finding them in an earlier state of a cycle means the clean-up of <see cref="CastleSiegeState.EndCycle"/> never ran.
    /// A cycle which ended without selecting guilds leaves no such trace, so its registrations can't be told apart from new ones.
    /// </remarks>
    private static async ValueTask CleanUpMissedCycleEndAsync(CastleSiegeContext context, ILogger logger)
    {
        if (context.CurrentState >= CastleSiegeState.Notify
            || context.SiegeData.Guilds.Count == 0)
        {
            return;
        }

        logger.LogWarning(
            "Castle Siege started in state {state} with {count} selected guilds of the previous cycle; the server wasn't running at its end. Clearing the registrations and selected guilds.",
            context.CurrentState,
            context.SiegeData.Guilds.Count);
        await context.ClearRegistrationsAsync().ConfigureAwait(false);
        context.FinalGuildList.Clear();
        await context.SaveFinalGuildListAsync().ConfigureAwait(false);
    }

    private static TimeSpan? GetNotificationInterval(CastleSiegeState state)
    {
        return state switch
        {
            CastleSiegeState.RegisterGuild or CastleSiegeState.RegisterMark or CastleSiegeState.Start => TimeSpan.FromMinutes(30),
            CastleSiegeState.Idle3 or CastleSiegeState.Notify => TimeSpan.FromMinutes(120),
            _ => null,
        };
    }

    private static DateTime GetNextInterval(DateTime stateStartUtc, DateTime utcNow, TimeSpan interval)
    {
        if (utcNow < stateStartUtc)
        {
            return stateStartUtc + interval;
        }

        var elapsedTicks = utcNow.Ticks - stateStartUtc.Ticks;
        var completedIntervals = elapsedTicks / interval.Ticks;
        return stateStartUtc.AddTicks((completedIntervals + 1) * interval.Ticks);
    }

    /// <summary>
    /// Moves the players on the Castle Siege map to the respawn area of their side when the battle starts,
    /// so nobody holds a switch or the Crown before the battle has begun.
    /// Players without a side are sent to the safezone.
    /// </summary>
    private static async ValueTask MovePlayersToTheirSidesAsync(CastleSiegeContext context)
    {
        foreach (var player in context.GetSiegePlayers())
        {
            if (!player.IsAlive)
            {
                continue;
            }

            try
            {
                if (context.GetRespawnGate(context.GetPlayerJoinSide(player)) is { } gate)
                {
                    // A false result is no failed placement: the respawn is deferred to its scheduled
                    // retry, which keeps this gate. Warping to the safezone would take the player out of
                    // the side of the siege it belongs to.
                    await player.RespawnAtAsync(gate).ConfigureAwait(false);
                }
                else
                {
                    await player.WarpToSafezoneAsync().ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                player.Logger.LogError(ex, "The player could not be moved to its Castle Siege side.");
            }
        }
    }

    private async ValueTask SynchronizePlayerAsync(
        Player player,
        GameMap map,
        CastleSiegeContext context)
    {
        if (!context.IsInitialized)
        {
            // The context is still being built up. All players in the world are synchronized after the initialization.
            return;
        }

        await CastleSiegeEconomyNotifier.SynchronizePlayerAsync(context, player).ConfigureAwait(false);
        if (context.CurrentState is not (CastleSiegeState.Ready or CastleSiegeState.Start)
            || context.Configuration.CastleSiegeMapDefinition?.Number != map.Definition.Number)
        {
            return;
        }

        await context.NpcController.SynchronizePlayerAsync(player).ConfigureAwait(false);
        if (context.CurrentState is CastleSiegeState.Ready or CastleSiegeState.Start
            && context.Configuration.CastleSiegeMapDefinition?.Number == player.CurrentMap?.Definition.Number)
        {
            await context.SynchronizePlayerJoinSideAsync(player).ConfigureAwait(false);
            CastleSiegeParticipantTracker.StartTracking(
                context,
                player,
                this._timeProvider.GetUtcNow().UtcDateTime);
            if (context.CurrentState == CastleSiegeState.Start)
            {
                await CastleSiegeSwitchMechanics.SynchronizePlayerAsync(context, player).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask AdvanceExpiredStatesAsync(CastleSiegeContext context, DateTime utcNow, ILogger logger)
    {
        var maximumTransitions = context.Schedule.Count + 1;
        for (var transition = 0; context.StateEndTimeUtc <= utcNow && transition < maximumTransitions; transition++)
        {
            var nextState = context.Schedule.GetNextState(context.CurrentState);
            var nextPeriod = context.Schedule.CreatePeriod(nextState, context.StateEndTimeUtc);
            await this.ChangeStateAsync(context, nextPeriod, logger).ConfigureAwait(false);
        }
    }

    private async ValueTask ChangeStateAsync(CastleSiegeContext context, CastleSiegeStatePeriod period, ILogger logger)
    {
        var previousState = context.CurrentState;
        if (previousState == CastleSiegeState.Start)
        {
            await CastleSiegeParticipantTracker.TrackAsync(context, period.StartUtc).ConfigureAwait(false);
            if (period.State != CastleSiegeState.Start)
            {
                await context.KillAllLifeStonesAsync().ConfigureAwait(false);
            }
        }

        await this.OnExitStateAsync().ConfigureAwait(false);

        context.SetPeriod(period);
        this.ConfigureNotifications(context, period.StartUtc);
        await this.OnEnterStateAsync(context, false).ConfigureAwait(false);
        if (period.State != CastleSiegeState.End)
        {
            await context.SaveOwnerAsync().ConfigureAwait(false);
        }

        await this.BroadcastStateUpdateAsync(context).ConfigureAwait(false);

        logger.LogInformation(
            "Castle Siege changed from state {previousState} to {state}; the state ends at {stateEndUtc}.",
            previousState,
            context.CurrentState,
            context.StateEndTimeUtc);

        var gameContext = context.GameContext;
        await gameContext.PlugInManager.NotifyPlugInsAsync<ICastleSiegeStateChangedPlugIn>(
            p => p.CastleSiegeStateChangedAsync(gameContext, context, previousState),
            logger).ConfigureAwait(false);

        if (period.State == CastleSiegeState.EndCycle)
        {
            var registrationPeriod = context.Schedule.CreateEarlyStartPeriod(CastleSiegeState.RegisterGuild, period.StartUtc);
            await this.ChangeStateAsync(context, registrationPeriod, logger).ConfigureAwait(false);
        }
    }

    private void ConfigureNotifications(CastleSiegeContext context, DateTime utcNow)
    {
        context.NextNotificationUtc = GetNotificationInterval(context.CurrentState) is { } interval
            ? GetNextInterval(context.StateStartTimeUtc, utcNow, interval)
            : DateTime.MaxValue;
        context.SentReadyCountdownMinutes.Clear();
    }

    private async ValueTask OnEnterStateAsync(CastleSiegeContext context, bool isStartup)
    {
        switch (context.CurrentState)
        {
            case CastleSiegeState.Idle1:
            case CastleSiegeState.Idle2:
            case CastleSiegeState.Idle3:
                break;
            case CastleSiegeState.RegisterGuild:
                if (!isStartup)
                {
                    await context.LoadAsync().ConfigureAwait(false);
                }

                await this.SendStateNotificationAsync(context).ConfigureAwait(false);
                break;
            case CastleSiegeState.RegisterMark:
                await this.SendStateNotificationAsync(context).ConfigureAwait(false);
                break;
            case CastleSiegeState.Notify:
                await CastleSiegeGuildSelector.SelectGuildsAsync(context).ConfigureAwait(false);
                await this.SendStateNotificationAsync(context).ConfigureAwait(false);
                break;
            case CastleSiegeState.Ready:
                if (context.FinalGuildList.IsEmpty)
                {
                    await CastleSiegeGuildSelector.SelectGuildsAsync(context).ConfigureAwait(false);
                }

                await context.NpcController.PrepareAsync().ConfigureAwait(false);
                await context.NpcController.CloseGatesAsync().ConfigureAwait(false);
                await context.SetPlayerJoinSideAsync().ConfigureAwait(false);
                break;
            case CastleSiegeState.Start:
                if (context.FinalGuildList.IsEmpty)
                {
                    await CastleSiegeGuildSelector.SelectGuildsAsync(context).ConfigureAwait(false);
                }

                if (!isStartup)
                {
                    context.ParticipantTracking.Clear();
                }

                context.CrownUser = null;
                context.PreviousCrownUser = null;
                Array.Clear(context.SwitchUsers);
                context.CrownAccumulatedTime = TimeSpan.Zero;
                context.IsCrownAvailable = false;
                context.LastBroadcastSwitchInfos.Clear();
                context.LastBroadcastCrownAvailability = null;
                await context.NpcController.PrepareAsync().ConfigureAwait(false);
                await context.NpcController.CloseGatesAsync().ConfigureAwait(false);
                await context.NpcController.SpawnMachinesAsync().ConfigureAwait(false);
                await context.SetPlayerJoinSideAsync().ConfigureAwait(false);
                if (!isStartup)
                {
                    await MovePlayersToTheirSidesAsync(context).ConfigureAwait(false);
                }

                var utcNow = this._timeProvider.GetUtcNow().UtcDateTime;
                context.LastCrownUpdateUtc = utcNow;
                await CastleSiegeParticipantTracker.TrackAsync(context, utcNow).ConfigureAwait(false);
                context.NextParticipantUpdateUtc = utcNow + ParticipantUpdateInterval;
                context.NextMiniMapUpdateUtc = utcNow + MiniMapUpdateInterval;
                break;
            case CastleSiegeState.End:
                if (!isStartup && context.Configuration.LordsMixLimitPeriod == LordsMixLimitPeriod.SiegeCycle)
                {
                    // The owner of the new cycle may use the Lord's Mix again.
                    context.SiegeData.LordsMixCount = 0;
                    await context.SaveLordsMixCountAsync().ConfigureAwait(false);
                }

                await CastleSiegeCrownMechanics.CheckResultAsync(context).ConfigureAwait(false);
                if (!isStartup)
                {
                    await CastleSiegeParticipantTracker.AwardRewardsAsync(context).ConfigureAwait(false);
                    context.ParticipantTracking.Clear();
                }

                await context.SaveNpcStatesAsync().ConfigureAwait(false);
                await context.NpcController.DespawnMachinesAsync().ConfigureAwait(false);
                break;
            case CastleSiegeState.EndCycle:
                await context.ClearRegistrationsAsync().ConfigureAwait(false);
                context.FinalGuildList.Clear();
                await context.SaveFinalGuildListAsync().ConfigureAwait(false);
                await context.SetPlayerJoinSideAsync().ConfigureAwait(false);
                context.ClearPlayerJoinSides();
                context.ParticipantTracking.Clear();
                await context.NpcController.DespawnAllAsync().ConfigureAwait(false);
                context.MiddleOwnerGuildId = null;
                context.CrownUser = null;
                context.PreviousCrownUser = null;
                Array.Clear(context.SwitchUsers);
                context.CrownAccumulatedTime = TimeSpan.Zero;
                context.IsCrownAvailable = false;
                context.LastCrownUpdateUtc = DateTime.MinValue;
                context.LastBroadcastSwitchInfos.Clear();
                context.LastBroadcastCrownAvailability = null;
                context.NextParticipantUpdateUtc = DateTime.MaxValue;
                context.NextMiniMapUpdateUtc = DateTime.MaxValue;
                break;
        }

        context.NextNpcSaveUtc = this._timeProvider.GetUtcNow().UtcDateTime + NpcSaveInterval;
    }

    private ValueTask OnExitStateAsync() => ValueTask.CompletedTask;

    private async ValueTask OnTickAsync(CastleSiegeContext context, DateTime utcNow)
    {
        await PersistEconomyIfDueAsync(context, utcNow).ConfigureAwait(false);

        if (context.NextNotificationUtc <= utcNow)
        {
            await this.SendStateNotificationAsync(context).ConfigureAwait(false);
            if (GetNotificationInterval(context.CurrentState) is { } interval)
            {
                context.NextNotificationUtc = GetNextInterval(context.StateStartTimeUtc, utcNow, interval);
            }
        }

        if (context.CurrentState == CastleSiegeState.Ready)
        {
            await this.SendReadyCountdownIfDueAsync(context, utcNow).ConfigureAwait(false);
        }

        if (context.CurrentState == CastleSiegeState.Start
            && context.NextParticipantUpdateUtc <= utcNow)
        {
            await context.SetPlayerJoinSideAsync().ConfigureAwait(false);
            await CastleSiegeParticipantTracker
                .TrackAsync(context, utcNow)
                .ConfigureAwait(false);
            context.NextParticipantUpdateUtc = GetNextInterval(
                context.StateStartTimeUtc,
                utcNow,
                ParticipantUpdateInterval);
        }

        if (context.CurrentState == CastleSiegeState.Start)
        {
            await context.TickLifeStonesAsync(utcNow).ConfigureAwait(false);
            await CastleSiegeSwitchMechanics.SendSwitchInfoAsync(context).ConfigureAwait(false);
            await CastleSiegeCrownMechanics.CheckMiddleWinnerAsync(context, utcNow).ConfigureAwait(false);
        }

        if (!context.IsEventRunning && context.NextNpcSaveUtc <= utcNow)
        {
            await context.SaveNpcStatesAsync().ConfigureAwait(false);
            context.NextNpcSaveUtc = utcNow + NpcSaveInterval;
        }

        // Runs last: a fan-out to many players is more failure-prone than the rest of this tick, and it must
        // not be able to skip the periodic NPC state save above if one send throws.
        if (context.CurrentState == CastleSiegeState.Start
            && context.NextMiniMapUpdateUtc <= utcNow)
        {
            // Preserve the cadence even if one recipient fails, instead of retrying on every timer tick.
            context.NextMiniMapUpdateUtc = GetNextInterval(
                context.StateStartTimeUtc,
                utcNow,
                MiniMapUpdateInterval);
            await CastleSiegeMiniMap.BroadcastAsync(context).ConfigureAwait(false);
        }
    }

    private async ValueTask SendReadyCountdownIfDueAsync(CastleSiegeContext context, DateTime utcNow)
    {
        var remaining = context.GetRemainingTime(utcNow);
        if (remaining <= TimeSpan.Zero)
        {
            return;
        }

        var remainingMinutes = (int)Math.Ceiling(remaining.TotalMinutes);
        if (remainingMinutes != 30 && remainingMinutes is not (>= 1 and <= 5))
        {
            return;
        }

        if (context.SentReadyCountdownMinutes.Add(remainingMinutes))
        {
            await context.GameContext.ShowGlobalLocalizedMessageAsync(MessageType.GoldenCenter, nameof(PlayerMessage.CastleSiegeStartsInMinutes), remainingMinutes).ConfigureAwait(false);
        }
    }

    private ValueTask SendStateNotificationAsync(CastleSiegeContext context)
    {
        var messageKey = context.CurrentState switch
        {
            CastleSiegeState.RegisterGuild => nameof(PlayerMessage.CastleSiegeGuildRegistrationOpen),
            CastleSiegeState.RegisterMark => nameof(PlayerMessage.CastleSiegeMarkRegistrationOpen),
            CastleSiegeState.Idle3 or CastleSiegeState.Notify => nameof(PlayerMessage.CastleSiegePreparing),
            CastleSiegeState.Start => nameof(PlayerMessage.CastleSiegeInProgress),
            _ => string.Empty,
        };

        return string.IsNullOrEmpty(messageKey)
            ? ValueTask.CompletedTask
            : context.GameContext.ShowGlobalLocalizedMessageAsync(MessageType.GoldenCenter, messageKey);
    }
}
