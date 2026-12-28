// <copyright file="DropItemAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Pathfinding;
using static MUnique.OpenMU.GameLogic.PlugIns.IItemDropPlugIn;

/// <summary>
/// Action to drop an item from the inventory to the floor.
/// </summary>
public class DropItemAction
{
    /// <summary>
    /// Drops the item.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="target">The target coordinates.</param>
    public async ValueTask DropItemAsync(Player player, byte slot, Point target)
    {
        var item = player.Inventory?.GetItem(slot);

        if (item is null
            || !(player.CurrentMap?.Terrain.WalkMap[target.X, target.Y] ?? false))
        {
            await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(slot, false)).ConfigureAwait(false);
            return;
        }

        if (player.PlayerState.CurrentState.IsTradeOpened())
        {
            // See PlayerState.IsTradeOpened why the inventory can't change during a trade.
            player.Logger.LogWarning("Player {0} tried to drop {1} during a trade, possible hacker.", player, item);
            await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(slot, false)).ConfigureAwait(false);
            return;
        }

        // A valid time-limited item stays with its owner, so its remaining time can't pass to another player.
        if (item.Definition is { IsDroppable: false } || (item.IsTimeLimited() && !item.IsExpired(DateTime.UtcNow)))
        {
            player.Logger.LogWarning(
                "Player {0} tried to drop {1}, which its item definition doesn't allow. The client item data may differ from the server.",
                player,
                item);
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.ItemCannotBeDropped)).ConfigureAwait(false);
            await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(slot, false)).ConfigureAwait(false);
            return;
        }

        if (player.GameContext.PlugInManager.GetPlugInPoint<IItemDropPlugIn>() is { } plugInPoint)
        {
            if (player.IsTemplatePlayer)
            {
                // Drop plug-ins mutate the inventory themselves, so they bypass the guard of the shared drop operation.
                player.Logger.LogWarning("Can't drop items of a template account.");
                await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(slot, false)).ConfigureAwait(false);
                return;
            }

            var dropArguments = new ItemDropArguments();
            await plugInPoint.HandleItemDropAsync(player, item, target, dropArguments).ConfigureAwait(false);
            if (dropArguments.Cancel)
            {
                // If we're here, that means that a plugin has handled the drop request.
                // Now, we have to decide if we should remove the item from the inventory or not.
                if (dropArguments.Success)
                {
                    await this.RemoveItemFromInventoryAsync(player, item).ConfigureAwait(false);
                    await player.PersistenceContext.DeleteAsync(item).ConfigureAwait(false);
                }
                else
                {
                    await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(slot, false)).ConfigureAwait(false);
                }

                return;
            }
        }

        var result = await player.DropInventoryItemOnGroundAsync(item, target).ConfigureAwait(false);
        if (result == ItemDropResult.Dropped)
        {
            player.Logger.LogInformation("Item dropped: {Player} dropped '{Item}' from slot {Slot}.", player, item, slot);
        }
        else
        {
            await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(slot, false)).ConfigureAwait(false);
        }
    }

    private async ValueTask RemoveItemFromInventoryAsync(Player player, Item item)
    {
        await player.Inventory!.RemoveItemAsync(item).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(item.ItemSlot, true)).ConfigureAwait(false);
    }
}