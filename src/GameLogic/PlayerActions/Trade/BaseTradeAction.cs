// <copyright file="BaseTradeAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using System.Diagnostics.Metrics;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Shared helpers of the trade actions.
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
    internal static Counter<int> FinishedTrades { get; } = TradeMeter.CreateCounter<int>("FinishedTradesCount");

    /// <summary>
    /// Gets the counter for cancelled trades.
    /// </summary>
    internal static Counter<int> CancelledTrades { get; } = TradeMeter.CreateCounter<int>("CancelledTradesCount");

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
    /// Sends the message to the trader.
    /// </summary>
    /// <param name="trader">The trader.</param>
    /// <param name="messageKey">The key of the message in <see cref="PlayerMessage"/>.</param>
    internal static async ValueTask SendMessageAsync(ITrader trader, string messageKey)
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
