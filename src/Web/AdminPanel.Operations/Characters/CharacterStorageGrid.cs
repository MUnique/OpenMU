// <copyright file="CharacterStorageGrid.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using System.Text.Json;
using System.Text.Json.Nodes;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Persistence;

/// <summary>Finds free places in the bag of an offline character or the vault of its account.</summary>
internal static class CharacterStorageGrid
{
    /// <summary>Gets the storage to which items are added.</summary>
    /// <param name="edit">The loaded character.</param>
    /// <param name="vault">Whether to use the vault of the account instead of the bag.</param>
    /// <returns>The storage.</returns>
    internal static ItemStorage GetStorage(CharacterEdit edit, bool vault)
        => (vault ? edit.Account.Vault : edit.Character.Inventory)
           ?? throw new AdminOperationException("The character has no inventory or the account has no vault. Open it in game first.");

    /// <summary>Creates a detached grid, whose changes don't touch the storage.</summary>
    /// <param name="storage">The storage.</param>
    /// <param name="vault">Whether the storage is a vault.</param>
    /// <returns>The detached grid.</returns>
    internal static Storage CreateDetached(ItemStorage storage, bool vault)
    {
        // Use detached storage/items for placement checks: Storage repairs malformed layouts in its constructor.
        // An item which finds no place, e.g. because its definition grew, waits for space in the inventory
        // when the storage is loaded in the game, so it takes no place here.
        var detached = new PreviewStorage(storage);
        Func<Item, bool> ignoreItemWithoutPlace = _ => false;
        return vault
            ? new Storage(InventoryConstants.WarehouseSize, 0, 0, detached, ignoreItemWithoutPlace)
            : new Storage(
                InventoryConstants.GetInventorySize(0),
                InventoryConstants.EquippableSlotsCount,
                0,
                new ItemStorageAdapter(detached, 0, InventoryConstants.GetInventorySize(0)),
                ignoreItemWithoutPlace);
    }

    /// <summary>Describes the content of the storage, to notice changes by others.</summary>
    /// <param name="storage">The storage.</param>
    /// <returns>The content.</returns>
    internal static JsonNode? CreateSnapshot(ItemStorage storage)
        => JsonSerializer.SerializeToNode(storage.Items.OrderBy(i => i.ItemSlot).Select(i => new { id = i.GetId(), i.ItemSlot, definitionId = i.Definition?.GetId(), i.Level, i.Durability }));

    private sealed class PreviewStorage : ItemStorage
    {
        internal PreviewStorage(ItemStorage source)
        {
            this.Items = source.Items.Select(i => new Item { Definition = i.Definition, ItemSlot = i.ItemSlot, Level = i.Level }).ToList();
        }
    }
}
