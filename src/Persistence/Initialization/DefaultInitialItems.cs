// <copyright file="DefaultInitialItems.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization;

using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Items;

/// <summary>
/// The items which newly created characters get by default, as configuration of the <see cref="InitialItemsPlugIn"/>.
/// </summary>
internal static class DefaultInitialItems
{
    private const byte LeftHandSlot = 0;
    private const byte RightHandSlot = 1;

    /// <summary>
    /// The default items, each with the type id of the removed plug-in which added it before
    /// the items were configurable. The type ids are only needed to update existing databases.
    /// </summary>
    private static readonly Entry[] Entries =
    [
        new(new("2377C222-4418-4F17-8388-1F8825E6243C"), CharacterClassNumber.DarkKnight, ItemGroups.Axes, 0, LeftHandSlot), // Small Axe
        new(new("71B6EB8D-E676-4B22-9E7E-15C7C3969852"), CharacterClassNumber.FairyElf, ItemGroups.Bows, 15, LeftHandSlot, Durability: 255), // Arrows
        new(new("9EF17296-0436-4059-BC4E-0A71967F36EC"), CharacterClassNumber.FairyElf, ItemGroups.Bows, 0, RightHandSlot), // Short Bow
        new(new("3D2790E3-B757-46FD-8618-2441B7E9E2B3"), CharacterClassNumber.MagicGladiator, ItemGroups.Swords, 1, LeftHandSlot), // Short Sword
        new(new("74FC7D85-7AA0-4437-88BA-CE008FD31745"), CharacterClassNumber.MagicGladiator, ItemGroups.Shields, 0, RightHandSlot), // Small Shield
        new(new("BAC120D0-D981-4EBB-8F5A-0EC19434AF16"), CharacterClassNumber.DarkLord, ItemGroups.Swords, 1, LeftHandSlot), // Short Sword
        new(new("CD60BD4A-2BD5-4E36-95D0-EDB6B94CDDD8"), CharacterClassNumber.DarkLord, ItemGroups.Shields, 0, RightHandSlot), // Small Shield

        // The Rings of Warrior are levels of the Wizard's Ring, which can be dropped at the character levels 40 and 80.
        new(new("19B0BB9D-32C9-4DBC-BD95-41801D078962"), null, ItemGroups.Misc1, 20, (byte)(InventoryConstants.LastEquippableItemSlotIndex + 1), Level: 1),
        new(new("BF9A7B67-9404-4E86-B1A4-77B96C19F55C"), null, ItemGroups.Misc1, 20, (byte)(InventoryConstants.LastEquippableItemSlotIndex + 2), Level: 2),
    ];

    /// <summary>
    /// Gets the type ids of the removed plug-ins which added the default items before.
    /// </summary>
    public static IEnumerable<Guid> RemovedPlugIns => Entries.Select(entry => entry.RemovedPlugIn);

    /// <summary>
    /// Creates the configuration with the default items.
    /// Items and character classes which don't exist in the game version are left out.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="isIncluded">Determines by the type id of the removed plug-in, if its item is included. By default, all are.</param>
    /// <returns>The configuration.</returns>
    public static InitialItemsConfiguration Create(GameConfiguration gameConfiguration, Func<Guid, bool>? isIncluded = null)
    {
        var configuration = new InitialItemsConfiguration();
        foreach (var entry in Entries.Where(entry => isIncluded?.Invoke(entry.RemovedPlugIn) ?? true))
        {
            var characterClass = gameConfiguration.CharacterClasses.FirstOrDefault(c => c.Number == (byte?)entry.CharacterClass);
            var item = gameConfiguration.Items.FirstOrDefault(i => i.Group == (byte)entry.Group && i.Number == entry.Number);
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

    private sealed record Entry(Guid RemovedPlugIn, CharacterClassNumber? CharacterClass, ItemGroups Group, short Number, byte Slot, byte Level = 0, byte Durability = 0);
}
