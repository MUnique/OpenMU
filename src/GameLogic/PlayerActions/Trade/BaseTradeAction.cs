// <copyright file="BaseTradeAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using System.Diagnostics.Metrics;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Action to cancel a trade.
/// </summary>
public class BaseTradeAction
{
    private static readonly Meter TradeMeter = new(MeterName);

    /// <summary>
    /// Gets the name of the meter of this class.
    /// </summary>
    internal static string MeterName => typeof(BaseTradeAction).Namespace ?? nameof(BaseTradeAction);

    /// <summary>
    /// Gets the counter for finished trades.
    /// </summary>
    protected static Counter<int> FinishedTrades { get; } = TradeMeter.CreateCounter<int>("FinishedTradesCount");

    /// <summary>
    /// Gets the counter for cancelled trades.
    /// </summary>
    private static Counter<int> CancelledTrades { get; } = TradeMeter.CreateCounter<int>("CancelledTradesCount");

    /// <summary>
    /// Determines whether the trader has an open personal store.
    /// </summary>
    /// <param name="trader">The trader.</param>
    /// <returns><c>true</c>, if the trader has an open personal store; otherwise, <c>false</c>.</returns>
    internal static bool HasOpenStore(ITrader trader)
    {
        return trader is Player { ShopStorage.StoreOpen: true };
    }

    /// <summary>
    /// Calculates the money of a trader after the zen of the trade window was returned.
    /// </summary>
    /// <param name="money">The current money of the trader.</param>
    /// <param name="tradingMoney">The money of the trade window.</param>
    /// <returns>The money of the trader after the zen of the trade window was returned.</returns>
    /// <remarks>
    /// The zen of the trade window was taken from the inventory before, so it's given back even if it
    /// exceeds the configured maximum. It's calculated as long, so that it can't wrap to a negative value.
    /// </remarks>
    internal static int MoneyAfterReturn(int money, int tradingMoney)
    {
        return (int)Math.Min((long)money + Math.Max(tradingMoney, 0), int.MaxValue);
    }

    /// <summary>
    /// Cancels the trade.
    /// </summary>
    /// <param name="trader">The trader.</param>
    /// <param name="checkState">If set to <c>true</c>, the player state is checked. Otherwise, it's ignored.</param>
    protected async ValueTask CancelTradeAsync(ITrader trader, bool checkState = true)
    {
        CancelledTrades.Add(1);
        await using (var context = await trader.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false))
        {
            if (checkState && !context.Allowed)
            {
                return;
            }

            var zenBefore = trader.Money;
            var tradingMoney = trader.TradingMoney;
            trader.TradingMoney = 0;
            if (trader.BackupInventory != null)
            {
                trader.Inventory!.Clear();
                trader.BackupInventory.RestoreItemStates();
                foreach (var item in trader.BackupInventory.Items)
                {
                    try
                    {
                        if (!await trader.Inventory.AddItemAsync(item.ItemSlot, item).ConfigureAwait(false)
                            && !await trader.Inventory.AddItemAsync(item).ConfigureAwait(false))
                        {
                            trader.Logger.LogError(
                                "Failed to restore item {item} during trade cancellation for {trader}.",
                                item,
                                trader.Name);
                        }
                    }
                    catch (Exception ex)
                    {
                        trader.Logger.LogError(
                            ex,
                            "Error restoring item {item} during trade cancellation for {trader}.",
                            item,
                            trader.Name);
                    }
                }

                trader.BackupInventory = null;
            }

            // Only the zen of the trade window goes back. Restoring the zen of the backup instead would
            // revert every other change of the balance since the trade was opened.
            if (trader.Inventory is { } inventory)
            {
                inventory.ItemStorage.Money = MoneyAfterReturn(zenBefore, tradingMoney);
            }

            if (trader.Money != zenBefore)
            {
                // The zen of the trade window is back in the inventory, so the client needs to know.
                await trader.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);
            }
        }

        this.ResetTradeState(trader);
    }

    /// <summary>
    /// Resets the trade.
    /// </summary>
    /// <param name="trader">The trader.</param>
    protected void ResetTradeState(ITrader trader)
    {
        trader.TradingPartner = null;
        trader.TradingMoney = 0;
        trader.BackupInventory = null;
        trader.TemporaryStorage!.Clear();
    }

    /// <summary>
    /// Sends the message to the trader.
    /// </summary>
    /// <param name="trader">The trader.</param>
    /// <param name="messageKey">The key of the message in <see cref="PlayerMessage"/>.</param>
    protected async ValueTask SendMessageAsync(ITrader trader, string messageKey)
    {
        if (trader is Player player)
        {
            try
            {
                await player.ShowLocalizedBlueMessageAsync(messageKey).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                trader.Logger.LogError(ex, "Error sending a message");
            }
        }
    }
}
