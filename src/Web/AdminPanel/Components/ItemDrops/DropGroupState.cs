// <copyright file="DropGroupState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.ItemDrops;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// The state of a drop group when it was loaded, to find out whether it was changed.
/// </summary>
/// <param name="Values">The values of the drop group.</param>
/// <param name="Items">The possible items.</param>
/// <param name="Maps">The maps to which it's assigned.</param>
/// <param name="Monsters">The monsters to which it's assigned.</param>
/// <param name="BoxNames">The names of the boxes which contain it.</param>
internal sealed record DropGroupState(object Values, HashSet<ItemDefinition> Items, HashSet<GameMapDefinition> Maps, HashSet<MonsterDefinition> Monsters, List<string> BoxNames)
{
    /// <summary>
    /// Creates the states of all drop groups.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The states.</returns>
    public static Dictionary<DropItemGroup, DropGroupState> CreateAll(GameConfiguration configuration)
    {
        var result = configuration.DropItemGroups
            .Concat(configuration.Items.SelectMany(item => item.DropItems))
            .Distinct()
            .ToDictionary(group => group, group => new DropGroupState(GetValues(group), group.PossibleItems.ToHashSet(), [], [], []));
        foreach (var map in configuration.Maps)
        {
            foreach (var group in map.DropItemGroups)
            {
                result.GetValueOrDefault(group)?.Maps.Add(map);
            }
        }

        foreach (var item in configuration.Items)
        {
            foreach (var group in item.DropItems)
            {
                result[group].BoxNames.Add($"{item.GetNameForLevel(group.SourceItemLevel)}");
            }
        }

        foreach (var monster in configuration.Monsters)
        {
            foreach (var group in monster.DropItemGroups)
            {
                result.GetValueOrDefault(group)?.Monsters.Add(monster);
            }
        }

        return result;
    }

    /// <summary>
    /// Determines whether the drop group drops the same items with the same chance from the same monsters.
    /// </summary>
    /// <param name="other">The other state.</param>
    /// <returns><c>true</c>, if nothing which affects the drops is different.</returns>
    public bool HasSameDrops(DropGroupState other)
        => this.Values.Equals(other.Values)
           && this.Items.SetEquals(other.Items)
           && this.Maps.SetEquals(other.Maps)
           && this.Monsters.SetEquals(other.Monsters);

    private static object GetValues(DropItemGroup group)
    {
        var box = group as ItemDropItemGroup;
        return (
            (group.Chance, group.ItemType, group.MinimumMonsterLevel, group.MaximumMonsterLevel, group.Monster, group.ItemLevel, group.MaximumItemLevel),
            (group.ExcellentOptionsAddChance, group.ExcellentOptionsMaximumOptionsPerItem, group.SocketCountTable),
            (box?.SourceItemLevel, box?.MinimumLevel, box?.MaximumLevel, box?.MoneyAmount, box?.RequiredCharacterLevel, box?.DropEffect));
    }
}
