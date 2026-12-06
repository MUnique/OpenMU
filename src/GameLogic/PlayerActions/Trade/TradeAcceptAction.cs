// <copyright file="TradeAcceptAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// Action to accept the trade.
/// </summary>
public class TradeAcceptAction : BaseTradeAction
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

        if (tradeAccepter.PlayerState.CurrentState != PlayerState.TradeRequested)
        {
            return;
        }

        if (accept && (HasOpenStore(tradeAccepter) || HasOpenStore(tradePartner)))
        {
            // The store may have been opened after the trade was requested.
            // See PlayerState.AllowsPersonalStoreTransactions why a store and a trade exclude each other.
            tradeAccepter.Logger.LogWarning("{0} or the trade partner {1} has an open store, cannot trade.", tradeAccepter.Name, tradePartner.Name);
            accept = false;
        }

        if (accept && await this.TryOpenAsync(session).ConfigureAwait(false))
        {
            await this.AnswerAsync(tradeAccepter, true).ConfigureAwait(false);
            await this.AnswerAsync(tradePartner, true).ConfigureAwait(false);
            return;
        }

        if (!await session.TryCancelAsync().ConfigureAwait(false))
        {
            return;
        }

        await this.AnswerAsync(tradeAccepter, false).ConfigureAwait(false);
        await this.AnswerAsync(tradePartner, false).ConfigureAwait(false);
    }

    private async ValueTask<bool> TryOpenAsync(TradeSession session)
    {
        try
        {
            // The backups of both traders have to exist before the state allows to put zen or items
            // into the trade. Otherwise, zen or items which are put into the trade in between would
            // already be missing in the backup, and wouldn't come back when the trade is cancelled.
            if (!await session.TryPrepareAsync().ConfigureAwait(false))
            {
                return false;
            }

            return await session.A.PlayerState.TryAdvanceToAsync(PlayerState.TradeOpened).ConfigureAwait(false)
                   && await session.B.PlayerState.TryAdvanceToAsync(PlayerState.TradeOpened).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            session.A.Logger.LogError(ex, "Error while opening a trade between {tradeAccepter} and {tradePartner}", session.A.Name, session.B.Name);
            return false;
        }
    }

    private async ValueTask AnswerAsync(ITrader trader, bool accepted)
    {
        await trader.InvokeViewPlugInAsync<IShowTradeRequestAnswerPlugIn>(p => p.ShowTradeRequestAnswerAsync(accepted)).ConfigureAwait(false);
    }
}
