// <copyright file="TradeRequestAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// Action to request a trade with another player.
/// </summary>
public class TradeRequestAction
{
    /// <summary>
    /// Requests the trade from the other player.
    /// </summary>
    /// <param name="player">The player who requests the trade.</param>
    /// <param name="partner">The partner which will be requested.</param>
    /// <returns>The success of sending the request to the <paramref name="partner"/>.</returns>
    public async ValueTask<bool> RequestTradeAsync(ITrader player, ITrader partner)
    {
        if (ReferenceEquals(player, partner))
        {
            player.Logger.LogWarning("The player tried to trade with itself.");
            return false;
        }

        if ((player is Player { IsInteractionBlocked: true })
            || (partner is Player { IsInteractionBlocked: true }))
        {
            return false;
        }

        if (player.TradeSession is not null || partner.TradeSession is not null)
        {
            player.Logger.LogWarning("The player or the requested player is already in a trade.");
            return false;
        }

        if (player.IsTemplatePlayer || partner.IsTemplatePlayer)
        {
            player.Logger.LogWarning("This or the requested player is template player, cannot trade.");
            return false;
        }

        if (player.HasOpenStore() || partner.HasOpenStore())
        {
            player.Logger.LogWarning("{0} or the requested player {1} has an open store, cannot trade.", player.Name, partner.Name);
            return false;
        }

        if (player is Player requester && partner is Player requested
            && requester.GameContext.PlugInManager.GetPlugInPoint<ITradeRequestedPlugIn>() is { } plugInPoint)
        {
            await plugInPoint.TradeRequestedAsync(requester, requested).ConfigureAwait(false);
        }

        if (player.ViewPlugIns.GetPlugIn<IShowTradeRequestPlugIn>() is null || partner.ViewPlugIns.GetPlugIn<IShowTradeRequestAnswerPlugIn>() is null)
        {
            return false;
        }

        if (!await partner.PlayerState.TryAdvanceToAsync(PlayerState.TradeRequested).ConfigureAwait(false))
        {
            return false;
        }

        if (!await player.PlayerState.TryAdvanceToAsync(PlayerState.TradeRequested).ConfigureAwait(false))
        {
            await RevertRequestAsync(partner).ConfigureAwait(false);
            return false;
        }

        if (TradeSession.Create(player, partner) is null)
        {
            // Another request took one of them in the meantime.
            await RevertRequestAsync(player).ConfigureAwait(false);
            await RevertRequestAsync(partner).ConfigureAwait(false);
            return false;
        }

        await partner.InvokeViewPlugInAsync<IShowTradeRequestPlugIn>(p => p.ShowTradeRequestAsync(player)).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Takes a participant back out of the requested state, unless it belongs to a session which was opened
    /// in the meantime.
    /// </summary>
    /// <param name="trader">The participant whose request failed.</param>
    private static async ValueTask RevertRequestAsync(ITrader trader)
    {
        if (trader.TradeSession is null)
        {
            await trader.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        }
    }
}