// <copyright file="TradeSession.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Threading;
using MUnique.OpenMU.GameLogic.PlayerActions.Trade;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.Trade;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Owns one trade: both participants, the inventory backups it created and the single point at which the trade ends.
/// </summary>
/// <remarks>
/// An action never acts on a partner it read before an <c>await</c>. It acts on this session, and a session
/// which already ended refuses every later caller. That way a stale continuation can neither move the items of
/// a successor trade nor announce an end which never happened.
/// </remarks>
public sealed class TradeSession
{
    private readonly HashSet<ITrader> _backedUpParticipants = new();
    private int _ended;

    private TradeSession(ITrader a, ITrader b)
    {
        this.A = a;
        this.B = b;
    }

    /// <summary>
    /// Gets the first participant.
    /// </summary>
    public ITrader A { get; }

    /// <summary>
    /// Gets the second participant.
    /// </summary>
    public ITrader B { get; }

    /// <summary>
    /// Gets a value indicating whether the trade has ended.
    /// </summary>
    public bool HasEnded => Volatile.Read(ref this._ended) != 0;

    /// <summary>
    /// Opens a trade between two participants.
    /// </summary>
    /// <param name="a">The first participant.</param>
    /// <param name="b">The second participant.</param>
    /// <returns>The new session.</returns>
    public static TradeSession Open(ITrader a, ITrader b)
    {
        var session = new TradeSession(a, b);
        a.TradeSession = session;
        b.TradeSession = session;
        return session;
    }

    /// <summary>
    /// Gets the other participant of the trade.
    /// </summary>
    /// <param name="trader">One of the participants.</param>
    /// <returns>The other participant, or <c>null</c> if the trader doesn't take part in this session.</returns>
    public ITrader? GetPartner(ITrader trader)
    {
        if (ReferenceEquals(trader, this.A))
        {
            return this.B;
        }

        return ReferenceEquals(trader, this.B) ? this.A : null;
    }

    /// <summary>
    /// Backs up the inventories of both participants, so that a cancellation can restore them.
    /// It has to be done before the participants are allowed to offer zen or items.
    /// </summary>
    /// <returns>
    /// <c>true</c>, if both halves are prepared; <c>false</c> when the trade must not be opened. A participant
    /// whose items couldn't be returned from the temporary storage keeps them there.
    /// </returns>
    public async ValueTask<bool> TryPrepareAsync()
    {
        return await this.TryPrepareParticipantAsync(this.A).ConfigureAwait(false)
               && await this.TryPrepareParticipantAsync(this.B).ConfigureAwait(false);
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

        BaseTradeAction.CancelledTrades.Add(1);
        await this.ReleaseParticipantAsync(this.A).ConfigureAwait(false);
        await this.ReleaseParticipantAsync(this.B).ConfigureAwait(false);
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
        var cancelRequired = false;
        await using (var firstScope = await first.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false))
        await using (var secondScope = await second.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false))
        {
            if (!firstScope.Allowed || !secondScope.Allowed)
            {
                firstScope.Allowed = false;
                secondScope.Allowed = false;
                cancelRequired = true;
            }
            else if (!IsConfirmed(first) || !IsConfirmed(second))
            {
                // A confirmation was taken back after the caller checked it. The trade stays open.
                firstScope.Allowed = false;
                secondScope.Allowed = false;
            }
            else if (!this.TryEnd())
            {
                firstScope.Allowed = false;
                secondScope.Allowed = false;
            }
            else
            {
                result = await TradeExchange.ExecuteAsync(this).ConfigureAwait(false);
                if (result != TradeResult.Success)
                {
                    firstScope.Allowed = false;
                    secondScope.Allowed = false;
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
            await this.ReleaseParticipantAsync(this.A).ConfigureAwait(false);
            await this.ReleaseParticipantAsync(this.B).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>
    /// Removes the trade from both participants and releases the temporary storages this session backed up.
    /// </summary>
    internal void Complete()
    {
        this.DiscardOffer(this.A);
        this.DiscardOffer(this.B);
    }

    private static bool IsConfirmed(ITrader trader)
    {
        return trader.PlayerState.CurrentState == PlayerState.TradeButtonPressed;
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

        bool wasBackedUp;
        lock (this._backedUpParticipants)
        {
            wasBackedUp = this._backedUpParticipants.Remove(trader);
        }

        await using var context = await trader.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        if (!context.Allowed)
        {
            // The participant is leaving anyway; the leave-game restore takes care of its backup.
            return;
        }

        if (wasBackedUp)
        {
            await this.RestoreInventoryAsync(trader).ConfigureAwait(false);
            trader.TemporaryStorage?.Clear();
        }

        this.Detach(trader);
    }

    private async ValueTask RestoreInventoryAsync(ITrader trader)
    {
        var zenBefore = trader.Money;
        var tradingMoney = trader.TradingMoney;
        trader.TradingMoney = 0;
        if (trader.BackupInventory is { } backupInventory)
        {
            trader.Inventory!.Clear();
            backupInventory.RestoreItemStates();
            foreach (var item in backupInventory.Items)
            {
                try
                {
                    if (!await trader.Inventory.AddItemAsync(item.ItemSlot, item).ConfigureAwait(false)
                        && !await trader.Inventory.AddItemAsync(item).ConfigureAwait(false))
                    {
                        trader.Logger.LogError("Failed to restore item {item} during trade cancellation for {trader}.", item, trader.Name);
                    }
                }
                catch (Exception ex)
                {
                    trader.Logger.LogError(ex, "Error restoring item {item} during trade cancellation for {trader}.", item, trader.Name);
                }
            }

            trader.BackupInventory = null;
        }

        // Only the zen of the trade window goes back. Restoring the zen of the backup instead would
        // revert every other change of the balance since the trade was opened.
        if (trader.Inventory is { } inventory)
        {
            inventory.ItemStorage.Money = BaseTradeAction.MoneyAfterReturn(zenBefore, tradingMoney);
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
        return Interlocked.CompareExchange(ref this._ended, 1, 0) == 0;
    }

    private (ITrader First, ITrader Second) OrderedParticipants()
    {
        // Both state locks are acquired in the same order by every trade, so two simultaneous
        // finishes can't wait for each other.
        return this.A.PlayerState.TransitionLockId <= this.B.PlayerState.TransitionLockId
            ? (this.A, this.B)
            : (this.B, this.A);
    }
}
