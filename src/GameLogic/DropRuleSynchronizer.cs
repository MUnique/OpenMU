// <copyright file="DropRuleSynchronizer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Copies the drop rules of a game configuration to another instance of the same configuration.
/// </summary>
public static class DropRuleSynchronizer
{
    /// <summary>
    /// Copies the drop rules, so that the running game uses the saved ones. Everything else stays as it is.
    /// </summary>
    /// <param name="running">The configuration of the running game, which is changed.</param>
    /// <param name="saved">The saved configuration.</param>
    /// <remarks>
    /// Monsters, maps and items which are new in the saved configuration are ignored, because the
    /// running game doesn't know them before its whole configuration is reloaded.
    /// </remarks>
    public static void Synchronize(GameConfiguration running, GameConfiguration saved)
    {
        running.ExcellentItemDropLevelDelta = saved.ExcellentItemDropLevelDelta;
        running.MaximumItemOptionLevelDrop = saved.MaximumItemOptionLevelDrop;

        // The groups come first, because the items, monsters and maps refer to them.
        SynchronizeOwned(running.DropItemGroups, saved.DropItemGroups, running);
        foreach (var (item, savedItem) in Match(running.Items, saved.Items))
        {
            item.DropsFromMonsters = savedItem.DropsFromMonsters;
            item.DropLevel = savedItem.DropLevel;
            item.MaximumDropLevel = savedItem.MaximumDropLevel;
            SynchronizeOwned(item.DropItems, savedItem.DropItems, running);
        }

        foreach (var (monster, savedMonster) in Match(running.Monsters, saved.Monsters))
        {
            monster.NumberOfMaximumItemDrops = savedMonster.NumberOfMaximumItemDrops;
            monster.DropsNoZen = savedMonster.DropsNoZen;
            monster.DropItemGroups.AssignCollection(savedMonster.DropItemGroups, running);
        }

        foreach (var (map, savedMap) in Match(running.Maps, saved.Maps))
        {
            map.DropItemGroups.AssignCollection(savedMap.DropItemGroups, running);
        }
    }

    private static void SynchronizeOwned<T>(ICollection<T> running, ICollection<T> saved, GameConfiguration runningConfiguration)
        where T : class
    {
        // Adds the new and removes the deleted objects, but doesn't change the existing ones.
        running.AssignCollection(saved, runningConfiguration);
        foreach (var (existing, savedObject) in Match(running, saved))
        {
            (existing as IAssignable)?.AssignValuesOf(savedObject, runningConfiguration);
        }
    }

    private static IEnumerable<(T Running, T Saved)> Match<T>(ICollection<T> running, ICollection<T> saved)
        where T : class
        => running.Join(saved, item => item.GetId(), item => item.GetId(), (item, savedItem) => (item, savedItem)).ToList();
}
