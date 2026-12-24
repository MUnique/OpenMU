// <copyright file="InitialItemOptions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.InitialItems;

using System.Globalization;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.CashShop;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Determines which options an <see cref="InitialItem"/> can have, in the same way as the
/// <see cref="GameMasterItemFactory"/> which creates the item for the <see cref="InitialItemsPlugIn"/>.
/// </summary>
public static class InitialItemOptions
{
    /// <summary>
    /// Gets the excellent options of the item definition which can be selected by the bits of
    /// <see cref="InitialItem.ExcellentOptions"/>, where the option number 1 is the bit 0.
    /// </summary>
    /// <param name="definition">The item definition.</param>
    /// <returns>The excellent options, ordered by their number.</returns>
    public static IReadOnlyList<IncreasableItemOption> GetExcellentOptions(ItemDefinition? definition)
    {
        return GetOptions(definition)
            .Where(o => o.OptionType == ItemOptionTypes.Excellent && o.Number is >= 1 and <= 8)
            .DistinctBy(o => o.Number)
            .OrderBy(o => o.Number)
            .ToList();
    }

    /// <summary>
    /// Gets the fixed options of the item definition, e.g. of the Dinorant.
    /// When an item has them, <see cref="InitialItem.OptionLevel"/> is a combination of their numbers instead of a level.
    /// </summary>
    /// <param name="definition">The item definition.</param>
    /// <returns>The fixed options, ordered by their number.</returns>
    public static IReadOnlyList<IncreasableItemOption> GetFixedOptions(ItemDefinition? definition)
    {
        return GetOptions(definition)
            .Where(o => o.IsFixedOption())
            .DistinctBy(o => o.Number)
            .OrderBy(o => o.Number)
            .ToList();
    }

    /// <summary>
    /// Gets the selectable levels of the normal item option, with a caption of the bonus at each level.
    /// </summary>
    /// <param name="definition">The item definition.</param>
    /// <returns>The levels starting at 1; empty if the item has no normal option.</returns>
    public static IReadOnlyList<(byte Level, string Caption)> GetOptionLevels(ItemDefinition? definition)
    {
        var normal = GetOptions(definition).Where(o => o.OptionType == ItemOptionTypes.Option && !o.IsFixedOption()).ToList();
        if (normal.Count == 0)
        {
            return [];
        }

        var maximumLevel = Math.Max(1, normal.SelectMany(o => o.LevelDependentOptions).Select(l => l.Level).DefaultIfEmpty(1).Max());
        return Enumerable.Range(1, Math.Min(maximumLevel, byte.MaxValue))
            .Select(level =>
            {
                var powerUp = normal.Select(o => o.LevelDependentOptions.FirstOrDefault(l => l.Level == level)?.PowerUpDefinition ?? (level == 1 ? o.PowerUpDefinition : null))
                    .FirstOrDefault(p => p is not null);
                var caption = powerUp is null ? level.ToString(CultureInfo.CurrentCulture) : $"{level}: {powerUp}";
                return ((byte)level, caption);
            })
            .ToList();
    }

    /// <summary>
    /// Determines whether the item definition has the luck option.
    /// </summary>
    /// <param name="definition">The item definition.</param>
    /// <returns><c>true</c>, if the item can have luck.</returns>
    public static bool CanHaveLuck(ItemDefinition? definition) => GetOptions(definition).Any(o => o.OptionType == ItemOptionTypes.Luck);

    /// <summary>
    /// Determines whether the item definition has a skill.
    /// </summary>
    /// <param name="definition">The item definition.</param>
    /// <returns><c>true</c>, if the item can have its skill.</returns>
    public static bool CanHaveSkill(ItemDefinition? definition) => definition?.Skill is not null;

    /// <summary>
    /// Determines whether items of the item definition can expire, by the same rule as for the cash shop.
    /// </summary>
    /// <param name="definition">The item definition.</param>
    /// <returns><c>true</c>, if the item can have a <see cref="InitialItem.Duration"/>.</returns>
    public static bool CanBeTimeLimited(ItemDefinition? definition) => definition?.CanBeTimeLimited() is true;

    /// <summary>
    /// Determines whether the item has a duration which the plug-in ignores, because the item can't expire.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns><c>true</c>, if the duration of the item is ignored.</returns>
    public static bool HasIgnoredDuration(InitialItem item) => item.Duration > TimeSpan.Zero && item.Item is not null && !CanBeTimeLimited(item.Item);

    /// <summary>
    /// Gets the caption of an option.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <returns>The caption, which describes the bonus of the option.</returns>
    public static string GetCaption(IncreasableItemOption option)
    {
        var powerUp = option.PowerUpDefinition
                      ?? option.LevelDependentOptions.OrderBy(l => l.Level).FirstOrDefault(l => l.PowerUpDefinition is not null)?.PowerUpDefinition;
        return powerUp?.ToString() ?? $"#{option.Number}";
    }

    /// <summary>
    /// Gets the captions of the selected excellent options of the item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The captions of the selected excellent options.</returns>
    public static IEnumerable<string> GetSelectedExcellentCaptions(InitialItem item)
    {
        return GetExcellentOptions(item.Item)
            .Where(o => (item.ExcellentOptions & (1 << (o.Number - 1))) != 0)
            .Select(GetCaption);
    }

    /// <summary>
    /// Determines whether the plug-in gives the item, which is the case when it has a definition and all options fit to it.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns><c>true</c>, if the item is valid.</returns>
    public static bool IsValid(InitialItem item)
    {
        if (item.Item is not { } definition)
        {
            return false;
        }

        var specification = new ItemSpecification(definition.Group, definition.Number, item.Level, item.Skill, item.Luck, item.OptionLevel, item.ExcellentOptions);
        return GameMasterItemFactory.IsValid(definition, specification);
    }

    /// <summary>
    /// Removes the options which don't fit to the item definition of the item, e.g. after another item definition was selected.
    /// </summary>
    /// <param name="item">The item.</param>
    public static void RemoveUnfittingOptions(InitialItem item)
    {
        var definition = item.Item;
        item.Level = Math.Min(item.Level, definition?.MaximumItemLevel ?? 0);
        item.Skill &= CanHaveSkill(definition);
        item.Luck &= CanHaveLuck(definition);

        var fixedOptions = GetFixedOptions(definition);
        if (fixedOptions.Count > 0)
        {
            item.OptionLevel = (byte)(item.OptionLevel & fixedOptions.Aggregate(0, (mask, o) => mask | o.Number));
        }
        else
        {
            item.OptionLevel = item.OptionLevel > GetOptionLevels(definition).Count ? (byte)0 : item.OptionLevel;
        }

        if (!CanBeTimeLimited(definition))
        {
            item.Duration = TimeSpan.Zero;
        }

        item.ExcellentOptions = (byte)(item.ExcellentOptions & GetExcellentOptions(definition).Aggregate(0, (mask, o) => mask | (1 << (o.Number - 1))));
    }

    private static IEnumerable<IncreasableItemOption> GetOptions(ItemDefinition? definition)
    {
        return definition?.PossibleItemOptions.SelectMany(o => o.PossibleOptions) ?? [];
    }
}
