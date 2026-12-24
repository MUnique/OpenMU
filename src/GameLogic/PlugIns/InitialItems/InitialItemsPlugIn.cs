// <copyright file="InitialItemsPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.InitialItems;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.CashShop;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the configured items to the inventory of a created character.
/// </summary>
/// <remarks>
/// The items are taken from the configuration, so they can be added and removed in the admin panel.
/// The default items are added to it by the data initialization.
/// An item whose options don't fit to its definition, or which finds no free place, is skipped and logged.
/// A duration is only applied to an item which can expire, by the same rule as for the cash shop
/// (see <see cref="CashShopProductExtensions.CanBeTimeLimited"/>); otherwise the item is given without expiration.
/// </remarks>
[Guid("6DCE0740-01D2-45FF-BFFE-BDE8C6EA55BE")]
[PlugIn]
[Display(Name = nameof(PlugInResources.InitialItemsPlugIn_Name), Description = nameof(PlugInResources.InitialItemsPlugIn_Description), ResourceType = typeof(PlugInResources))]
public class InitialItemsPlugIn : ICharacterCreatedPlugIn, ISupportCustomConfiguration<InitialItemsConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public InitialItemsConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public void CharacterCreated(Account account, Character createdCharacter, IContext persistenceContext, GameConfiguration gameConfiguration, ILogger logger)
    {
        if (this.Configuration?.Items is not { Count: > 0 } initialItems
            || createdCharacter.Inventory is not { } inventory)
        {
            return;
        }

        using var logScope = logger.BeginScope(this.GetType());

        // The items with a slot come first, so that the others don't take their place.
        foreach (var initialItem in initialItems.OrderBy(item => item.ItemSlot is null))
        {
            if (initialItem.CharacterClass is { } characterClass && characterClass.Number != createdCharacter.CharacterClass?.Number)
            {
                continue;
            }

            if (initialItem.Item is not { } definition)
            {
                logger.LogWarning("Initial item {InitialItem} has no item definition.", initialItem);
                continue;
            }

            var specification = new ItemSpecification(
                definition.Group,
                definition.Number,
                initialItem.Level,
                initialItem.Skill,
                initialItem.Luck,
                initialItem.OptionLevel,
                initialItem.ExcellentOptions);
            if (!GameMasterItemFactory.IsValid(definition, specification))
            {
                logger.LogWarning("Initial item {InitialItem} has options which don't fit to its definition.", initialItem);
                continue;
            }

            var temporaryItem = GameMasterItemFactory.CreateItem(definition, specification);
            if (initialItem.Durability > 0)
            {
                temporaryItem.Durability = initialItem.Durability;
            }

            if (FindSlot(inventory, initialItem, temporaryItem) is not { } slot)
            {
                logger.LogWarning("Initial item {InitialItem} finds no free place in the inventory of {Character}.", initialItem, createdCharacter.Name);
                continue;
            }

            var item = temporaryItem.MakePersistent(persistenceContext);
            item.ItemSlot = slot;
            if (initialItem.Duration > TimeSpan.Zero)
            {
                if (definition.CanBeTimeLimited())
                {
                    item.ExpiresAt = DateTime.UtcNow + initialItem.Duration;
                }
                else
                {
                    logger.LogWarning("Initial item {InitialItem} has a duration, but its item can't expire, so it's given without expiration.", initialItem);
                }
            }

            inventory.Items.Add(item);
        }
    }

    /// <inheritdoc />
    public object CreateDefaultConfig()
    {
        return new InitialItemsConfiguration();
    }

    private static byte? FindSlot(ItemStorage inventory, InitialItem initialItem, Item item)
    {
        if (initialItem.ItemSlot is { } configuredSlot)
        {
            return inventory.Items.Any(i => i.ItemSlot == configuredSlot) ? null : configuredSlot;
        }

        // A new storage reflects the items which were added before, because it's built from the item storage.
        var storage = new Storage(
            InventoryConstants.GetInventorySize(0),
            InventoryConstants.EquippableSlotsCount,
            0,
            inventory);
        return storage.CheckInvSpace(item);
    }
}
