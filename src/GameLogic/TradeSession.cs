// <copyright file="TradeSession.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.GameLogic.PlayerActions.Trade;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// Owns one trade: both participants, the inventory backups it created and the single transition which ends it.
/// </summary>
/// <remarks>
/// An action never acts on a partner it read before an <c>await</c>. It acts on this session, and a session
/// which already ended refuses every later caller. That way a stale continuation can neither move the items of
/// a successor trade nor announce an end which never happened.
/// </remarks>
public sealed class TradeSession : IInteractionParticipant
{
    private readonly HashSet<ITrader> _backedUpParticipants = new();

    private readonly object _phaseLock = new();

    private Phase _phase;

    private bool _wasOpened;

    private TradeSession(ITrader requester, ITrader responder)
    {
        this.Requester = requester;
        this.Responder = responder;
    }

    /// <summary>
    /// The lifecycle of the trade. Only one caller may advance it, and only one may end it.
    /// </summary>
    private enum Phase
    {
        /// <summary>
        /// The request was sent to the responder, who didn't answer yet.
        /// </summary>
        Requested,

        /// <summary>
        /// One accept is backing up the inventories.
        /// </summary>
        Opening,

        /// <summary>
        /// The trade is open, and both participants may offer items and zen.
        /// </summary>
        Open,

        /// <summary>
        /// The trade is over; nothing may act on it anymore.
        /// </summary>
        Ended,
    }

    /// <summary>
    /// Gets the participant which requested the trade.
    /// </summary>
    public ITrader Requester { get; }

    /// <summary>
    /// Gets the participant which got requested.
    /// </summary>
    public ITrader Responder { get; }

    /// <summary>
    /// Gets a value indicating whether the trade has ended.
    /// </summary>
    public bool HasEnded
    {
        get
        {
            lock (this._phaseLock)
            {
                return this._phase == Phase.Ended;
            }
        }
    }

    /// <summary>
    /// Creates a session for a trade request and assigns it to both participants.
    /// </summary>
    /// <param name="requester">The participant which requests the trade.</param>
    /// <param name="responder">The participant which gets requested.</param>
    /// <returns>
    /// The new session, or <c>null</c> if the participants are the same or one of them already takes part
    /// in another trade.
    /// </returns>
    public static TradeSession? Create(ITrader requester, ITrader responder)
    {
        if (ReferenceEquals(requester, responder)
            || requester.TradeSession is not null
            || responder.TradeSession is not null)
        {
            return null;
        }

        var session = new TradeSession(requester, responder);
        requester.TradeSession = session;
        responder.TradeSession = session;
        if (requester is Player requesterPlayer)
        {
            requesterPlayer.RegisterInteractionParticipant(session);
        }

        if (responder is Player responderPlayer)
        {
            responderPlayer.RegisterInteractionParticipant(session);
        }

        return session;
    }

    /// <summary>
    /// Gets the other participant of the trade.
    /// </summary>
    /// <param name="trader">One of the participants.</param>
    /// <returns>The other participant, or <c>null</c> if the trader doesn't take part in this session.</returns>
    public ITrader? GetPartner(ITrader trader)
    {
        if (ReferenceEquals(trader, this.Requester))
        {
            return this.Responder;
        }

        return ReferenceEquals(trader, this.Responder) ? this.Requester : null;
    }

    /// <summary>
    /// Ends the trade and gives both participants back what they offered.
    /// </summary>
    /// <returns><c>true</c>, if this call ended the trade; <c>false</c> if it had already ended.</returns>
    public async ValueTask<bool> TryCancelAsync()
    {
        if (!this.TryEnd())
        {
            return false;
        }

        var offers = this.CaptureOffers();
        await this.ReleaseParticipantsAsync().ConfigureAwait(false);
        await this.NotifyEndedAsync(TradeResult.Cancelled, offers).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Exchanges the offers of both participants, if both still confirmed them.
    /// </summary>
    /// <returns>
    /// The result which should be announced, or <c>null</c> if nothing happened because a confirmation was
    /// withdrawn or the trade had already ended. In that case the trade stays open.
    /// </returns>
    public async ValueTask<TradeResult?> TryFinishAsync()
    {
        if (this.HasEnded)
        {
            return null;
        }

        var (first, second) = this.OrderedParticipants();
        TradeResult? result = null;
        (TradeOffer Requester, TradeOffer Responder)? offers = null;
        var cancelRequired = false;
        await using (var firstScope = await first.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false))
        await using (var secondScope = await second.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false))
        {
            if (!firstScope.Allowed || !secondScope.Allowed)
            {
                Abort(firstScope, secondScope);
                cancelRequired = true;
            }
            else if ((first is Player { IsInteractionBlocked: true })
                || (second is Player { IsInteractionBlocked: true }))
            {
                // A death or forced placement is already reserved for one of the participants, so the
                // offer must not be exchanged.
                Abort(firstScope, secondScope);
                cancelRequired = true;
            }
            else if (!IsConfirmed(first) || !IsConfirmed(second) || !this.TryEnd())
            {
                // Either a confirmation was taken back after the caller checked it (trade stays open),
                // or another caller already claimed the end of the session.
                Abort(firstScope, secondScope);
            }
            else
            {
                // The exchange empties the temporary storages, so the offers are captured before it.
                offers = this.CaptureOffers();
                result = await TradeExchange.ExecuteAsync(this).ConfigureAwait(false);
                if (result != TradeResult.Success)
                {
                    Abort(firstScope, secondScope);
                }
            }
        }

        if (cancelRequired)
        {
            return await this.TryCancelAsync().ConfigureAwait(false)
                ? TradeResult.Cancelled
                : null;
        }

        if (result is { } tradeResult && tradeResult != TradeResult.Success)
        {
            await this.ReleaseParticipantsAsync().ConfigureAwait(false);
        }

        if (result is { } endResult && offers is { } endOffers)
        {
            await this.NotifyEndedAsync(endResult, endOffers).ConfigureAwait(false);
        }

        return result;
    }

    /// <inheritdoc />
    public ValueTask OnInteractionInterruptedAsync(InteractionInterruption reason) => this.CancelIfNotEndedAsync();

    /// <summary>
    /// Cancels the trade and tells both participants, so that the partner doesn't stay stuck, e.g.
    /// because the other one dies or disconnects.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal async ValueTask CancelIfNotEndedAsync()
    {
        if (!await this.TryCancelAsync().ConfigureAwait(false))
        {
            // The trade has already ended, e.g. because it was finished or cancelled by the partner.
            return;
        }

        await this.Requester.InvokeViewPlugInAsync<ITradeFinishedPlugIn>(p => p.TradeFinishedAsync(TradeResult.Cancelled)).ConfigureAwait(false);
        await this.Responder.InvokeViewPlugInAsync<ITradeFinishedPlugIn>(p => p.TradeFinishedAsync(TradeResult.Cancelled)).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens the trade: backs up both inventories, and only then allows items and zen in the trade window.
    /// </summary>
    /// <returns>
    /// <see cref="TradeOpenResult.Opened"/> if this call opened the trade. <see cref="TradeOpenResult.Failed"/>
    /// if this call owned the attempt and it failed, so the caller has to cancel the trade.
    /// <see cref="TradeOpenResult.ClaimLost"/> if another call owns the attempt or the trade already ended;
    /// the caller must neither answer nor cancel then, because the owning call announces the outcome.
    /// </returns>
    internal async ValueTask<TradeOpenResult> TryOpenAsync()
    {
        if (!this.TrySetPhase(Phase.Requested, Phase.Opening))
        {
            return TradeOpenResult.ClaimLost;
        }

        try
        {
            if (!await this.TryPrepareAsync().ConfigureAwait(false)
                || !this.TrySetPhase(Phase.Opening, Phase.Open))
            {
                return TradeOpenResult.Failed;
            }

            if (!await this.Requester.PlayerState.TryAdvanceToAsync(PlayerState.TradeOpened).ConfigureAwait(false)
                || !await this.Responder.PlayerState.TryAdvanceToAsync(PlayerState.TradeOpened).ConfigureAwait(false))
            {
                return TradeOpenResult.Failed;
            }

            return TradeOpenResult.Opened;
        }
        catch (Exception ex)
        {
            this.Requester.Logger.LogError(ex, "Error while opening a trade between {requester} and {responder}", this.Requester.Name, this.Responder.Name);
            return TradeOpenResult.Failed;
        }
    }

    /// <summary>
    /// Removes the trade from both participants and releases the temporary storages this session backed up.
    /// </summary>
    internal void Complete()
    {
        this.DiscardOffer(this.Requester);
        this.DiscardOffer(this.Responder);
    }

    /// <summary>
    /// Takes both state scopes back, so that the participants keep their state.
    /// </summary>
    /// <param name="first">The scope of the first participant.</param>
    /// <param name="second">The scope of the second participant.</param>
    private static void Abort(StateMachine.StateChangeContext first, StateMachine.StateChangeContext second)
    {
        first.Allowed = false;
        second.Allowed = false;
    }

    private static TradeOffer CaptureOffer(ITrader trader)
    {
        return new TradeOffer(trader, trader.TradingMoney, trader.TemporaryStorage?.Items.ToList() ?? []);
    }

    private static bool IsConfirmed(ITrader trader)
    {
        return trader.PlayerState.CurrentState == PlayerState.TradeButtonPressed;
    }

    /// <summary>
    /// Backs up the inventories of both participants, so that a cancellation can restore them.
    /// It has to be done before the participants are allowed to offer zen or items.
    /// </summary>
    /// <returns>
    /// <c>true</c>, if both halves are prepared; <c>false</c> when the trade must not be opened. A participant
    /// whose items couldn't be returned from the temporary storage keeps them there.
    /// </returns>
    private async ValueTask<bool> TryPrepareAsync()
    {
        return await this.TryPrepareParticipantAsync(this.Requester).ConfigureAwait(false)
               && await this.TryPrepareParticipantAsync(this.Responder).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends the trade for both participants.
    /// </summary>
    /// <remarks>
    /// The cancelled counter is incremented once per participant, as it was when every participant was
    /// cancelled on its own, so the metric keeps its meaning.
    /// </remarks>
    private async ValueTask ReleaseParticipantsAsync()
    {
        foreach (var participant in new[] { this.Requester, this.Responder })
        {
            TradeMetrics.CancelledTrades.Add(1);
            await this.ReleaseParticipantAsync(participant).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Takes what both participants offered, before the end of the trade changes or empties it.
    /// </summary>
    /// <returns>The offers of the requester and of the responder.</returns>
    private (TradeOffer Requester, TradeOffer Responder) CaptureOffers()
    {
        return (CaptureOffer(this.Requester), CaptureOffer(this.Responder));
    }

    /// <summary>
    /// Tells the plugins that the trade ended. Trades which never got opened aren't reported.
    /// </summary>
    private async ValueTask NotifyEndedAsync(TradeResult result, (TradeOffer Requester, TradeOffer Responder) offers)
    {
        bool wasOpened;
        lock (this._phaseLock)
        {
            wasOpened = this._wasOpened;
        }

        if (!wasOpened || this.Requester.GameContext?.PlugInManager is not { } plugInManager)
        {
            return;
        }

        var args = new TradeEndedArgs(result, offers.Requester, offers.Responder);
        await plugInManager.NotifyPlugInsAsync<ITradeEndedPlugIn>(p => p.TradeEndedAsync(args), this.Requester.Logger).ConfigureAwait(false);
    }

    private async ValueTask<bool> TryPrepareParticipantAsync(ITrader trader)
    {
        // First make sure that all items which could be transferred are already present in the database.
        await trader.SaveProgressAsync().ConfigureAwait(false);
        if (!this.IsCurrent(trader))
        {
            // A successor trade took over while the progress was saved. Its state must not be touched.
            return false;
        }

        // Items which another window (e.g. the chaos machine) left in the temporary storage go back to the
        // inventory first. They are shown in the trade window, and a cancellation would restore the backup
        // below instead of them.
        if (trader.TemporaryStorage is { } temporaryStorage && temporaryStorage.Items.Any())
        {
            if (!await trader.Inventory!.TryTakeAllAsync(temporaryStorage).ConfigureAwait(false))
            {
                trader.Logger.LogWarning("Could not return the items of the temporary storage of {trader} to the inventory before opening a trade.", trader);
                return false;
            }

            if (!this.IsCurrent(trader))
            {
                return false;
            }
        }

        lock (this._backedUpParticipants)
        {
            if (!this.IsCurrent(trader))
            {
                return false;
            }

            trader.BackupInventory = new BackupItemStorage(trader.Inventory!.ItemStorage);
            trader.TradingMoney = 0;
            this._backedUpParticipants.Add(trader);
        }

        return true;
    }

    private async ValueTask ReleaseParticipantAsync(ITrader trader)
    {
        if (!ReferenceEquals(trader.TradeSession, this))
        {
            // A successor trade owns this participant now; its inventory and its state must not be touched.
            return;
        }

        // A death already owns the state, and its respawn ends that life. Advancing the participant to
        // the world here would announce a living player which still waits for its respawn.
        if (trader.PlayerState.CurrentState != PlayerState.Dead)
        {
            await using var context = await trader.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
            if (!context.Allowed)
            {
                // The participant is leaving anyway; the leave-game restore takes care of its backup.
                return;
            }
        }

        await this.DiscardBackupAsync(trader).ConfigureAwait(false);
        this.Detach(trader);
    }

    /// <summary>
    /// Gives a backed-up participant its inventory back and clears the temporary storage of the offer.
    /// </summary>
    /// <param name="trader">The participant.</param>
    private async ValueTask DiscardBackupAsync(ITrader trader)
    {
        bool wasBackedUp;
        lock (this._backedUpParticipants)
        {
            wasBackedUp = this._backedUpParticipants.Remove(trader);
        }

        if (wasBackedUp)
        {
            await this.RestoreInventoryAsync(trader).ConfigureAwait(false);
            trader.TemporaryStorage?.Clear();
        }
    }

    private async ValueTask RestoreInventoryAsync(ITrader trader)
    {
        var zenBefore = trader.Money;
        var tradingMoney = trader.TradingMoney;
        trader.TradingMoney = 0;
        if (trader.BackupInventory is { } backupInventory)
        {
            await backupInventory.RestoreToAsync(trader.Inventory!, trader.Logger).ConfigureAwait(false);
            trader.BackupInventory = null;
        }

        // Only the zen of the trade window goes back. Restoring the zen of the backup instead would
        // revert every other change of the balance since the trade was opened.
        if (trader.Inventory is { } inventory)
        {
            inventory.ReturnTradedZen(tradingMoney);
        }

        if (trader.Money != zenBefore)
        {
            // The zen of the trade window is back in the inventory, so the client needs to know.
            await trader.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);
        }
    }

    private void DiscardOffer(ITrader trader)
    {
        bool wasBackedUp;
        lock (this._backedUpParticipants)
        {
            wasBackedUp = this._backedUpParticipants.Remove(trader);
        }

        if (wasBackedUp)
        {
            trader.BackupInventory = null;
            trader.TemporaryStorage?.Clear();
        }

        this.Detach(trader);
    }

    private void Detach(ITrader trader)
    {
        if (!ReferenceEquals(trader.TradeSession, this))
        {
            return;
        }

        trader.TradeSession = null;
        trader.TradingMoney = 0;
    }

    private bool IsCurrent(ITrader trader)
    {
        return !this.HasEnded && ReferenceEquals(trader.TradeSession, this);
    }

    private bool TryEnd()
    {
        lock (this._phaseLock)
        {
            if (this._phase == Phase.Ended)
            {
                return false;
            }

            this._phase = Phase.Ended;
        }

        this.UnregisterParticipants();
        return true;
    }

    private void UnregisterParticipants()
    {
        if (this.Requester is Player requester)
        {
            requester.UnregisterInteractionParticipant(this);
        }

        if (this.Responder is Player responder)
        {
            responder.UnregisterInteractionParticipant(this);
        }
    }

    private bool TrySetPhase(Phase expected, Phase next)
    {
        lock (this._phaseLock)
        {
            if (this._phase != expected)
            {
                return false;
            }

            this._phase = next;
            this._wasOpened |= next == Phase.Open;
            return true;
        }
    }

    private (ITrader First, ITrader Second) OrderedParticipants()
    {
        // Both state locks are acquired in the same order by every trade, so two simultaneous
        // finishes can't wait for each other.
        return this.Requester.PlayerState.TransitionLockId <= this.Responder.PlayerState.TransitionLockId
            ? (this.Requester, this.Responder)
            : (this.Responder, this.Requester);
    }
}
