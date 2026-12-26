// <copyright file="TradeAcceptAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// Action to accept the trade.
/// </summary>
public class TradeAcceptAction
{
    /// <summary>
    /// Handles the trade request answer.
    /// </summary>
    /// <param name="tradeAccepter">The trader which answers the trade request.</param>
    /// <param name="accept">Indicates if the trader accepted the trade request.</param>
    public async ValueTask HandleTradeAcceptAsync(ITrader tradeAccepter, bool accept)
    {
        if (tradeAccepter.TradeSession is not { } session || session.GetPartner(tradeAccepter) is not { } tradePartner)
        {
            await this.AnswerAsync(tradeAccepter, false).ConfigureAwait(false);
            return;
        }

        if (ReferenceEquals(tradeAccepter, session.Requester))
        {
            // Only the requested participant may answer the request. A modified client could send the
            // answer of its partner otherwise, and open a trade window nobody asked for.
            tradeAccepter.Logger.LogWarning("Trader {0} tried to answer its own trade request.", tradeAccepter.Name);
            return;
        }

        if (tradeAccepter.PlayerState.CurrentState != PlayerState.TradeRequested)
        {
            return;
        }

        if (accept && ((tradeAccepter is Player { IsInteractionBlocked: true })
            || (tradePartner is Player { IsInteractionBlocked: true })))
        {
            accept = false;
        }

        if (accept && (tradeAccepter.HasOpenStore() || tradePartner.HasOpenStore()))
        {
            // The store may have been opened after the trade was requested.
            tradeAccepter.Logger.LogWarning("{0} or the trade partner {1} has an open store, cannot trade.", tradeAccepter.Name, tradePartner.Name);
            accept = false;
        }

        if (accept)
        {
            var openResult = await session.TryOpenAsync().ConfigureAwait(false);
            if (openResult == TradeOpenResult.Opened)
            {
                await this.AnswerAsync(tradeAccepter, true).ConfigureAwait(false);
                await this.AnswerAsync(tradePartner, true).ConfigureAwait(false);
                return;
            }

            if (openResult == TradeOpenResult.ClaimLost)
            {
                // Another call opened or ended the trade; it announces the outcome to both participants.
                return;
            }
        }

        if (!await session.TryCancelAsync().ConfigureAwait(false))
        {
            return;
        }

        await this.AnswerAsync(tradeAccepter, false).ConfigureAwait(false);
        await this.AnswerAsync(tradePartner, false).ConfigureAwait(false);
    }

    private async ValueTask AnswerAsync(ITrader trader, bool accepted)
    {
        await trader.InvokeViewPlugInAsync<IShowTradeRequestAnswerPlugIn>(p => p.ShowTradeRequestAnswerAsync(accepted)).ConfigureAwait(false);
    }
}