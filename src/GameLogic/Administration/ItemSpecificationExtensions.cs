// <copyright file="ItemSpecificationExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Administration;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Interfaces;

/// <summary>Converts between existing items and structured item requests.</summary>
public static class ItemSpecificationExtensions
{
    private static readonly ItemOptionType[] CoveredOptionTypes =
    [
        ItemOptionTypes.Luck,
        ItemOptionTypes.Option,
        ItemOptionTypes.Excellent,
        ItemOptionTypes.AncientBonus,
        ItemOptionTypes.HarmonyOption,
        ItemOptionTypes.SocketOption,
    ];

    /// <summary>Gets the option links which a specification can't describe, e.g. of wings. They're kept when the item is changed.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The option links which are kept.</returns>
    public static IEnumerable<ItemOptionLink> GetUncoveredOptions(this Item item)
        => item.ItemOptions.Where(link => !CoveredOptionTypes.Contains(link.ItemOption?.OptionType) || IsExcellentOptionWithoutBit(link));

    /// <summary>Describes an existing item.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The specification of the item, without the options which it can't describe.</returns>
    public static ItemSpecification ToSpecification(this Item item)
    {
        var definition = item.Definition ?? throw Error.NotInitializedProperty(item, nameof(item.Definition));
        var set = item.ItemSetGroups.FirstOrDefault(s => s.AncientSetDiscriminator != 0);
        var harmony = GetLinks(item, ItemOptionTypes.HarmonyOption).FirstOrDefault();
        var normal = GetLinks(item, ItemOptionTypes.Option).ToList();
        var normalLevel = normal.Any(l => l.ItemOption!.IsFixedOption())
            ? normal.Aggregate(0, (mask, l) => mask | l.ItemOption!.Number)
            : normal.Select(GetEffectiveLevel).FirstOrDefault();
        return new ItemSpecification(
            definition.Group,
            definition.Number,
            item.Level,
            item.HasSkill,
            GetLinks(item, ItemOptionTypes.Luck).Any(),
            (byte)normalLevel,
            (byte)GetLinks(item, ItemOptionTypes.Excellent).Where(link => !IsExcellentOptionWithoutBit(link)).Aggregate(0, (mask, l) => mask | (1 << (l.ItemOption!.Number - 1))),
            (byte)(set?.AncientSetDiscriminator ?? 0),
            (byte)(GetLinks(item, ItemOptionTypes.AncientBonus).FirstOrDefault()?.Level ?? 1),
            (byte?)harmony?.ItemOption!.Number,
            (byte)(harmony?.Level ?? 0),
            Enumerable.Range(0, item.SocketCount).Select(GetSocket).ToList());

        SocketSpecification? GetSocket(int index)
            => GetLinks(item, ItemOptionTypes.SocketOption).FirstOrDefault(l => l.Index == index) is { } link
                ? new SocketSpecification((byte)link.ItemOption!.SubOptionType, (byte)link.ItemOption.Number, (byte)link.Level)
                : null;
    }

    /// <summary>Changes an existing item to a valid specification of the same definition. Options which a specification can't describe are kept.</summary>
    /// <param name="item">The item to change.</param>
    /// <param name="specification">The validated specification.</param>
    /// <param name="createLink">Creates an option link in the persistence context of the item.</param>
    /// <param name="deleteLink">Deletes a removed option link.</param>
    public static async ValueTask ApplyAsync(this Item item, ItemSpecification specification, Func<ItemOptionLink> createLink, Func<ItemOptionLink, ValueTask> deleteLink)
    {
        var definition = item.Definition ?? throw Error.NotInitializedProperty(item, nameof(item.Definition));
        var isWearable = item.IsWearable();
        var wasUndamaged = item.Durability >= item.GetMaximumDurabilityOfOnePiece();
        var target = GameMasterItemFactory.CreateItem(definition, specification);

        // A definition can have several normal options, of which an item has one. The specification only has its level.
        var normalOption = GetLinks(item, ItemOptionTypes.Option).FirstOrDefault(l => !l.ItemOption!.IsFixedOption())?.ItemOption;
        if (normalOption is not null && GetLinks(target, ItemOptionTypes.Option).FirstOrDefault() is { } targetOption)
        {
            targetOption.ItemOption = normalOption;
        }

        var obsolete = item.ItemOptions.Except(item.GetUncoveredOptions()).ToList();
        var changedSockets = false;
        foreach (var link in target.ItemOptions)
        {
            var existing = obsolete.FirstOrDefault(l => Equals(l.ItemOption, link.ItemOption) && l.Index == link.Index);
            if (existing is null)
            {
                changedSockets |= link.ItemOption?.OptionType == ItemOptionTypes.SocketOption;
                existing = createLink();
                existing.ItemOption = link.ItemOption;
                existing.Index = link.Index;
                item.ItemOptions.Add(existing);
            }

            existing.Level = link.Level;
            obsolete.Remove(existing);
        }

        changedSockets |= obsolete.Any(l => l.ItemOption?.OptionType == ItemOptionTypes.SocketOption);
        await RemoveAsync(obsolete).ConfigureAwait(false);
        if (changedSockets)
        {
            // The bonus depends on the elements in the first sockets.
            var possibleBonus = item.GetPossibleSocketBonusOption();
            await RemoveAsync(GetLinks(item, ItemOptionTypes.SocketBonusOption).Where(link => !Equals(link.ItemOption, possibleBonus)).ToList()).ConfigureAwait(false);
        }

        foreach (var set in item.ItemSetGroups.Where(s => s.AncientSetDiscriminator != 0).Except(target.ItemSetGroups).ToList())
        {
            item.ItemSetGroups.Remove(set);
        }

        foreach (var set in target.ItemSetGroups.Except(item.ItemSetGroups).ToList())
        {
            item.ItemSetGroups.Add(set);
        }

        item.Level = target.Level;
        item.HasSkill = target.HasSkill;
        item.SocketCount = target.SocketCount;
        if (isWearable)
        {
            var maximum = item.GetMaximumDurabilityOfOnePiece();
            item.Durability = wasUndamaged ? maximum : Math.Min(item.Durability, maximum);
        }

        async ValueTask RemoveAsync(IReadOnlyCollection<ItemOptionLink> links)
        {
            foreach (var link in links)
            {
                item.ItemOptions.Remove(link);
                await deleteLink(link).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Gets the level of an option link. A link of the level 0 has no effect, unless its option doesn't depend on the level.</summary>
    /// <param name="link">The option link.</param>
    /// <returns>The effective level.</returns>
    private static int GetEffectiveLevel(ItemOptionLink link)
        => link.ItemOption!.LevelDependentOptions.Any() ? link.Level : Math.Max(link.Level, 1);

    /// <summary>Determines whether the link is an excellent option which has no bit in the specification, e.g. of a custom item.</summary>
    /// <param name="link">The option link.</param>
    /// <returns><c>true</c>, if the specification can't describe the option.</returns>
    private static bool IsExcellentOptionWithoutBit(ItemOptionLink link)
        => link.ItemOption is { Number: < 1 or > 8 } option && option.OptionType == ItemOptionTypes.Excellent;

    private static IEnumerable<ItemOptionLink> GetLinks(Item item, ItemOptionType type)
        => item.ItemOptions.Where(link => link.ItemOption?.OptionType == type);
}
