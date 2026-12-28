// <copyright file="DeathDropItemSelector.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// Selects the item which a player drops when it dies.
/// </summary>
internal static class DeathDropItemSelector
{
    /// <summary>
    /// Selects one eligible item of the player's inventory.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="state">The hero state of the player.</param>
    /// <param name="configuration">The configuration of the drop.</param>
    /// <returns>The selected item, or <c>null</c> if no item is eligible.</returns>
    internal static Item? SelectItem(Player player, HeroState state, PlayerDropsItemAfterDeathPlugInConfiguration configuration)
    {
        if (player.Inventory is not { } inventory)
        {
            return null;
        }

        bool IsEligible(Item item) => IsEligibleForDrop(item, configuration);

        // A player in a player killer state, including the warning stage, loses a piece of equipment first, if it has one.
        if (state > HeroState.Normal && TryPick(inventory.EquippedItems.Where(IsEligible), out var equipped))
        {
            return equipped;
        }

        return TryPick(inventory.Items.Where(IsInBackpack).Where(IsEligible), out var item)
            ? item
            : null;
    }

    /// <summary>
    /// Determines whether the item is in the backpack or one of its extensions. Equipped items and items
    /// of the personal store, which may be offered for sale at this moment, are not part of it.
    /// </summary>
    private static bool IsInBackpack(Item item)
    {
        return item.ItemSlot > InventoryConstants.LastEquippableItemSlotIndex
            && item.ItemSlot < InventoryConstants.FirstStoreItemSlotIndex;
    }

    private static bool IsEligibleForDrop(Item item, PlayerDropsItemAfterDeathPlugInConfiguration configuration)
    {
        return item.Definition is { IsDroppable: true, IsBoundToCharacter: false } definition
            && !configuration.ExcludedItems.Contains(definition)
            && (configuration.AllowTimeLimitedItems || !item.IsTimeLimited())
            && (configuration.AllowHarmonyOptionItems || !item.ItemOptions.Any(option => option.ItemOption?.OptionType == ItemOptionTypes.HarmonyOption))
            && item.Level <= configuration.MaximumItemLevel
            && (configuration.AllowExcellentItems || !item.IsExcellent())
            && (configuration.AllowAncientItems || !item.IsAncient())
            && !configuration.ExcludedItemGroups.Contains((ItemGroups)definition.Group);
    }

    private static bool TryPick(IEnumerable<Item> items, out Item? picked)
    {
        var eligible = items.ToList();
        picked = eligible.Count == 0 ? null : eligible[Rand.NextInt(0, eligible.Count)];
        return picked is not null;
    }
}
