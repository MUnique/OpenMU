// <copyright file="RespawnCoordinator.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Coordinates a player's death, interaction cleanup, forced placement, and respawn lifecycle
/// so that each death is bound to a single <see cref="LifeToken"/> and a stale timer or
/// logout cannot corrupt a newer life.
/// </summary>
/// <remarks>
/// Lock order: the player's state transition lock is acquired before <see cref="_syncRoot"/>.
/// Never call into <see cref="Player.Vitals"/> while holding <see cref="_syncRoot"/>, because the
/// vitals have their own gate and that would create a second lock order. The current phase of the
/// life is tracked as an explicit <see cref="LifeState"/> instead of being derived from the life
/// token and separate flags.
/// </remarks>
internal sealed class RespawnCoordinator : IAsyncDisposable
{
    /// <summary>
    /// How often an interaction is asked to close before the coordinator forces the state change.
    /// The cap keeps a broken participant from spinning the death path forever.
    /// </summary>
    private const int MaxInteractionCleanupAttempts = 3;

    /// <summary>
    /// How often a deferred respawn is retried before the player is disconnected. A persistent
    /// failure, e.g. a broken map configuration, must not keep a dead character and its retry loop
    /// alive forever.
    /// </summary>
    private const int MaxRespawnAttempts = 10;

    private static readonly TimeSpan InitialRespawnDelay = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MaxRespawnRetryDelay = TimeSpan.FromSeconds(30);

    private readonly Player _player;
    private readonly PlayerMapTransitions _mapTransitions;
    private readonly object _syncRoot = new();
    private readonly InteractionParticipantRegistry _participants;

    private LifeState _state = LifeState.Alive;
    private LifeToken? _currentLife;
    private CancellationTokenSource? _respawnCts;
    private bool _isForcedPlacementInProgress;
    private PendingDeath? _pendingMapChangeDeath;
    private ExitGate? _requestedRespawnGate;

    /// <summary>
    /// Initializes a new instance of the <see cref="RespawnCoordinator"/> class.
    /// </summary>
    /// <param name="player">The owning player.</param>
    /// <param name="mapTransitions">The map transitions of the player.</param>
    public RespawnCoordinator(Player player, PlayerMapTransitions mapTransitions)
    {
        this._player = player;
        this._mapTransitions = mapTransitions;
        this._participants = new InteractionParticipantRegistry(player.Logger);
    }

    /// <summary>
    /// Gets a value indicating whether a forced placement is currently closing interactions
    /// or transitioning the player to <see cref="PlayerState.ChangingMap"/>.
    /// </summary>
    public bool IsForcedPlacementInProgress
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._isForcedPlacementInProgress;
            }
        }
    }

    /// <summary>
    /// Gets the phase of the current life which this coordinator owns.
    /// </summary>
    public LifeState CurrentLifeState
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._state;
            }
        }
    }

    /// <summary>
    /// Registers an interaction participant to be notified when the owner dies or is forcibly placed.
    /// </summary>
    /// <param name="participant">The interaction participant.</param>
    public void RegisterParticipant(IInteractionParticipant participant)
    {
        this._participants.Register(participant);
    }

    /// <summary>
    /// Unregisters an interaction participant.
    /// </summary>
    /// <param name="participant">The interaction participant.</param>
    public void UnregisterParticipant(IInteractionParticipant participant)
    {
        this._participants.Unregister(participant);
    }

    /// <summary>
    /// Advances the player into <see cref="PlayerState.Dead"/>, closing any active interactions first.
    /// If the player is currently changing map, records the pending death to be completed on arrival.
    /// </summary>
    /// <param name="killer">The killer, if any.</param>
    /// <returns><c>true</c> if the player entered <see cref="PlayerState.Dead"/>; otherwise, <c>false</c>.</returns>
    public async ValueTask<bool> TryEnterDeadStateAsync(IAttacker? killer)
    {
        var currentState = this._player.PlayerState.CurrentState;
        if (currentState == PlayerState.Dead || currentState.IsDisconnectedOrFinished())
        {
            return false;
        }

        // Notify the participants before looking at the state: an invitation which this player sent or
        // a dialog which doesn't advance the player state (most merchant windows) is an interaction of
        // this player too, even though its own state stays EnteredWorld.
        await this._participants.NotifyInterruptedAsync(InteractionInterruption.Death).ConfigureAwait(false);
        currentState = this._player.PlayerState.CurrentState;
        if (currentState == PlayerState.Dead || currentState.IsDisconnectedOrFinished())
        {
            return false;
        }

        if (currentState == PlayerState.ChangingMap)
        {
            this.RecordPendingMapChangeDeath(killer);
            return false;
        }

        for (var attempt = 0; attempt < MaxInteractionCleanupAttempts; attempt++)
        {
            if (currentState.IsInteractionState())
            {
                if (!await this.TryCloseInteractionStateAsync(currentState, InteractionInterruption.Death).ConfigureAwait(false))
                {
                    this._player.Logger.LogError(
                        "Could not leave interaction state {State} of player {Player} even after forcing the transition.",
                        currentState,
                        this._player);
                    return false;
                }

                currentState = this._player.PlayerState.CurrentState;
                continue;
            }

            await using (var context = await this._player.PlayerState.TryBeginAdvanceToAsync(PlayerState.Dead).ConfigureAwait(false))
            {
                if (context.Allowed)
                {
                    return true;
                }
            }

            if (this._player.PlayerState.CurrentState == currentState)
            {
                return false;
            }

            currentState = this._player.PlayerState.CurrentState;
        }

        this._player.Logger.LogError(
            "Gave up closing the interactions of player {Player} after {Attempts} attempts; forcing the dead state.",
            this._player,
            MaxInteractionCleanupAttempts);

        return await this.ForceDeadStateAsync(killer).ConfigureAwait(false);
    }

    /// <summary>
    /// Claims a new <see cref="LifeToken"/> for the current death and marks the player as dead.
    /// </summary>
    /// <returns>The created <see cref="LifeToken"/>, or <c>null</c> if the player is no longer in a valid death state.</returns>
    public async ValueTask<LifeToken?> BeginDeathAsync()
    {
        CancellationTokenSource? previousCts;
        LifeToken life;
        using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            if (this._player.IsDisposed
                || this._player.IsDisposing
                || this._player.SelectedCharacter is null
                || !this._player.Vitals.IsDeathOwned
                || this._player.PlayerState.CurrentState.IsDisconnectedOrFinished())
            {
                return null;
            }

            this._player.IsAlive = false;
            var cts = new CancellationTokenSource();
            life = new LifeToken(this._player.LastDeath, cts.Token);
            lock (this._syncRoot)
            {
                previousCts = this._respawnCts;
                this._respawnCts = cts;
                this._currentLife = life;

                // The gate may have been recorded for this very death while it was still pending in a
                // map change, so it must survive the transition from DeathPending to Dead.
                this._state = LifeState.Dead;
            }
        }

        previousCts?.Dispose();
        return life;
    }

    /// <summary>
    /// Restores the last life if the player reached <see cref="PlayerState.Dead"/> without an owned
    /// death, so a lost death can't leave the character without a respawn.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    public async ValueTask RecoverFromUnrespawnableDeathAsync()
    {
        if (this._player.IsDisposed
            || this._player.IsDisposing
            || this._player.SelectedCharacter is null
            || this._player.PlayerState.CurrentState != PlayerState.Dead
            || this._player.Vitals.IsDeathOwned)
        {
            return;
        }

        this._player.Logger.LogWarning(
            "Player {Player} is dead without an owned death; restoring the last life instead of leaving the character without a respawn.",
            this._player);

        lock (this._syncRoot)
        {
            if (this._currentLife is null)
            {
                this._state = LifeState.Alive;
                this._requestedRespawnGate = null;
            }
        }

        var changes = this._player.Vitals.Revive();
        await this._player.PublishStatChangesAsync(changes).ConfigureAwait(false);
        this._player.IsAlive = true;
        await this._player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
    }

    /// <summary>
    /// Executes the respawn sequence for the specified <see cref="LifeToken"/>, or defers it if the
    /// player is currently mid-map-change or another forced placement is in progress.
    /// </summary>
    /// <param name="gate">The target respawn gate, or <c>null</c> to resolve the map's spawn gate.</param>
    /// <param name="expectedLife">The life token that scheduled this respawn, if any.</param>
    /// <returns>The outcome of the attempt.</returns>
    public async ValueTask<RespawnResult> RespawnAfterDeathAsync(ExitGate? gate = null, LifeToken? expectedLife = null)
    {
        if (!this.IsPlayerEligibleForRespawn())
        {
            return RespawnResult.Abandoned;
        }

        var claim = await this.TryClaimRespawnAsync(gate, expectedLife).ConfigureAwait(false);
        if (claim.EarlyResult is { } earlyResult)
        {
            return earlyResult;
        }

        var life = claim.Life!;
        var placement = new RespawnPlacement(this, this._player, life);
        try
        {
            var (resolvedGate, deferred) = await this.PrepareRespawnAsync(gate, life).ConfigureAwait(false);
            if (deferred)
            {
                await this.DeferRespawnClaimAsync(life).ConfigureAwait(false);
                return RespawnResult.Deferred;
            }

            if (!await this._mapTransitions.RespawnWithPreparationAsync(resolvedGate!, placement.Plan).ConfigureAwait(false))
            {
                if (!placement.IsPrepared)
                {
                    await this.DeferRespawnClaimAsync(life).ConfigureAwait(false);
                    return RespawnResult.Deferred;
                }

                // The preparation already started the next life, so there is nothing left to respawn
                // even if a later continuation aborted the map placement.
                placement.Complete();
                return RespawnResult.Completed;
            }

            await this.TryResetDuelPartnerAsync().ConfigureAwait(false);
            return RespawnResult.Completed;
        }
        catch (Exception ex)
        {
            if (!placement.IsPrepared)
            {
                await this.DeferRespawnClaimAsync(life).ConfigureAwait(false);
            }
            else
            {
                // The next life already started; don't keep its token alive because the placement threw.
                placement.Complete();
            }

            this._player.Logger.LogError(ex, "Unexpected error during respawning the character {Player}.", this._player);
            return placement.IsPrepared ? RespawnResult.Completed : RespawnResult.Deferred;
        }
        finally
        {
            if (placement.TokenReleased)
            {
                claim.Cts?.Dispose();
            }
        }
    }

    /// <summary>
    /// Starts the respawn of the current life in the background and retries it with a growing delay while the
    /// coordinator reports that it could not start yet.
    /// </summary>
    public void ScheduleRespawnAfterDeath()
    {
        LifeToken? life;
        lock (this._syncRoot)
        {
            life = this._currentLife;
        }

        if (life is { } currentLife)
        {
            _ = this.RespawnAfterDeathWithRetriesAsync(currentLife);
        }
    }

    /// <summary>
    /// Closes any active interactions and transitions the player into <see cref="PlayerState.ChangingMap"/>
    /// for forced placement (respawn, duel reset, or map warp).
    /// </summary>
    /// <param name="plan">The placement plan, including the callbacks which have to run under the state transition lock.</param>
    /// <returns><c>true</c> if the player entered <see cref="PlayerState.ChangingMap"/>; otherwise, <c>false</c>.</returns>
    public async ValueTask<bool> PrepareForForcedPlacementAsync(ForcedPlacementPlan plan)
    {
        var acquired = false;
        try
        {
            using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
            {
                if (!IsCurrentPlacement(plan))
                {
                    return false;
                }

                lock (this._syncRoot)
                {
                    if (this._isForcedPlacementInProgress)
                    {
                        return false;
                    }

                    this._isForcedPlacementInProgress = true;
                    acquired = true;
                }
            }

            await this._participants.NotifyInterruptedAsync(InteractionInterruption.ForcedPlacement).ConfigureAwait(false);
            return await this.TryEnterChangingMapAsync(plan).ConfigureAwait(false);
        }
        finally
        {
            if (acquired)
            {
                using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
                {
                    lock (this._syncRoot)
                    {
                        this._isForcedPlacementInProgress = false;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Cancels any pending respawn timer (e.g. during logout/disconnect) so the caller can relocate
    /// the character to the safezone.
    /// </summary>
    /// <returns><c>true</c> if a pending respawn was cancelled; otherwise, <c>false</c>.</returns>
    public async ValueTask<bool> CancelPendingRespawnAsync()
    {
        CancellationTokenSource? cts;
        using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            lock (this._syncRoot)
            {
                cts = this._respawnCts;
                this._respawnCts = null;
                this._currentLife = null;
                this._requestedRespawnGate = null;
                this._state = LifeState.Alive;
                this._pendingMapChangeDeath = null;
            }
        }

        if (cts is null)
        {
            return false;
        }

        var wasPending = !cts.IsCancellationRequested;
        if (wasPending)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        cts.Dispose();
        return wasPending;
    }

    /// <summary>
    /// Completes any lethal hit or unclaimed respawn that was deferred while the player was changing map.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    public async ValueTask CompleteMapChangeDeathAsync()
    {
        PendingDeath? pendingDeath;
        LifeToken? unclaimedLife;
        using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            lock (this._syncRoot)
            {
                pendingDeath = this._pendingMapChangeDeath;
                this._pendingMapChangeDeath = null;
                unclaimedLife = this._state == LifeState.Dead ? this._currentLife : null;
                if (this._state == LifeState.DeathPending)
                {
                    this._state = LifeState.Alive;
                }
            }
        }

        if (pendingDeath is { } death)
        {
            await this._player.CompletePendingDeathAsync(death.Killer, death.Death).ConfigureAwait(false);
        }

        if (unclaimedLife is not null)
        {
            await this.RespawnAfterDeathAsync(expectedLife: unclaimedLife).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Clears the active respawn token after a legacy placement completes.
    /// </summary>
    public void ClearCurrentLifeToken()
    {
        CancellationTokenSource? cts;
        lock (this._syncRoot)
        {
            cts = this._respawnCts;
            this._respawnCts = null;
            this._currentLife = null;
            this._requestedRespawnGate = null;
            this._state = this._pendingMapChangeDeath is null ? LifeState.Alive : LifeState.DeathPending;
        }

        if (cts is not null)
        {
            // Cancel before disposing, so a retry loop which already waits on the token stops now
            // instead of lingering until its current delay elapses.
            cts.Cancel();
            cts.Dispose();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await this.CancelPendingRespawnAsync().ConfigureAwait(false);
        this._participants.Clear();
    }

    /// <summary>
    /// Determines whether the specified life still owns the player and can be respawned right now.
    /// </summary>
    /// <param name="life">The life to check.</param>
    /// <returns><c>true</c> if the life is still claimed; otherwise, <c>false</c>.</returns>
    internal bool IsLifeStillClaimed(LifeToken life)
    {
        if (life.CancellationToken.IsCancellationRequested || !this.IsPlayerActive() || !this._player.Vitals.IsDeathOwned)
        {
            return false;
        }

        lock (this._syncRoot)
        {
            return ReferenceEquals(this._currentLife, life)
                && this._state == LifeState.Respawning
                && this._player.CurrentMap is not null
                && this._player.PlayerState.CurrentState != PlayerState.ChangingMap;
        }
    }

    /// <summary>
    /// Determines whether a placement continuation may still finish, i.e. the life is current or the
    /// next life already started and the placement is still valid.
    /// </summary>
    /// <param name="life">The life which the placement belongs to.</param>
    /// <returns><c>true</c> if the continuation may proceed; otherwise, <c>false</c>.</returns>
    internal bool IsPlacementContinuationValid(LifeToken life)
    {
        if (life.CancellationToken.IsCancellationRequested || !this.IsPlayerActive())
        {
            return false;
        }

        lock (this._syncRoot)
        {
            return ReferenceEquals(this._currentLife, life)
                || (this._currentLife is null && this._state == LifeState.Alive);
        }
    }

    /// <summary>
    /// Revives the player for the specified life and marks the coordinator as reviving.
    /// </summary>
    /// <param name="life">The claimed life.</param>
    /// <param name="changes">The attributes which changed while the vitals lock was held.</param>
    /// <returns><c>true</c> if the next life started; otherwise, <c>false</c>.</returns>
    internal bool TryPrepareForRespawn(LifeToken life, out IReadOnlyList<IAttribute> changes)
    {
        changes = Array.Empty<IAttribute>();
        if (!this.IsLifeStillClaimed(life))
        {
            return false;
        }

        changes = this._player.Vitals.Revive();
        lock (this._syncRoot)
        {
            this._pendingMapChangeDeath = null;
            this._state = LifeState.Reviving;
        }

        return true;
    }

    /// <summary>
    /// Releases the specified life and its respawn token after the placement completed.
    /// </summary>
    /// <param name="life">The life to release.</param>
    /// <returns><c>true</c> if this call released the life; otherwise, <c>false</c>.</returns>
    internal bool TryCompleteDeathRespawn(LifeToken life)
    {
        lock (this._syncRoot)
        {
            if (!ReferenceEquals(this._currentLife, life))
            {
                return false;
            }

            this._currentLife = null;
            this._respawnCts = null;
            this._requestedRespawnGate = null;
            this._state = this._pendingMapChangeDeath is null ? LifeState.Alive : LifeState.DeathPending;
            return true;
        }
    }

    private static bool IsCurrentPlacement(ForcedPlacementPlan plan)
    {
        return plan.IsCurrent?.Invoke() ?? true;
    }

    /// <summary>
    /// Retries the respawn of the specified life with a growing delay while the coordinator reports that it
    /// could not start yet.
    /// </summary>
    /// <param name="life">The life token that owns the death.</param>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    private async ValueTask RespawnAfterDeathWithRetriesAsync(LifeToken life)
    {
        var delay = InitialRespawnDelay;
        var attempts = 0;
        try
        {
            while (!life.CancellationToken.IsCancellationRequested)
            {
                await Task.Delay(delay, life.CancellationToken).ConfigureAwait(false);
                if (await this.RespawnAfterDeathAsync(expectedLife: life).ConfigureAwait(false) != RespawnResult.Deferred)
                {
                    return;
                }

                attempts++;
                if (attempts >= MaxRespawnAttempts)
                {
                    this._player.Logger.LogError(
                        "Could not respawn player {Player} after {Attempts} attempts; disconnecting it instead of retrying forever.",
                        this._player,
                        attempts);
                    await this._player.DisconnectAsync().ConfigureAwait(false);
                    return;
                }

                delay = TimeSpan.FromMilliseconds(
                    Math.Min(delay.TotalMilliseconds * 2, MaxRespawnRetryDelay.TotalMilliseconds));
            }
        }
        catch (OperationCanceledException)
        {
            // The player left the game or a newer life replaced this one.
        }
        catch (Exception ex)
        {
            this._player.Logger.LogError(ex, "Unexpected error while waiting for the respawn of player {Player}.", this._player);
        }
    }

    /// <summary>
    /// Tries to advance the player into <see cref="PlayerState.ChangingMap"/>, closing an open interaction
    /// state first if necessary. The number of attempts is capped, so a broken participant can't spin forever.
    /// </summary>
    /// <param name="plan">The placement plan whose preparation runs under the state transition lock.</param>
    /// <returns><c>true</c> if the player entered <see cref="PlayerState.ChangingMap"/>; otherwise, <c>false</c>.</returns>
    private async ValueTask<bool> TryEnterChangingMapAsync(ForcedPlacementPlan plan)
    {
        for (var attempt = 0; attempt < MaxInteractionCleanupAttempts; attempt++)
        {
            State state;
            await using (var context = await this._player.PlayerState.TryBeginAdvanceToAsync(PlayerState.ChangingMap).ConfigureAwait(false))
            {
                state = this._player.PlayerState.CurrentState;
                context.Allowed &= IsCurrentPlacement(plan) && state != PlayerState.NpcDialogOpened;
                if (context.Allowed)
                {
                    try
                    {
                        context.Allowed &= plan.TryPrepare?.Invoke() ?? true;
                        return context.Allowed;
                    }
                    catch
                    {
                        context.Allowed = false;
                        throw;
                    }
                }

                if (!IsCurrentPlacement(plan) || !state.IsInteractionState())
                {
                    return false;
                }
            }

            if (!await this.TryCloseInteractionStateAsync(state, InteractionInterruption.ForcedPlacement).ConfigureAwait(false))
            {
                this._player.Logger.LogError(
                    "Could not leave interaction state {State} of player {Player} for a forced placement.",
                    state,
                    this._player);
                return false;
            }
        }

        this._player.Logger.LogError(
            "Gave up closing the interactions of player {Player} for a forced placement after {Attempts} attempts.",
            this._player,
            MaxInteractionCleanupAttempts);
        return false;
    }

    /// <summary>
    /// Claims the current death for a respawn attempt. When the death can't be claimed right now, the
    /// returned early result already describes the outcome; otherwise it is <c>null</c> and the caller
    /// owns the returned life and cancellation token source.
    /// </summary>
    /// <param name="gate">The gate which the caller requested, if any.</param>
    /// <param name="expectedLife">The life which scheduled this attempt, if any.</param>
    /// <returns>The claim.</returns>
    private async ValueTask<RespawnClaim> TryClaimRespawnAsync(ExitGate? gate, LifeToken? expectedLife)
    {
        using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            lock (this._syncRoot)
            {
                if (this._currentLife is not { } currentLife)
                {
                    // A death which was deferred while changing map has no life token yet. Keep the
                    // requested gate so the respawn still lands there once the death completes.
                    // A retry of an old life must not be kept alive by a newer pending death.
                    if (expectedLife is null && this._state == LifeState.DeathPending)
                    {
                        this.RememberRequestedGate(gate);
                        return new RespawnClaim(RespawnResult.Deferred, null, null);
                    }

                    return new RespawnClaim(RespawnResult.Abandoned, null, null);
                }

                if (expectedLife is not null && !ReferenceEquals(expectedLife, currentLife))
                {
                    return new RespawnClaim(RespawnResult.Abandoned, null, null);
                }

                if (this._state == LifeState.Respawning)
                {
                    // Another attempt is already running. Keep the timer alive, so a later deferral
                    // of that attempt still gets retried instead of leaving the player dead.
                    this.RememberRequestedGate(gate);
                    return new RespawnClaim(RespawnResult.Deferred, null, null);
                }

                if (this._state != LifeState.Dead)
                {
                    return new RespawnClaim(RespawnResult.Abandoned, null, null);
                }

                if (this._player.CurrentMap is null || this._player.PlayerState.CurrentState == PlayerState.ChangingMap)
                {
                    this.RememberRequestedGate(gate);
                    return new RespawnClaim(RespawnResult.Deferred, null, null);
                }

                this._state = LifeState.Respawning;
                return new RespawnClaim(null, currentLife, this._respawnCts);
            }
        }
    }

    /// <summary>
    /// Removes the death-specific state and resolves the gate, but only while the life is still claimed.
    /// A concurrent map change or a newer life aborts the preparation and defers the attempt.
    /// </summary>
    /// <param name="gate">The gate which the caller requested, if any.</param>
    /// <param name="life">The claimed life.</param>
    /// <returns>The resolved gate, and whether the attempt was deferred.</returns>
    private async ValueTask<(ExitGate? Gate, bool Deferred)> PrepareRespawnAsync(ExitGate? gate, LifeToken life)
    {
        await this._player.RemoveSummonAsync().ConfigureAwait(false);
        if (!this.IsLifeStillClaimed(life))
        {
            return (null, true);
        }

        await this._player.MagicEffectList.ClearEffectsAfterDeathAsync().ConfigureAwait(false);
        if (!this.IsLifeStillClaimed(life))
        {
            return (null, true);
        }

        if (gate is null)
        {
            // A caller may have requested a specific gate while this attempt was already running,
            // e.g. a Castle Siege respawn which raced the regular respawn timer.
            lock (this._syncRoot)
            {
                gate = this._requestedRespawnGate;
            }
        }

        gate ??= await this._mapTransitions.GetSpawnGateOfCurrentMapAsync().ConfigureAwait(false);
        if (!this.IsLifeStillClaimed(life))
        {
            return (null, true);
        }

        return (gate, false);
    }

    /// <summary>
    /// Resets the surviving duelist when this respawn completed a duel participant's death.
    /// </summary>
    private async ValueTask TryResetDuelPartnerAsync()
    {
        if (this._player.IsDisposed
            || this._player.IsDisposing
            || this._player.SelectedCharacter is null
            || !this.IsRespawnCompleted()
            || this._player.DuelRoom is not { } duelRoom)
        {
            return;
        }

        await duelRoom.RespawnSurvivingDuelistAsync(this._player).ConfigureAwait(false);
    }

    private bool IsPlayerEligibleForRespawn()
        => this.IsPlayerActive() && this._player.Vitals.IsDeathOwned;

    private bool IsPlayerActive()
        => !this._player.IsDisposed
            && !this._player.IsDisposing
            && this._player.SelectedCharacter is not null
            && !this._player.PlayerState.CurrentState.IsDisconnectedOrFinished();

    private bool IsRespawnCompleted()
    {
        lock (this._syncRoot)
        {
            return this._currentLife is null && this._state == LifeState.Alive;
        }
    }

    private void RememberRequestedGate(ExitGate? gate)
    {
        if (gate is not null)
        {
            this._requestedRespawnGate = gate;
        }
    }

    private async ValueTask DeferRespawnClaimAsync(LifeToken life)
    {
        using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            lock (this._syncRoot)
            {
                if (ReferenceEquals(this._currentLife, life) && this._state == LifeState.Respawning)
                {
                    this._state = LifeState.Dead;
                }
            }
        }
    }

    private void RecordPendingMapChangeDeath(IAttacker? killer)
    {
        lock (this._syncRoot)
        {
            this._pendingMapChangeDeath = new PendingDeath(killer, this._player.LastDeath);
            if (this._currentLife is null)
            {
                this._state = LifeState.DeathPending;
            }
        }
    }

    private async ValueTask ForceEnteredWorldAsync(State expectedState)
    {
        await using var context = await this._player.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        context.Allowed &= this._player.PlayerState.CurrentState == expectedState;
    }

    private async ValueTask<bool> ForceDeadStateAsync(IAttacker? killer)
    {
        var state = this._player.PlayerState.CurrentState;
        if (state == PlayerState.Dead)
        {
            return true;
        }

        if (state.IsDisconnectedOrFinished())
        {
            return false;
        }

        if (state == PlayerState.ChangingMap)
        {
            this.RecordPendingMapChangeDeath(killer);
            return false;
        }

        if (await this._player.PlayerState.TryAdvanceToAsync(PlayerState.Dead).ConfigureAwait(false))
        {
            return true;
        }

        if (await this._player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false))
        {
            return await this._player.PlayerState.TryAdvanceToAsync(PlayerState.Dead).ConfigureAwait(false);
        }

        return false;
    }

    private async ValueTask<bool> TryCloseInteractionStateAsync(State expectedState, InteractionInterruption reason)
    {
        if (this._player.PlayerState.CurrentState != expectedState)
        {
            return true;
        }

        await this.CloseInteractionStateAsync(expectedState, reason).ConfigureAwait(false);
        if (this._player.PlayerState.CurrentState != expectedState)
        {
            return true;
        }

        this._player.Logger.LogWarning(
            "Interaction state {State} of player {Player} did not close on its own; forcing the transition.",
            expectedState,
            this._player);
        await this.ForceEnteredWorldAsync(expectedState).ConfigureAwait(false);
        return this._player.PlayerState.CurrentState != expectedState;
    }

    private async ValueTask CloseInteractionStateAsync(State expectedState, InteractionInterruption reason)
    {
        if (expectedState.IsTradeState())
        {
            if (this._player.TradeSession is { } tradeSession)
            {
                // The session ends the trade and tells both clients about it; a bare cancel would leave the
                // window of the partner open. It's the same hook the participants are notified through.
                await tradeSession.OnInteractionInterruptedAsync(reason).ConfigureAwait(false);
            }
        }
        else if (expectedState == PlayerState.NpcDialogOpened)
        {
            this._player.ClearOpenedNpc();
        }
        else if (expectedState == PlayerState.PartyRequest)
        {
            this._player.ClearPartyInvitation();
        }
        else if (expectedState == PlayerState.GuildRequest)
        {
            this._player.LastGuildRequester = null;
        }
        else
        {
            // Every interaction state is handled above; any other state has no player-side state to release.
        }
    }

    /// <summary>
    /// A death which was recorded while the player was changing map, waiting for the client to arrive.
    /// </summary>
    /// <param name="Killer">The killer, if any.</param>
    /// <param name="Death">The death information of the hit which owned the life.</param>
    private readonly record struct PendingDeath(IAttacker? Killer, DeathInformation? Death);

    /// <summary>
    /// The result of claiming a death for a respawn attempt.
    /// </summary>
    /// <param name="EarlyResult">The outcome when the death couldn't be claimed; otherwise, <c>null</c>.</param>
    /// <param name="Life">The claimed life, when the claim succeeded.</param>
    /// <param name="Cts">The cancellation token source which belongs to the claimed life.</param>
    private readonly record struct RespawnClaim(RespawnResult? EarlyResult, LifeToken? Life, CancellationTokenSource? Cts);
}
