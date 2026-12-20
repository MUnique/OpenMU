// <copyright file="InitialItemsPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.InitialItems;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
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
public class InitialItemsPlugIn : ICharacterCreatedPlugIn, ISupportCustomConfiguration<InitialItemsConfiguration>, ISupportDefaultCustomConfiguration, IPlugInConfigurationDefaultsProvider
{
    private const byte SwordsGroup = 0;
    private const byte AxesGroup = 1;
    private const byte BowsGroup = 4;
    private const byte ShieldsGroup = 6;
    private const byte MiscGroup = 13;
    private const byte DarkKnightClass = 4;
    private const byte FairyElfClass = 8;
    private const byte MagicGladiatorClass = 12;
    private const byte DarkLordClass = 16;

    /// <summary>
    /// The default items, each with the type id of the removed plug-in which added it before
    /// the items were configurable. The type ids are only needed to update existing databases.
    /// </summary>
    private static readonly Entry[] Entries =
    [
        new(new("2377C222-4418-4F17-8388-1F8825E6243C"), DarkKnightClass, AxesGroup, 0, LeftHandSlot), // Small Axe
        new(new("71B6EB8D-E676-4B22-9E7E-15C7C3969852"), FairyElfClass, BowsGroup, 15, LeftHandSlot, Durability: 255), // Arrows
        new(new("9EF17296-0436-4059-BC4E-0A71967F36EC"), FairyElfClass, BowsGroup, 0, RightHandSlot), // Short Bow
        new(new("3D2790E3-B757-46FD-8618-2441B7E9E2B3"), MagicGladiatorClass, SwordsGroup, 1, LeftHandSlot), // Short Sword
        new(new("74FC7D85-7AA0-4437-88BA-CE008FD31745"), MagicGladiatorClass, ShieldsGroup, 0, RightHandSlot), // Small Shield
        new(new("BAC120D0-D981-4EBB-8F5A-0EC19434AF16"), DarkLordClass, SwordsGroup, 1, LeftHandSlot), // Short Sword
        new(new("CD60BD4A-2BD5-4E36-95D0-EDB6B94CDDD8"), DarkLordClass, ShieldsGroup, 0, RightHandSlot), // Small Shield

        // The Rings of Warrior are levels of the Wizard's Ring, which can be dropped at the character levels 40 and 80.
        new(new("19B0BB9D-32C9-4DBC-BD95-41801D078962"), null, MiscGroup, 20, (byte)(InventoryConstants.LastEquippableItemSlotIndex + 1), Level: 1),
        new(new("BF9A7B67-9404-4E86-B1A4-77B96C19F55C"), null, MiscGroup, 20, (byte)(InventoryConstants.LastEquippableItemSlotIndex + 2), Level: 2),
    ];

    private const byte LeftHandSlot = 0;
    private const byte RightHandSlot = 1;

    /// <summary>
    /// Gets the type ids of the removed plug-ins which added the default items before.
    /// </summary>
    public static IEnumerable<Guid> RemovedPlugIns => Entries.Select(entry => entry.RemovedPlugIn);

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

    /// <summary>
    /// Creates the configuration with the default items.
    /// Items and character classes which don't exist in the game version are left out.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="isIncluded">Determines by the type id of the removed plug-in, if its item is included. By default, all are.</param>
    /// <returns>The configuration.</returns>
    public static InitialItemsConfiguration CreateDefaultItemsConfiguration(GameConfiguration gameConfiguration, Func<Guid, bool>? isIncluded = null)
    {
        var configuration = new InitialItemsConfiguration();
        foreach (var entry in Entries.Where(entry => isIncluded?.Invoke(entry.RemovedPlugIn) ?? true))
        {
            var characterClass = entry.CharacterClass is { } classNumber
                ? gameConfiguration.CharacterClasses.FirstOrDefault(c => c.Number == classNumber)
                : null;
            var item = gameConfiguration.Items.FirstOrDefault(i => i.Group == entry.Group && i.Number == entry.Number);
            if (item is null || (entry.CharacterClass is not null && characterClass is null))
            {
                continue;
            }

            configuration.Items.Add(new InitialItem
            {
                CharacterClass = characterClass,
                Item = item,
                ItemSlot = entry.Slot,
                Level = entry.Level,
                Durability = entry.Durability,
            });
        }

        return configuration;
    }

    /// <inheritdoc />
    object? IPlugInConfigurationDefaultsProvider.CreateDefaultConfiguration(GameConfiguration configuration)
        => CreateDefaultItemsConfiguration(configuration);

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

    private sealed record Entry(Guid RemovedPlugIn, byte? CharacterClass, byte Group, short Number, byte Slot, byte Level = 0, byte Durability = 0);
}
