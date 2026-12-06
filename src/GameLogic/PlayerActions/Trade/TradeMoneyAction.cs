// <copyright file="TradeMoneyAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// Action to set the traded money.
/// </summary>
public class TradeMoneyAction
{
    /// <summary>
    /// Sets the money which should be traded to the other player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="moneyAmount">The money amount.</param>
    public async ValueTask TradeMoneyAsync(Player player, uint moneyAmount)
    {
        // Check if Trade is open
        if (player.PlayerState.CurrentState != PlayerState.TradeOpened)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.UncheckTradeAcceptButtonFirst)).ConfigureAwait(false);
            return;
        }

        // Check if the Player got enough Zen/Money
        if (player.Money < moneyAmount)
        {
            return;
        }

        // Add the Money to the Trade
        if (!player.TryAddMoney(player.TradingMoney))
        {
            // The zen of the trade window doesn't fit back, e.g. because the player gained money in the meantime.
            // Going on would overwrite the amount in the window, and the old amount would be lost.
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TradeZenChangeRefused)).ConfigureAwait(false);
            return;
        }

        player.TryAddMoney((int)(-1 * moneyAmount));
        player.TradingMoney = (int)moneyAmount;
        await player.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IRequestedTradeMoneyHasBeenSetPlugIn>(p => p.RequestedTradeMoneyHasBeenSetAsync()).ConfigureAwait(false);

        await player.InvokeViewPlugInAsync<IChangeTradeButtonStatePlugIn>(p => p.ChangeTradeButtonStateAsync(TradeButtonState.Red)).ConfigureAwait(false);
        if (player.TradeSession?.GetPartner(player) is { } tradingPartner)
        {
            // Send the Money Packet to the Trading Partner
            await tradingPartner.InvokeViewPlugInAsync<ISetTradeMoneyPlugIn>(p => p.SetTradeMoneyAsync(moneyAmount)).ConfigureAwait(false);
            await tradingPartner.PlayerState.TryAdvanceToAsync(PlayerState.TradeOpened).ConfigureAwait(false);
            await tradingPartner.InvokeViewPlugInAsync<IChangeTradeButtonStatePlugIn>(p => p.ChangeTradeButtonStateAsync(TradeButtonState.Red)).ConfigureAwait(false);
        }
    }
}