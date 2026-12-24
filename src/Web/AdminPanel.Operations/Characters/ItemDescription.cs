// <copyright file="ItemDescription.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;

/// <summary>A readable description of an item.</summary>
/// <param name="Name">The name with the level and the ancient set.</param>
/// <param name="Options">The options.</param>
public sealed record ItemDescription(string Name, IReadOnlyList<string> Options)
{
    /// <inheritdoc />
    public override string ToString() => string.Join(", ", this.Options.Prepend(this.Name));

    /// <summary>Describes an item in the current culture.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The description.</returns>
    internal static ItemDescription Create(Item item)
    {
        var set = item.ItemSetGroups.FirstOrDefault(s => s.AncientSetDiscriminator != 0)?.ItemSetGroup?.Name.ToString();
        var name = $"{item.Definition?.GetNameForLevel(item.Level)}{(item.Level > 0 ? $"+{item.Level}" : string.Empty)}";
        var options = item.ItemOptions
            .Where(link => link.ItemOption?.OptionType != ItemOptionTypes.SocketOption)
            .OrderBy(link => link.ItemOption?.OptionType?.Name.ToString(), StringComparer.Ordinal)
            .ThenBy(link => link.ItemOption?.Number)
            .Select(link => Describe(link, item.Level))
            .ToList();
        if (item.HasSkill && item.Definition?.Skill is { } skill)
        {
            options.Insert(0, skill.Name.ToString() ?? string.Empty);
        }

        for (var i = 0; i < item.SocketCount; i++)
        {
            var link = item.ItemOptions.FirstOrDefault(o => o.ItemOption?.OptionType == ItemOptionTypes.SocketOption && o.Index == i);
            options.Add($"[{i + 1}] {(link is null ? "-" : Describe(link, item.Level))}");
        }

        return new ItemDescription(set is null ? name : $"{set} {name}", options);
    }

    /// <summary>Describes an option of an item in the current culture.</summary>
    /// <param name="link">The option.</param>
    /// <param name="itemLevel">The level of the item.</param>
    /// <returns>The description.</returns>
    internal static string Describe(ItemOptionLink link, int itemLevel)
        => link.ItemOption is { } option ? Describe(option, option.LevelType == LevelType.ItemLevel ? itemLevel : link.Level) : string.Empty;

    /// <summary>Describes an option of a level in the current culture.</summary>
    /// <param name="option">The option.</param>
    /// <param name="level">The level.</param>
    /// <returns>The type of the option and its effect.</returns>
    internal static string Describe(IncreasableItemOption option, int level)
    {
        var effect = DescribeEffect(option, level);
        return effect.Length == 0 ? $"{option.OptionType?.Name}" : $"{option.OptionType?.Name}: {effect}";
    }

    /// <summary>Describes only the effect of an option of a level in the current culture.</summary>
    /// <param name="option">The option.</param>
    /// <param name="level">The level.</param>
    /// <returns>The effect, or an empty text.</returns>
    internal static string DescribeEffect(IncreasableItemOption option, int level)
        => $"{option.LevelDependentOptions.FirstOrDefault(l => l.Level == level)?.PowerUpDefinition ?? option.PowerUpDefinition}";
}
