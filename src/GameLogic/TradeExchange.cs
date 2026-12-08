// <copyright file="TradeExchange.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.GameLogic.PlayerActions.Trade;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Trade;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Commits the item and zen transfer of a <see cref="TradeSession"/>.
/// </summary>
internal sealed class TradeExchange
{
    private readonly TradeSession _session;

    private TradeExchange(TradeSession session)
    {
        this._session = session;
    }

    private ITrader Trader => this._session.Requester;

    private ITrader Partner => this._session.Responder;

    /// <summary>
    /// Executes the exchange of the offers of both participants of the session.
    /// </summary>
    /// <param name="session">The session whose offers are exchanged.</param>
    /// <returns>The result of the exchange.</returns>
    public static async ValueTask<TradeResult> ExecuteAsync(TradeSession session)
    {
        return await new TradeExchange(session).ExecuteCoreAsync().ConfigureAwait(false);
    }

    private static bool ExceedsMoneyLimit(ITrader receiver, int receivedMoney)
    {
        // Calculated as long, because the sum may not fit into an int, and would wrap to a negative value.
        var maximum = receiver.GameContext?.Configuration?.MaximumInventoryMoney ?? int.MaxValue;
        return receivedMoney > 0 && (long)receiver.Money + receivedMoney > maximum;
    }

    private static async ValueTask SendMoneyLimitMessagesAsync(ITrader receiver, ITrader giver)
    {
        if (!ExceedsMoneyLimit(receiver, giver.TradingMoney))
        {
            return;
        }

        if (receiver is Player receivingPlayer)
        {
            await receivingPlayer.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TradeZenLimitReached)).ConfigureAwait(false);
        }

        if (giver is Player givingPlayer)
        {
            await givingPlayer.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TradeZenLimitReachedByPartner), receiver.Name).ConfigureAwait(false);
        }
    }

    private static async ValueTask SendMessageAsync(ITrader trader, string messageKey)
    {
        if (trader is not Player player)
        {
            return;
        }

        try
        {
            await player.ShowLocalizedBlueMessageAsync(messageKey).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            trader.Logger.LogError(ex, "Error sending a message");
        }
    }

    private static async ValueTask<bool> TryMoveItemsAsync(ITrader receiver, ITrader giver)
    {
        if (giver.TemporaryStorage is not { Items: var items } || !items.Any())
        {
            return true;
        }

        // TryTakeAllAsync is all-or-nothing, so a failed move leaves the offer of the giver untouched.
        return await receiver.Inventory!.TryTakeAllAsync(giver.TemporaryStorage).ConfigureAwait(false);
    }

    private static async ValueTask MoveItemsBackAsync(ITrader receiver, ITrader giver, IEnumerable<(byte Slot, Item Item)> items)
    {
        foreach (var (slot, item) in items)
        {
            await receiver.Inventory!.RemoveItemAsync(item).ConfigureAwait(false);
            await giver.TemporaryStorage!.AddItemAsync(slot, item).ConfigureAwait(false);
        }
    }

    private static void CallPlugIn(IEnumerable<Item> items, ITrader source, ITrader target)
    {
        var point = target.GameContext.PlugInManager.GetPlugInPoint<IItemTradedToOtherPlayerPlugIn>();
        if (point is null)
        {
            return;
        }

        foreach (var item in items)
        {
            point.ItemTraded(source, target, item);
        }
    }

    private static void TakeOverItems(IEnumerable<Item> items, IContext newContext, IContext previousContext)
    {
        foreach (var item in items)
        {
            newContext.TakeOver(item, previousContext);
        }
    }

    private static void AttachTransferredItemsToPersistenceContext(IEnumerable<Item> items, IContext itemContext)
    {
        foreach (var item in items)
        {
            itemContext.AttachWithoutParent(item);
        }
    }

    private async ValueTask<TradeResult> ExecuteCoreAsync()
    {
        var trader = this.Trader;
        var partner = this.Partner;

        // Checked before anything is moved, so that the cancellation gives everything back. It's checked here,
        // and not only when the money is put into the trade, because the receiver may gain money in between.
        if (ExceedsMoneyLimit(trader, partner.TradingMoney) || ExceedsMoneyLimit(partner, trader.TradingMoney))
        {
            await SendMoneyLimitMessagesAsync(trader, partner).ConfigureAwait(false);
            await SendMoneyLimitMessagesAsync(partner, trader).ConfigureAwait(false);
            return TradeResult.Cancelled;
        }

        using var itemContext = trader.GameContext.PersistenceContextProvider.CreateNewTradeContext();
        var traderItems = trader.TemporaryStorage!.Items.ToList();
        var partnerItems = partner.TemporaryStorage!.Items.ToList();

        // Checked here, and not only when an item is moved into the trade: the temporary storage
        // is shared with other windows (e.g. the chaos machine), so it may already contain items.
        // Both are checked, so that each trader gets the message about their own items.
        if (!await this.CheckItemsAreTradableAsync(trader, traderItems).ConfigureAwait(false)
            || !await this.CheckItemsAreTradableAsync(partner, partnerItems).ConfigureAwait(false))
        {
            return TradeResult.Cancelled;
        }

        // The trade context takes over the items with their states: an item which was never saved yet
        // (e.g. crafted or bought shortly before) is inserted by it, and changes which weren't saved yet are
        // written. Attaching them as unchanged would update rows which don't exist yet, or lose these changes.
        TakeOverItems(traderItems, itemContext, trader.PersistenceContext);
        TakeOverItems(partnerItems, itemContext, partner.PersistenceContext);

        var itemsCommitted = false;
        try
        {
            if (!await this.TryMoveOffersAsync(trader, partner, partnerItems).ConfigureAwait(false))
            {
                return TradeResult.FailedByFullInventory;
            }

            if (!await itemContext.SaveChangesAsync().ConfigureAwait(false))
            {
                throw new InvalidOperationException("Trade item changes were not saved.");
            }

            itemsCommitted = true;

            // Item ownership is now committed. Move the escrowed money before any
            // post-commit attachment or client notification can fail.
            trader.Money += partner.TradingMoney;
            partner.Money += trader.TradingMoney;

            // Attaching a transferred item's entire graph would walk the receiving
            // inventory and can collide with items that context already tracks.
            AttachTransferredItemsToPersistenceContext(traderItems, partner.PersistenceContext);
            AttachTransferredItemsToPersistenceContext(partnerItems, trader.PersistenceContext);
            this.MarkTradeAsCompleted();
            CallPlugIn(traderItems, trader, partner);
            CallPlugIn(partnerItems, partner, trader);
            return TradeResult.Success;
        }
        catch (Exception exception)
        {
            if (itemsCommitted)
            {
                // SaveChanges already committed item ownership. Cancelling the trade
                // here would replay both inventory backups over the committed state.
                // A remaining attachment failure needs operator investigation, but it
                // must never turn a persisted trade into a reported cancellation.
                trader.Logger?.LogCritical(
                    exception,
                    "Trade was committed but post-commit completion failed. trader: {Trader}, partner: {Partner}.",
                    trader.Name,
                    partner.Name);
                this.MarkTradeAsCompleted();
                return TradeResult.Success;
            }

            await SendMessageAsync(trader, nameof(PlayerMessage.UnexpectedErrorDuringClosingTrade)).ConfigureAwait(false);
            await SendMessageAsync(partner, nameof(PlayerMessage.UnexpectedErrorDuringClosingTrade)).ConfigureAwait(false);
            trader.Logger?.LogError(exception, "An unexpected error occured during closing the trade. trader: {Trader}, partner: {Partner}", trader.Name, partner.Name);
            return TradeResult.Cancelled;
        }
        finally
        {
            if (!itemsCommitted)
            {
                // The items stay with their owners, so their contexts track them again, with their unsaved changes.
                TakeOverItems(traderItems, trader.PersistenceContext, itemContext);
                TakeOverItems(partnerItems, partner.PersistenceContext, itemContext);
            }
        }
    }

    private async ValueTask<bool> TryMoveOffersAsync(ITrader trader, ITrader partner, IReadOnlyList<Item> partnerItems)
    {
        // Snapshot the temporary-storage slots before TryMoveItemsAsync overwrites Item.ItemSlot with the receiver's inventory slot.
        var partnerItemSlots = partnerItems.Select(item => (item.ItemSlot, item)).ToList();
        if (!await TryMoveItemsAsync(trader, partner).ConfigureAwait(false))
        {
            await this.SendInventoryFullAsync(trader, partner).ConfigureAwait(false);
            return false;
        }

        if (await TryMoveItemsAsync(partner, trader).ConfigureAwait(false))
        {
            return true;
        }

        // The second half failed, so the first one has to give back what it already received.
        await MoveItemsBackAsync(trader, partner, partnerItemSlots).ConfigureAwait(false);
        await this.SendInventoryFullAsync(trader, partner).ConfigureAwait(false);
        return false;
    }

    private async ValueTask SendInventoryFullAsync(ITrader trader, ITrader partner)
    {
        // TODO: Maybe notify which player has the full inventory.
        await SendMessageAsync(trader, nameof(PlayerMessage.InventoryFull)).ConfigureAwait(false);
        await SendMessageAsync(partner, nameof(PlayerMessage.InventoryFull)).ConfigureAwait(false);
    }

    private async ValueTask<bool> CheckItemsAreTradableAsync(ITrader trader, IEnumerable<Item> items)
    {
        var notTradable = items.FirstOrDefault(item => item.Definition is { IsTradable: false } || item.IsTimeLimited());
        if (notTradable is null)
        {
            return true;
        }

        trader.Logger?.LogWarning(
            "Trader {0} offered {1}, which its item definition doesn't allow to trade. The trade is cancelled.",
            trader.Name,
            notTradable);
        await SendMessageAsync(trader, nameof(PlayerMessage.ItemCannotBeTraded)).ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Removes the trade from both participants and counts it once, for both the regular and the
    /// post-commit failure path.
    /// </summary>
    private void MarkTradeAsCompleted()
    {
        this._session.Complete();
        TradeMetrics.FinishedTrades.Add(1);
    }
}
