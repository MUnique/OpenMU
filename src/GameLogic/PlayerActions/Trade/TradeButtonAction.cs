// <copyright file="TradeButtonAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Trade;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Action to change the trade button state.
/// </summary>
public class TradeButtonAction : BaseTradeAction
{
    /// <summary>
    /// Tries to change the trade button change to the new <paramref name="tradeButtonState"/>.
    /// </summary>
    /// <param name="trader">The trader.</param>
    /// <param name="tradeButtonState">The new state of the trade button.</param>
    public async ValueTask TradeButtonChangedAsync(ITrader trader, TradeButtonState tradeButtonState)
    {
        using var loggerScope = (trader as Player)?.Logger.BeginScope(this.GetType());
        var success = (tradeButtonState == TradeButtonState.Checked && await trader.PlayerState.TryAdvanceToAsync(PlayerState.TradeButtonPressed).ConfigureAwait(false))
                      || (tradeButtonState == TradeButtonState.Unchecked && await trader.PlayerState.TryAdvanceToAsync(PlayerState.TradeOpened).ConfigureAwait(false));
        if (!success)
        {
            return;
        }

        var tradingPartner = trader.TradingPartner;

        if (trader.PlayerState.CurrentState == PlayerState.TradeButtonPressed
            && tradingPartner is not null
            && tradingPartner.PlayerState.CurrentState == PlayerState.TradeButtonPressed)
        {
            TradeResult result = await this.InternalFinishTradeAsync(trader, tradingPartner).ConfigureAwait(false);
            if (result != TradeResult.Success)
            {
                await this.CancelTradeAsync(tradingPartner, false).ConfigureAwait(false);
                await this.CancelTradeAsync(trader, false).ConfigureAwait(false);
                (trader as Player)?.Logger.LogDebug($"Cancelled the trade because of unfinished state. trader: {trader.Name}, partner:{tradingPartner.Name}");
            }

            await trader.InvokeViewPlugInAsync<ITradeFinishedPlugIn>(p => p.TradeFinishedAsync(result)).ConfigureAwait(false);
            await tradingPartner.InvokeViewPlugInAsync<ITradeFinishedPlugIn>(p => p.TradeFinishedAsync(result)).ConfigureAwait(false);
        }
        else if (tradingPartner is not null)
        {
            await tradingPartner.InvokeViewPlugInAsync<IChangeTradeButtonStatePlugIn>(p => p.ChangeTradeButtonStateAsync(TradeButtonState.Checked)).ConfigureAwait(false);
        }
        else
        {
            // nothing to do.
        }
    }

    private static async ValueTask<bool> TryAddItemsOfTradingPartnerAsync(ITrader trader)
    {
        if (trader.TradingPartner?.TemporaryStorage?.Items.Any() ?? false)
        {
            return await trader.Inventory!.TryTakeAllAsync(trader.TradingPartner.TemporaryStorage!).ConfigureAwait(false);
        }

        return true;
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

    private static void TakeOverItems(IEnumerable<Item> items, IContext newContext, IContext previousContext)
    {
        foreach (var item in items)
        {
            newContext.TakeOver(item, previousContext);
        }
    }

    private async ValueTask<TradeResult> InternalFinishTradeAsync(ITrader trader, ITrader tradingPartner)
    {
        await using var context = await trader.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        await using var partnerContext = await tradingPartner.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        if (!context.Allowed || !partnerContext.Allowed)
        {
            context.Allowed = false;
            partnerContext.Allowed = false;
            (trader as Player)?.Logger.LogDebug($"Unexpected player states. {trader.Name}:{trader.PlayerState}, {tradingPartner.Name}:{tradingPartner.PlayerState}");
            return TradeResult.Cancelled;
        }

        // Checked before anything is moved, so that the cancellation gives everything back. It's checked here,
        // and not only when the money is put into the trade, because the receiver may gain money in between.
        if (ExceedsMoneyLimit(trader, tradingPartner.TradingMoney) || ExceedsMoneyLimit(tradingPartner, trader.TradingMoney))
        {
            await SendMoneyLimitMessagesAsync(trader, tradingPartner).ConfigureAwait(false);
            await SendMoneyLimitMessagesAsync(tradingPartner, trader).ConfigureAwait(false);
            return TradeResult.Cancelled;
        }

        using var itemContext = trader.GameContext.PersistenceContextProvider.CreateNewTradeContext();
        var traderItems = trader.TemporaryStorage!.Items.ToList();
        var tradePartnerItems = tradingPartner.TemporaryStorage!.Items.ToList();

        // Checked here, and not only when an item is moved into the trade: the temporary storage
        // is shared with other windows (e.g. the chaos machine), so it may already contain items.
        // Both are checked, so that each trader gets the message about their own items.
        var traderItemsAreTradable = await this.CheckItemsAreTradableAsync(trader, traderItems).ConfigureAwait(false);
        var partnerItemsAreTradable = await this.CheckItemsAreTradableAsync(tradingPartner, tradePartnerItems).ConfigureAwait(false);
        if (!traderItemsAreTradable || !partnerItemsAreTradable)
        {
            return TradeResult.Cancelled;
        }

        // The trade context takes over the items with their states: an item which was never saved yet
        // (e.g. crafted or bought shortly before) is inserted by it, and changes which weren't saved yet are
        // written. Attaching them as unchanged would update rows which don't exist yet, or lose these changes.
        TakeOverItems(traderItems, itemContext, trader.PersistenceContext);
        TakeOverItems(tradePartnerItems, itemContext, tradingPartner.PersistenceContext);

        var itemsCommitted = false;
        try
        {
            if (!await TryAddItemsOfTradingPartnerAsync(trader).ConfigureAwait(false) || !await TryAddItemsOfTradingPartnerAsync(tradingPartner).ConfigureAwait(false))
            {
                // TODO: Maybe notify which player has the full inventory.
                await this.SendMessageAsync(trader, nameof(PlayerMessage.InventoryFull)).ConfigureAwait(false);
                await this.SendMessageAsync(tradingPartner, nameof(PlayerMessage.InventoryFull)).ConfigureAwait(false);
                return TradeResult.FailedByFullInventory;
            }

            if (!await itemContext.SaveChangesAsync().ConfigureAwait(false))
            {
                throw new InvalidOperationException("Trade item changes were not saved.");
            }

            itemsCommitted = true;

            // Item ownership is now committed. Move the escrowed money before any
            // post-commit attachment or client notification can fail.
            trader.Money += tradingPartner.TradingMoney;
            tradingPartner.Money += trader.TradingMoney;

            // Attaching a transferred item's entire graph would walk the receiving
            // inventory and can collide with items that context already tracks.
            this.AttachTransferredItemsToPersistenceContext(traderItems, tradingPartner.PersistenceContext);
            this.AttachTransferredItemsToPersistenceContext(tradePartnerItems, trader.PersistenceContext);
            await tradingPartner.InvokeViewPlugInAsync<IChangeTradeButtonStatePlugIn>(p => p.ChangeTradeButtonStateAsync(TradeButtonState.Checked)).ConfigureAwait(false);
            this.ResetTradeState(tradingPartner);
            this.ResetTradeState(trader);
            this.CallPlugIn(traderItems, trader, tradingPartner);
            this.CallPlugIn(tradePartnerItems, tradingPartner, trader);
            FinishedTrades.Add(1);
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
                (trader as Player)?.Logger.LogCritical(
                    exception,
                    "Trade was committed but post-commit completion failed. trader: {Trader}, partner: {Partner}.",
                    trader.Name,
                    tradingPartner.Name);
                this.ResetTradeState(tradingPartner);
                this.ResetTradeState(trader);
                FinishedTrades.Add(1);
                return TradeResult.Success;
            }

            await this.SendMessageAsync(trader, nameof(PlayerMessage.UnexpectedErrorDuringClosingTrade)).ConfigureAwait(false);
            await this.SendMessageAsync(tradingPartner, nameof(PlayerMessage.UnexpectedErrorDuringClosingTrade)).ConfigureAwait(false);
            context.Allowed = false;
            partnerContext.Allowed = false;
            (trader as Player)?.Logger.LogError(exception, $"An unexpected error occured during closing the trade. trader: {trader.Name}, partner:{tradingPartner.Name}");
            return TradeResult.Cancelled;
        }
        finally
        {
            if (!itemsCommitted)
            {
                // The items stay with their owners, so their contexts track them again, with their unsaved changes.
                TakeOverItems(traderItems, trader.PersistenceContext, itemContext);
                TakeOverItems(tradePartnerItems, tradingPartner.PersistenceContext, itemContext);
            }
        }
    }

    private async ValueTask<bool> CheckItemsAreTradableAsync(ITrader trader, IEnumerable<Item> items)
    {
        var notTradable = items.FirstOrDefault(item => item.Definition is { IsTradable: false } || item.IsTimeLimited());
        if (notTradable is null)
        {
            return true;
        }

        (trader as Player)?.Logger.LogWarning(
            "Trader {0} offered {1}, which its item definition doesn't allow to trade. The trade is cancelled.",
            trader.Name,
            notTradable);
        await this.SendMessageAsync(trader, nameof(PlayerMessage.ItemCannotBeTraded)).ConfigureAwait(false);
        return false;
    }

    private void CallPlugIn(IEnumerable<Item> items, ITrader source, ITrader target)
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

    private void AttachTransferredItemsToPersistenceContext(IEnumerable<Item> items, IContext itemContext)
    {
        foreach (var item in items)
        {
            itemContext.AttachWithoutParent(item);
        }
    }
}