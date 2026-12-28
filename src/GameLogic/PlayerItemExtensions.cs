// <copyright file="PlayerItemExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence;

/// <summary>
/// The result of dropping an item on the ground.
/// </summary>
public enum ItemDropResult
{
    /// <summary>
    /// The drop was cancelled, for example because the player is a template account or is not on a map.
    /// </summary>
    Cancelled,

    /// <summary>
    /// The item could not be saved before dropping, so it was restored to the inventory.
    /// </summary>
    Failed,

    /// <summary>
    /// The item was dropped on the ground.
    /// </summary>
    Dropped,
}

/// <summary>
/// Extensions for the items of a <see cref="Player"/>.
/// </summary>
public static class PlayerItemExtensions
{
    /// <summary>
    /// Determines whether the player complies with the requirements of the specified item.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item.</param>
    /// <returns><c>True</c>, if the player complies with the requirements of the specified item; Otherwise, <c>false</c>.</returns>
    public static bool CompliesRequirements(this Player player, Item item)
    {
        item.ThrowNotInitializedProperty(item.Definition is null, nameof(item.Definition));

        foreach (var requirement in item.GetRequirements(player.GameContext.Configuration))
        {
            if (player.Attributes![requirement.Attr] < requirement.Value)
            {
                return false;
            }
        }

        return item.Definition.QualifiedCharacters.Contains(player.SelectedCharacter!.CharacterClass!);
    }

    /// <summary>
    /// Destroys an item of the <see cref="Player.Inventory"/>.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item.</param>
    public static async ValueTask DestroyInventoryItemAsync(this Player player, Item item)
    {
        await player.Inventory!.RemoveItemAsync(item).ConfigureAwait(false);
        await player.PersistenceContext.DeleteAsync(item).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemRemovedPlugIn>(p => p.RemoveItemAsync(item.ItemSlot)).ConfigureAwait(false);
        player.GameContext.PlugInManager.GetPlugInPoint<IItemDestroyedPlugIn>()?.ItemDestroyed(item);
    }

    /// <summary>
    /// Releases an item, which is not in a storage of the player anymore, from the persistence context of the
    /// player, so that it can be dropped on the ground.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item, which must have been removed from the storages of the player before.</param>
    /// <returns>The item which should be dropped, and if it exists on the database.</returns>
    /// <remarks>
    /// The player who picks the item up tracks it in its own context. If the context of the dropping player still
    /// tracked it, too, one of them would update or delete a row which the other one changed or deleted, and every
    /// later save of it fails. An item which was never saved is dropped as a copy, a <see cref="TemporaryItem"/>,
    /// which the context of the player who picks it up inserts. Otherwise, that context would update a row which
    /// doesn't exist.
    /// </remarks>
    public static (Item Item, bool WasPersisted) ReleaseItemForDrop(this Player player, Item item)
    {
        if (player.PersistenceContext.Detach(item))
        {
            return (item, true);
        }

        var temporaryItem = new TemporaryItem();
        temporaryItem.AssignValues(item);
        return (temporaryItem, false);
    }

    /// <summary>
    /// Removes an item from the inventory of the player and drops it on the ground.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item of the inventory.</param>
    /// <param name="target">The target position.</param>
    /// <param name="targetMap">The map on which the item is dropped. If <c>null</c>, the current map of the player is used.</param>
    /// <returns>The result of the drop operation.</returns>
    /// <remarks>
    /// The whole operation runs while holding the persistence lock of the player, so that the inventory mutation,
    /// the save and the ground item creation don't race with other persistence operations of the player.
    /// </remarks>
    public static ValueTask<ItemDropResult> DropInventoryItemOnGroundAsync(this Player player, Item item, Point target, GameMap? targetMap = null)
    {
        return player.RunPersistenceExclusiveAsync(async () =>
        {
            if (player.IsTemplatePlayer)
            {
                player.Logger.LogWarning("Can't drop items of a template account.");
                return ItemDropResult.Cancelled;
            }

            if (player.Inventory is not { } inventory)
            {
                return ItemDropResult.Cancelled;
            }

            var map = targetMap ?? player.CurrentMap;
            if (map is null)
            {
                return ItemDropResult.Cancelled;
            }

            var owners = item.Definition!.IsBoundToCharacter
                ? player.GetAsEnumerable()
                : player.Party?.PartyList.AsEnumerable() ?? player.GetAsEnumerable();

            var originalSlot = item.ItemSlot;
            await inventory.RemoveItemAsync(item).ConfigureAwait(false);
            await player.InvokeViewPlugInAsync<IItemDropResultPlugIn>(p => p.ItemDropResultAsync(originalSlot, true)).ConfigureAwait(false);

            try
            {
                // The item must be saved without a storage before it lies on the ground.
                await player.SaveProgressAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                player.Logger.LogError(ex, "Couldn't save before dropping {Item} of {Player}; the drop is cancelled.", item, player);
                if (!await inventory.AddItemAsync(originalSlot, item).ConfigureAwait(false))
                {
                    await inventory.AddItemAsync(item).ConfigureAwait(false);
                }

                await player.InvokeViewPlugInAsync<IUpdateInventoryListPlugIn>(p => p.UpdateInventoryListAsync()).ConfigureAwait(false);
                return ItemDropResult.Failed;
            }

            var (itemToDrop, wasItemPersisted) = player.ReleaseItemForDrop(item);
            var droppedItem = new DroppedItem(itemToDrop, target, map, player, owners, wasItemPersisted);
            await map.AddAsync(droppedItem).ConfigureAwait(false);
            return ItemDropResult.Dropped;
        });
    }

    /// <summary>
    /// Logs the items of the vault of the account which have no item definition.
    /// </summary>
    /// <param name="player">The player.</param>
    internal static void LogInvalidVaultItems(this Player player)
    {
        var invalidItems = player.Account?.Vault?.Items.Where(i => i.Definition is null);
        if (invalidItems is null)
        {
            return;
        }

        foreach (var item in invalidItems)
        {
            player.Logger.LogWarning("Account {name} has item without definition in vault, Slot: {slot}, ID: {id}", player.Account?.LoginName, item.ItemSlot, item.GetId());
        }
    }

    /// <summary>
    /// Logs the items of the inventory of the selected character which have no item definition.
    /// </summary>
    /// <param name="player">The player.</param>
    internal static void LogInvalidInventoryItems(this Player player)
    {
        var invalidItems = player.SelectedCharacter?.Inventory?.Items.Where(i => i.Definition is null);
        if (invalidItems is null)
        {
            return;
        }

        foreach (var item in invalidItems)
        {
            player.Logger.LogWarning("Character {name} has item without definition in inventory, Slot: {slot}, ID: {id}", player.SelectedCharacter?.Name, item.ItemSlot, item.GetId());
        }
    }
}
