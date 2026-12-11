// <copyright file="MoveItemAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using System.ComponentModel;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.Trade;
using static MUnique.OpenMU.DataModel.InventoryConstants;

/// <summary>
/// Action to move an item between <see cref="Storages"/> or the same storage.
/// </summary>
public class MoveItemAction
{
    private readonly ItemCraftAction _craftAction = new();

    private enum Movement
    {
        None,

        Normal,

        PartiallyStack,

        CompleteStack,
    }

    /// <summary>
    /// Moves the item.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="fromSlot">From slot.</param>
    /// <param name="fromStorage">From storage.</param>
    /// <param name="toSlot">To slot.</param>
    /// <param name="toStorage">To storage.</param>
    public async ValueTask MoveItemAsync(Player player, byte fromSlot, Storages fromStorage, byte toSlot, Storages toStorage)
    {
        if (!this.IsMoveAllowed(player, fromStorage, toStorage))
        {
            await player.InvokeViewPlugInAsync<IItemMoveFailedPlugIn>(p => p.ItemMoveFailedAsync(null)).ConfigureAwait(false);
            return;
        }

        var fromStorageInfo = this.GetStorageInfo(player, fromStorage);
        var fromItemStorage = fromStorageInfo?.Storage;
        var item = fromItemStorage?.GetItem(fromSlot);

        if (item is null)
        {
            // Item not found
            await player.InvokeViewPlugInAsync<IItemMoveFailedPlugIn>(p => p.ItemMoveFailedAsync(null)).ConfigureAwait(false);
            return;
        }

        if (fromStorage != toStorage && GetRuleBlockingMove(item, toStorage) is { } blockedMessage)
        {
            player.Logger.LogWarning(
                "Player {0} tried to move {1} into the {2}, which its item definition doesn't allow. The client item data may differ from the server.",
                player,
                item,
                toStorage);
            await player.ShowLocalizedBlueMessageAsync(blockedMessage).ConfigureAwait(false);
            await player.InvokeViewPlugInAsync<IItemMoveFailedPlugIn>(p => p.ItemMoveFailedAsync(item)).ConfigureAwait(false);
            return;
        }

        var toStorageInfo = this.GetStorageInfo(player, toStorage);
        var toItemStorage = toStorageInfo?.Storage;

        var movement = await this.CanMoveAsync(player, item, toSlot, fromSlot, toStorageInfo, fromStorageInfo).ConfigureAwait(false);
        if (movement != Movement.None)
        {
            var cancelEventArgs = new CancelEventArgs();
            player.GameContext.PlugInManager.GetPlugInPoint<IItemMovingPlugIn>()?.ItemMoving(player, item, toStorage, toSlot, cancelEventArgs);
            if (cancelEventArgs.Cancel)
            {
                movement = Movement.None;
            }
        }

        switch (movement)
        {
            case Movement.Normal:
                if (!await this.MoveNormalAsync(player, fromStorage, fromSlot, toStorage, toSlot, fromItemStorage!, item, toItemStorage!).ConfigureAwait(false))
                {
                    // The move was rolled back, so nothing changed.
                    movement = Movement.None;
                }

                break;
            case Movement.PartiallyStack when toItemStorage?.GetItem(toSlot) is { } targetItem:
                await this.PartiallyStackAsync(player, item, targetItem).ConfigureAwait(false);
                break;
            case Movement.CompleteStack when toItemStorage?.GetItem(toSlot) is { } targetItem:
                await this.FullStackAsync(player, fromItemStorage!, item, targetItem).ConfigureAwait(false);
                break;
            default:
                await player.InvokeViewPlugInAsync<IItemMoveFailedPlugIn>(p => p.ItemMoveFailedAsync(item)).ConfigureAwait(false);
                break;
        }

        if (movement is not Movement.None
            && player.PlayerState.CurrentState == PlayerState.NpcDialogOpened
            && player.TemporaryStorage is { } craftingStorage
            && (fromItemStorage == craftingStorage || toItemStorage == craftingStorage))
        {
            await this._craftAction.ShowCraftingPreviewAsync(player).ConfigureAwait(false);
        }

        if (movement is not Movement.None
            && player.GameContext.PlugInManager.GetPlugInPoint<PlugIns.IItemMovedPlugIn>() is { } itemMovedPlugIn)
        {
            await itemMovedPlugIn.ItemMovedAsync(player, item).ConfigureAwait(false);
        }

        if (movement is not (Movement.None or Movement.Normal)
            && toItemStorage?.GetItem(toSlot) is { } target
            && player.GameContext.PlugInManager.GetPlugInPoint<PlugIns.IItemStackedPlugIn>() is { } itemStackedPlugIn)
        {
            await itemStackedPlugIn.ItemStackedAsync(player, item, target).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gets the message to show when the item rules of the item definition don't allow
    /// moving it into the target storage, or <c>null</c> when they do.
    /// </summary>
    /// <remarks>
    /// A time-limited item, valid or expired, stays in the inventory of its owner: its remaining time must not
    /// pass to another player, and it's no crafting ingredient (some crafting rates depend on the item price).
    /// </remarks>
    private static string? GetRuleBlockingMove(Item item, Storages toStorage)
    {
        var definition = item.Definition;
        if (definition is null)
        {
            return null;
        }

        if (item.IsTimeLimited() && toStorage != Storages.Inventory)
        {
            return toStorage switch
            {
                Storages.Trade => nameof(PlayerMessage.ItemCannotBeTraded),
                Storages.Vault => nameof(PlayerMessage.ItemCannotBeStored),
                Storages.PersonalStore => nameof(PlayerMessage.ItemCannotBeSoldInPersonalStore),
                _ => nameof(PlayerMessage.TimeLimitedItemCannotBeMixed),
            };
        }

        return toStorage switch
        {
            Storages.Trade when !definition.IsTradable => nameof(PlayerMessage.ItemCannotBeTraded),
            Storages.Vault when !definition.IsStorable => nameof(PlayerMessage.ItemCannotBeStored),
            Storages.PersonalStore when !definition.IsPersonalStoreSellable => nameof(PlayerMessage.ItemCannotBeSoldInPersonalStore),
            _ => null,
        };
    }

    private async ValueTask FullStackAsync(Player player, IStorage sourceStorage, Item sourceItem, Item targetItem)
    {
        targetItem.Durability += sourceItem.Durability;
        await sourceStorage.RemoveItemAsync(sourceItem).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemMoveFailedPlugIn>(p => p.ItemMoveFailedAsync(sourceItem)).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<Views.Inventory.IItemRemovedPlugIn>(p => p.RemoveItemAsync(sourceItem.ItemSlot)).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(targetItem, false)).ConfigureAwait(false);
    }

    private async ValueTask PartiallyStackAsync(Player player, Item sourceItem, Item targetItem)
    {
        var partialAmount = (byte)Math.Min(targetItem.Definition!.Durability - targetItem.Durability, sourceItem.Durability);
        targetItem.Durability += partialAmount;
        sourceItem.Durability -= partialAmount;
        await player.InvokeViewPlugInAsync<IItemMoveFailedPlugIn>(p => p.ItemMoveFailedAsync(sourceItem)).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(sourceItem, false)).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(targetItem, false)).ConfigureAwait(false);
    }

    private async ValueTask<bool> MoveNormalAsync(Player player, Storages fromStorage, byte fromSlot, Storages toStorage, byte toSlot, IStorage fromItemStorage, Item item, IStorage toItemStorage)
    {
        var wasEquipped = fromItemStorage == player.Inventory && fromSlot <= LastEquippableItemSlotIndex;

        // An item which is used inside the inventory, like a charm, stays in use while it's moved inside the inventory.
        using var keepInventoryUse = fromItemStorage == player.Inventory && toItemStorage == player.Inventory && toSlot > LastEquippableItemSlotIndex
            ? player.Inventory.AsInventoryStorage?.KeepInventoryUseWhileMoving(item)
            : null;
        await fromItemStorage.RemoveItemAsync(item).ConfigureAwait(false);
        var wasAdded = await toItemStorage.AddItemAsync(toSlot, item).ConfigureAwait(false);
        if (!wasAdded || (wasEquipped && !this.CompliesWithMapRequirements(player)))
        {
            if (wasAdded)
            {
                await toItemStorage.RemoveItemAsync(item).ConfigureAwait(false);
            }

            var restoredToOriginalSlot = await fromItemStorage.AddItemAsync(fromSlot, item).ConfigureAwait(false);
            if (!restoredToOriginalSlot)
            {
                var restoredToAnySlot = await fromItemStorage.AddItemAsync(item).ConfigureAwait(false);
                player.Logger.LogCritical(
                    "Inconsistent inventory state after failed item move rollback. Player: {player}, fromStorage: {fromStorage}, fromSlot: {fromSlot}, toStorage: {toStorage}, toSlot: {toSlot}, item: {item}, restoredToAnySlot: {restoredToAnySlot}",
                    player,
                    fromStorage,
                    fromSlot,
                    toStorage,
                    toSlot,
                    item,
                    restoredToAnySlot);
                await player.InvokeViewPlugInAsync<IUpdateInventoryListPlugIn>(p => p.UpdateInventoryListAsync()).ConfigureAwait(false);
            }

            if (wasEquipped && player.CurrentMap is { } currentMap && currentMap.Definition.TryGetRequirementError(player, out var errorMessage))
            {
                await player.ShowBlueMessageAsync(errorMessage).ConfigureAwait(false);
            }

            await player.InvokeViewPlugInAsync<IItemMoveFailedPlugIn>(p => p.ItemMoveFailedAsync(item)).ConfigureAwait(false);
            return false;
        }

        await player.InvokeViewPlugInAsync<Views.Inventory.IItemMovedPlugIn>(p => p.ItemMovedAsync(item, toSlot, toStorage)).ConfigureAwait(false);
        var isTradeOngoing = player.PlayerState.CurrentState == PlayerState.TradeOpened
                             || player.PlayerState.CurrentState == PlayerState.TradeButtonPressed;
        var isItemMovedToOrFromTrade = toItemStorage == player.TemporaryStorage || fromItemStorage == player.TemporaryStorage;
        if (isTradeOngoing
            && isItemMovedToOrFromTrade
            && player.TradeSession is { HasEnded: false } session
            && session.GetPartner(player) is Player tradingPartner)
        {
            // When Trading, send update to Trading-Partner
            if (fromItemStorage == player.TemporaryStorage)
            {
                await tradingPartner.InvokeViewPlugInAsync<ITradeItemDisappearPlugIn>(p => p.TradeItemDisappearAsync(fromSlot, item)).ConfigureAwait(false);
            }

            if (toItemStorage == player.TemporaryStorage)
            {
                await tradingPartner.InvokeViewPlugInAsync<ITradeItemAppearPlugIn>(p => p.TradeItemAppearAsync(toSlot, item)).ConfigureAwait(false);
            }

            // A changed offer takes both confirmations back, as a changed amount of money does (TradeMoneyAction).
            // Otherwise a trader could take an item out after the partner confirmed, confirm, and get the
            // partner's items for less than they agreed to.
            await player.PlayerState.TryAdvanceToAsync(PlayerState.TradeOpened).ConfigureAwait(false);
            await player.InvokeViewPlugInAsync<IChangeTradeButtonStatePlugIn>(p => p.ChangeTradeButtonStateAsync(TradeButtonState.Red)).ConfigureAwait(false);
            await tradingPartner.PlayerState.TryAdvanceToAsync(PlayerState.TradeOpened).ConfigureAwait(false);
            await tradingPartner.InvokeViewPlugInAsync<IChangeTradeButtonStatePlugIn>(p => p.ChangeTradeButtonStateAsync(TradeButtonState.Red)).ConfigureAwait(false);
        }

        return true;
    }

    private bool CompliesWithMapRequirements(Player player)
    {
        return player.CurrentMap is not { } currentMap
               || !currentMap.Definition.TryGetRequirementError(player, out _);
    }

    /// <summary>
    /// Gets the storage information.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="storageType">Type of the storage.</param>
    /// <returns>The information about the requested storage for the specified player.</returns>
    /// <remarks>
    /// For extended inventories and vaults, this is simplified!
    /// The client would prevent storing an item across boundaries, the
    /// server wouldn't.
    /// </remarks>
    private StorageInfo? GetStorageInfo(Player player, Storages storageType)
    {
        StorageInfo? result;
        switch (storageType)
        {
            case Storages.Inventory when player.Inventory is not null:
                result = new StorageInfo(
                    player.Inventory,
                    (byte)(InventoryRows + (player.SelectedCharacter!.InventoryExtensions * RowsOfOneExtension)),
                    EquippableSlotsCount,
                    (byte)(EquippableSlotsCount + player.InventorySize));
                break;
            case Storages.PersonalStore when player.ShopStorage is not null:
                result = new StorageInfo(
                    player.ShopStorage,
                    StoreRows,
                    FirstStoreItemSlotIndex,
                    (byte)(FirstStoreItemSlotIndex + StoreSize));
                break;
            case Storages.Vault when player.Vault is not null:
                var warehouseSize = player.Account!.IsVaultExtended ? WarehouseSize * 2 : WarehouseSize;
                var warehouseRows = (byte)(WarehouseRows * 2);
                result = new StorageInfo(player.Vault, warehouseRows, 0, (byte)warehouseSize);
                break;
            case Storages.Trade:
            case Storages.ChaosMachine:
            case Storages.PetTrainer:
            case Storages.Refinery:
            case Storages.Smelting:
            case Storages.ItemRestore:
            case Storages.ChaosCardMaster:
            case Storages.CherryBlossomSpirit:
            case Storages.SeedCrafting:
            case Storages.SeedSphereCrafting:
            case Storages.SeedMountCrafting:
            case Storages.SeedUnmountCrafting:
            case Storages.LuckyItemTrade:
            case Storages.LuckyItemRefinery:
                if (player.TemporaryStorage is not null)
                {
                    result = new StorageInfo(player.TemporaryStorage, TemporaryStorageRows, 0, TemporaryStorageSize);
                }
                else
                {
                    result = null;
                }

                break;
            default:
                result = null;
                player.Logger.LogError($"Moving to {storageType} is not implemented.");
                break;
        }

        return result;
    }

    private async ValueTask<Movement> CanMoveAsync(Player player, Item item, byte toSlot, byte fromSlot, StorageInfo? toStorage, StorageInfo? fromStorage)
    {
        if (toStorage is null || fromStorage is null)
        {
            return Movement.None;
        }

        if (player.IsVaultLocked && fromStorage.Storage == player.Vault)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TheVaultIsLocked)).ConfigureAwait(false);
            return Movement.None;
        }

        var storage = toStorage.Storage;
        if (toStorage.Storage == player.Inventory && toSlot <= LastEquippableItemSlotIndex)
        {
            var itemDefinition = item.Definition;
            if (storage.GetItem(toSlot) != null || itemDefinition?.ItemSlot is null)
            {
                return Movement.None;
            }

            if (item.IsExpired(DateTime.UtcNow))
            {
                // Like the client, which refuses to equip an expired item.
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.YouCantWearThisItem)).ConfigureAwait(false);
                return Movement.None;
            }

            if (player.CurrentMiniGame is { } miniGame
                && !miniGame.IsItemAllowedToEquip(item))
            {
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.CantEquipItemDuringEvent)).ConfigureAwait(false);
                return Movement.None;
            }

            if (itemDefinition.ItemSlot.ItemSlots.Contains(toSlot) &&
                player.CompliesRequirements(item))
            {
                if (itemDefinition.ConflictsWithEquippedHands(storage, toSlot))
                {
                    // Attempting to equip a two-handed item to the left hand slot when a shield is in the right hand slot,
                    // or trying to equip a one-handed weapon or shield to the right hand slot when a two-handed item is in the left hand slot.
                    return Movement.None;
                }

                return Movement.Normal;
            }

            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.YouCantWearThisItem)).ConfigureAwait(false);
            return Movement.None;
        }

        if (item.Definition!.IsBoundToCharacter && toStorage != fromStorage)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.ItemIsBoundToInventoryOfCharacter)).ConfigureAwait(false);
            return Movement.None;
        }

        return this.ItemFitsAtNewLocation(player, item, toSlot, fromSlot, toStorage, fromStorage);
    }

    private Movement ItemFitsAtNewLocation(Player player, Item item, byte toSlot, byte fromSlot, StorageInfo toStorage, StorageInfo fromStorage)
    {
        var targetItem = toStorage.Storage.GetItem(toSlot);
        if (targetItem != null)
        {
            var insidePlayerInventory = toStorage.Storage == player.Inventory && fromStorage.Storage == player.Inventory;
            if (!insidePlayerInventory)
            {
                return Movement.None;
            }

            if (item.CanCompletelyStackOn(targetItem))
            {
                return Movement.CompleteStack;
            }

            if (item.CanPartiallyStackOn(targetItem))
            {
                return Movement.PartiallyStack;
            }

            return Movement.None;
        }

        // Build an array, and set true, where an item is blocking a place.
        bool sameStorage = toStorage.Storage == fromStorage.Storage;

        bool[,] usedSlots = new bool[toStorage.Rows, RowSize];

        for (var i = toStorage.StartIndex; i < toStorage.EndIndex; i++)
        {
            if (i == fromSlot && sameStorage)
            {
                continue; // to make sure that the same item is not blocking itself
            }

            var blockingItem = toStorage.Storage.GetItem(i);
            if (blockingItem is null)
            {
                continue; // no item is blocking the slot
            }

            this.SetUsedSlots(toStorage, blockingItem, usedSlots);
        }

        return this.IsTargetSlotBlocked(item, toSlot, toStorage, usedSlots) ? Movement.None : Movement.Normal;
    }

    private bool IsTargetSlotBlocked(Item item, byte toSlot, StorageInfo toStorage, bool[,] usedSlots)
    {
        int rowIndex = (toSlot - toStorage.StartIndex) / RowSize;
        int columnIndex = (toSlot - toStorage.StartIndex) % RowSize;

        if (rowIndex + item.Definition!.Height > usedSlots.GetLength(0))
        {
            return true;
        }

        if (columnIndex + item.Definition.Width > usedSlots.GetLength(1))
        {
            return true;
        }

        for (int r = rowIndex; r < rowIndex + item.Definition!.Height; r++)
        {
            for (int c = columnIndex; c < columnIndex + item.Definition.Width; c++)
            {
                if (usedSlots[r, c])
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void SetUsedSlots(StorageInfo toStorage, Item blockingItem, bool[,] usedSlots)
    {
        int columnIndex = (blockingItem.ItemSlot - toStorage.StartIndex) % RowSize;
        int rowIndex = (blockingItem.ItemSlot - toStorage.StartIndex) / RowSize;

        // Set all taken slots of this item to true
        for (int r = rowIndex; r < rowIndex + blockingItem.Definition!.Height; r++)
        {
            for (int c = columnIndex; c < columnIndex + blockingItem.Definition.Width; c++)
            {
                usedSlots[r, c] = true;
            }
        }
    }

    private bool IsMoveAllowed(Player player, Storages fromStorage, Storages toStorage)
    {
        if (player.SelectedCharacter is null)
        {
            return false;
        }

        return this.IsStorageContextAllowed(player, fromStorage)
               && this.IsStorageContextAllowed(player, toStorage);
    }

    private bool IsStorageContextAllowed(Player player, Storages storage)
    {
        var state = player.PlayerState.CurrentState;
        var openedWindow = player.OpenedNpc?.Definition.NpcWindow;

        return storage switch
        {
            Storages.Inventory => state == PlayerState.EnteredWorld
                                  || state == PlayerState.NpcDialogOpened
                                  || state == PlayerState.TradeOpened,
            Storages.PersonalStore => state == PlayerState.EnteredWorld && !(player.ShopStorage?.StoreOpen ?? true),
            Storages.Vault => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.VaultStorage,
            Storages.Trade => state == PlayerState.TradeOpened,
            Storages.ChaosMachine => state == PlayerState.NpcDialogOpened && (openedWindow == NpcWindow.ChaosMachine || openedWindow == NpcWindow.CastleSeniorNPC),
            Storages.PetTrainer => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.PetTrainer,
            Storages.Refinery => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.ElphisRefinery,
            Storages.Smelting => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.RefineStoneMaking,
            Storages.ItemRestore => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.RemoveJohOption,
            Storages.ChaosCardMaster => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.ChaosCardCombination,
            Storages.CherryBlossomSpirit => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.CherryBlossomBranchesAssembly,
            Storages.SeedCrafting => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.SeedMaster,
            Storages.SeedSphereCrafting => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.SeedMaster,
            Storages.SeedMountCrafting => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.SeedResearcher,
            Storages.SeedUnmountCrafting => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.SeedResearcher,

            // These IDs select dialog operations over one temporary grid; crafting requests select recipes.
            Storages.LuckyItemTrade or Storages.LuckyItemRefinery => state == PlayerState.NpcDialogOpened && openedWindow == NpcWindow.CombineLuckyItem,
            _ => false,
        };
    }

    private record StorageInfo(IStorage Storage, byte Rows, byte StartIndex, byte EndIndex);
}
