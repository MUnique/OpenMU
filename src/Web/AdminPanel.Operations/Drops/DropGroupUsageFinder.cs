// <copyright file="DropGroupUsageFinder.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Drops;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Drops;
using MUnique.OpenMU.Persistence;

/// <summary>Finds out what is affected by a change of a drop group.</summary>
public static class DropGroupUsageFinder
{
    /// <summary>Finds the drop groups which nothing uses.</summary>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="groupIdsOfCharacters">The identifiers of the groups which are assigned to characters, which aren't part of the configuration.</param>
    /// <returns>The drop groups.</returns>
    public static IReadOnlyList<DropItemGroup> FindUnused(GameConfiguration configuration, IReadOnlyCollection<Guid> groupIdsOfCharacters)
    {
        var used = configuration.Maps.SelectMany(map => map.DropItemGroups)
            .Concat(configuration.Monsters.SelectMany(monster => monster.DropItemGroups))
            .Concat(configuration.Monsters.SelectMany(monster => monster.Quests).SelectMany(quest => quest.RequiredItems).Select(required => required.DropItemGroup).OfType<DropItemGroup>())
            .Concat(configuration.MiniGameDefinitions.SelectMany(miniGame => miniGame.Rewards).Select(reward => reward.ItemReward).OfType<DropItemGroup>())
            .ToHashSet();
        return configuration.DropItemGroups
            .Where(group => group is not ItemDropItemGroup && !used.Contains(group) && !groupIdsOfCharacters.Contains(group.GetId()) && Find(configuration, group).IsUnused)
            .ToList();
    }

    /// <summary>Finds everything which uses a drop group.</summary>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="group">The drop group.</param>
    /// <param name="formerMaps">The maps to which the group was assigned before.</param>
    /// <param name="formerMonsters">The monsters to which the group was assigned before.</param>
    /// <returns>The usage, including the former one.</returns>
    public static DropGroupUsage Find(GameConfiguration configuration, DropItemGroup group, IReadOnlySet<GameMapDefinition>? formerMaps = null, IReadOnlySet<MonsterDefinition>? formerMonsters = null)
    {
        bool IsAssignedToMonster(MonsterDefinition monster) => monster.DropItemGroups.Contains(group) || formerMonsters?.Contains(monster) is true;

        var monsters = configuration.Monsters.Where(IsAssignedToMonster).ToHashSet();
        var maps = new HashSet<GameMapDefinition>();
        foreach (var map in configuration.Maps)
        {
            var isAssigned = map.DropItemGroups.Contains(group) || formerMaps?.Contains(map) is true;
            var affected = map.MonsterSpawns
                .Select(spawn => spawn.MonsterDefinition)
                .OfType<MonsterDefinition>()
                .Where(monster => monster.ObjectKind is NpcObjectKind.Monster or NpcObjectKind.Destructible)
                .Distinct()
                .Where(monster => IsAssignedToMonster(monster) || (isAssigned && DropChanceCalculator.IsGroupOfMapRelevant(monster, group)))
                .ToList();
            if (isAssigned || affected.Count > 0)
            {
                maps.Add(map);
                monsters.UnionWith(affected);
            }
        }

        var id = group.GetId().ToString();
        return new DropGroupUsage(
            monsters.OrderBy(monster => monster.Number).Select(monster => $"{monster.Designation}").ToList(),
            maps.OrderBy(map => map.Number).Select(map => $"{map.Name}").ToList(),
            configuration.Items.Where(item => item.DropItems.Any(boxGroup => boxGroup.Equals(group))).Select(item => $"{item.GetNameForLevel(((ItemDropItemGroup)group).SourceItemLevel)}").ToList(),
            configuration.Monsters.SelectMany(monster => monster.Quests).Where(quest => quest.RequiredItems.Any(required => group.Equals(required.DropItemGroup))).Select(quest => $"{quest.Name}").Distinct().ToList(),
            configuration.MiniGameDefinitions.Where(miniGame => miniGame.Rewards.Any(reward => group.Equals(reward.ItemReward))).Select(miniGame => $"{miniGame.Name}").ToList(),
            configuration.PlugInConfigurations.Count(plugIn => plugIn.CustomConfiguration?.Contains(id, StringComparison.OrdinalIgnoreCase) is true));
    }
}
