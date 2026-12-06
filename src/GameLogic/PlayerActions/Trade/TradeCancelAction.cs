// <copyright file="TradeCancelAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// Action to cancel the trade.
/// </summary>
public class TradeCancelAction : BaseTradeAction
{
    /// <summary>
    /// Cancels the trade.
    /// </summary>
    /// <param name="trader">The trader.</param>
    public async ValueTask CancelTradeAsync(ITrader trader)
    {
        using var loggerScope = (trader as Player)?.Logger.BeginScope(this.GetType());
        if (trader.TradeSession is not { } session)
        {
            trader.Logger.LogWarning("Trader {trader} invoked CancelTrade, but it probably wasn't in a trade.", trader.Name);
            return;
        }

        var tradingPartner = session.GetPartner(trader);
        if (!await session.TryCancelAsync().ConfigureAwait(false))
        {
            // The trade already ended, e.g. because it was finished or cancelled by the partner.
            // Announcing an end which this call didn't cause would cancel a successor trade.
            return;
        }

        await trader.InvokeViewPlugInAsync<ITradeFinishedPlugIn>(p => p.TradeFinishedAsync(TradeResult.Cancelled)).ConfigureAwait(false);
        if (tradingPartner is not null)
        {
            await tradingPartner.InvokeViewPlugInAsync<ITradeFinishedPlugIn>(p => p.TradeFinishedAsync(TradeResult.Cancelled)).ConfigureAwait(false);
        }
    }
}
