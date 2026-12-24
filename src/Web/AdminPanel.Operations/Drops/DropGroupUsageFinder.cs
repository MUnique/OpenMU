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
    /// <returns>The drop groups. They may still be assigned to single characters, which aren't part of the configuration.</returns>
    public static IReadOnlyList<DropItemGroup> FindUnused(GameConfiguration configuration)
    {
        var used = configuration.Maps.SelectMany(map => map.DropItemGroups)
            .Concat(configuration.Monsters.SelectMany(monster => monster.DropItemGroups))
            .Concat(configuration.Monsters.SelectMany(monster => monster.Quests).SelectMany(quest => quest.RequiredItems).Select(required => required.DropItemGroup).OfType<DropItemGroup>())
            .Concat(configuration.MiniGameDefinitions.SelectMany(miniGame => miniGame.Rewards).Select(reward => reward.ItemReward).OfType<DropItemGroup>())
            .ToHashSet();
        return configuration.DropItemGroups
            .Where(group => group is not ItemDropItemGroup && !used.Contains(group) && Find(configuration, group).IsUnused)
            .ToList();
    }

    /// <summary>Finds everything which uses a drop group.</summary>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="group">The drop group.</param>
    /// <returns>The usage.</returns>
    public static DropGroupUsage Find(GameConfiguration configuration, DropItemGroup group)
    {
        var monsters = configuration.Monsters.Where(monster => monster.DropItemGroups.Contains(group)).ToHashSet();
        var maps = new HashSet<GameMapDefinition>();
        foreach (var map in configuration.Maps)
        {
            var isAssigned = map.DropItemGroups.Contains(group);
            var affected = map.MonsterSpawns
                .Select(spawn => spawn.MonsterDefinition)
                .OfType<MonsterDefinition>()
                .Where(monster => monster.ObjectKind is NpcObjectKind.Monster or NpcObjectKind.Destructible)
                .Distinct()
                .Where(monster => monster.DropItemGroups.Contains(group) || (isAssigned && DropChanceCalculator.GetGroups(monster, map).Contains(group)))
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
