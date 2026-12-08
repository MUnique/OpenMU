// <copyright file="TradeButtonAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// Action to change the trade button state.
/// </summary>
public class TradeButtonAction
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

        if (trader.TradeSession is not { } session || session.GetPartner(trader) is not { } tradingPartner)
        {
            return;
        }

        if (trader.PlayerState.CurrentState != PlayerState.TradeButtonPressed
            || tradingPartner.PlayerState.CurrentState != PlayerState.TradeButtonPressed)
        {
            await tradingPartner.InvokeViewPlugInAsync<IChangeTradeButtonStatePlugIn>(p => p.ChangeTradeButtonStateAsync(TradeButtonState.Checked)).ConfigureAwait(false);
            return;
        }

        var result = await session.TryFinishAsync().ConfigureAwait(false);
        if (result is not { } tradeResult)
        {
            // A confirmation was taken back while this finish was starting, or the session already ended.
            return;
        }

        if (tradeResult == TradeResult.Success)
        {
            // The partner committed the trade without pressing its button again, so it has to see the
            // confirmation of the trader which closed it.
            await tradingPartner.InvokeViewPlugInAsync<IChangeTradeButtonStatePlugIn>(p => p.ChangeTradeButtonStateAsync(TradeButtonState.Checked)).ConfigureAwait(false);
        }
        else
        {
            (trader as Player)?.Logger.LogDebug("Cancelled the trade because of unfinished state. trader: {trader}, partner: {partner}", trader.Name, tradingPartner.Name);
        }

        await trader.InvokeViewPlugInAsync<ITradeFinishedPlugIn>(p => p.TradeFinishedAsync(tradeResult)).ConfigureAwait(false);
        await tradingPartner.InvokeViewPlugInAsync<ITradeFinishedPlugIn>(p => p.TradeFinishedAsync(tradeResult)).ConfigureAwait(false);
    }
}