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
    /// Finds the objects to which the saved drop rules refer, but which the running game doesn't know. They have to be
    /// loaded with the whole configuration first, because a dropped item needs the definition of the running game.
    /// </summary>
    /// <param name="running">The configuration of the running game.</param>
    /// <param name="saved">The saved configuration.</param>
    /// <returns>The unknown objects.</returns>
    public static IReadOnlyCollection<object> FindUnknownReferences(GameConfiguration running, GameConfiguration saved)
    {
        var unknown = new HashSet<object>();
        var items = GetIds(running.Items);
        var monsters = GetIds(running.Monsters);
        var socketCountTables = GetIds(running.WeightedValueTables);
        var groups = GetIds(saved.DropItemGroups);
        foreach (var group in saved.DropItemGroups.Concat(Match(running.Items, saved.Items).SelectMany(match => match.Saved.DropItems)))
        {
            AddUnknown(group.PossibleItems, items);
            AddUnknown(group.Monster is { } monster ? [monster] : [], monsters);
            AddUnknown(group.SocketCountTable is { } table ? [table] : [], socketCountTables);
        }

        foreach (var (_, savedMonster) in Match(running.Monsters, saved.Monsters))
        {
            AddUnknown(savedMonster.DropItemGroups, groups);
        }

        foreach (var (_, savedMap) in Match(running.Maps, saved.Maps))
        {
            AddUnknown(savedMap.DropItemGroups, groups);
        }

        return unknown;

        void AddUnknown(IEnumerable<object> references, HashSet<Guid> knownIds)
            => unknown.UnionWith(references.Where(reference => !knownIds.Contains(reference.GetId())));
    }

    /// <summary>
    /// Copies the drop rules, so that the running game uses the saved ones. Everything else stays as it is.
    /// If it fails, the drop rules of the running game are restored.
    /// </summary>
    /// <param name="running">The configuration of the running game, which is changed.</param>
    /// <param name="saved">The saved configuration.</param>
    /// <remarks>
    /// The rules of monsters, maps and items which are new in the saved configuration are ignored, because the
    /// running game doesn't know them before its whole configuration is reloaded. The other rules must not refer to
    /// them, see <see cref="FindUnknownReferences"/>.
    /// </remarks>
    public static void Synchronize(GameConfiguration running, GameConfiguration saved)
    {
        var undo = new Stack<Action>();
        try
        {
            Synchronize(running, saved, undo);
        }
        catch
        {
            while (undo.TryPop(out var restore))
            {
                restore();
            }

            throw;
        }
    }

    private static void Synchronize(GameConfiguration running, GameConfiguration saved, Stack<Action> undo)
    {
        var (levelDelta, optionLevel) = (running.ExcellentItemDropLevelDelta, running.MaximumItemOptionLevelDrop);
        undo.Push(() => (running.ExcellentItemDropLevelDelta, running.MaximumItemOptionLevelDrop) = (levelDelta, optionLevel));
        running.ExcellentItemDropLevelDelta = saved.ExcellentItemDropLevelDelta;
        running.MaximumItemOptionLevelDrop = saved.MaximumItemOptionLevelDrop;

        // The groups come first, because the items, monsters and maps refer to them.
        SynchronizeOwned(running.DropItemGroups, saved.DropItemGroups, running, undo);
        foreach (var (item, savedItem) in Match(running.Items, saved.Items))
        {
            var (dropsFromMonsters, dropLevel, maximumDropLevel) = (item.DropsFromMonsters, item.DropLevel, item.MaximumDropLevel);
            undo.Push(() => (item.DropsFromMonsters, item.DropLevel, item.MaximumDropLevel) = (dropsFromMonsters, dropLevel, maximumDropLevel));
            item.DropsFromMonsters = savedItem.DropsFromMonsters;
            item.DropLevel = savedItem.DropLevel;
            item.MaximumDropLevel = savedItem.MaximumDropLevel;
            SynchronizeOwned(item.DropItems, savedItem.DropItems, running, undo);
        }

        foreach (var (monster, savedMonster) in Match(running.Monsters, saved.Monsters))
        {
            var (maximumDrops, dropsNoZen) = (monster.NumberOfMaximumItemDrops, monster.DropsNoZen);
            undo.Push(() => (monster.NumberOfMaximumItemDrops, monster.DropsNoZen) = (maximumDrops, dropsNoZen));
            monster.NumberOfMaximumItemDrops = savedMonster.NumberOfMaximumItemDrops;
            monster.DropsNoZen = savedMonster.DropsNoZen;
            SynchronizeCollection(monster.DropItemGroups, savedMonster.DropItemGroups, running, undo);
        }

        foreach (var (map, savedMap) in Match(running.Maps, saved.Maps))
        {
            SynchronizeCollection(map.DropItemGroups, savedMap.DropItemGroups, running, undo);
        }
    }

    private static void SynchronizeOwned<T>(ICollection<T> running, ICollection<T> saved, GameConfiguration runningConfiguration, Stack<Action> undo)
        where T : class, IAssignable, ICloneable<T>
    {
        // Adds the new and removes the deleted objects, but doesn't change the existing ones.
        SynchronizeCollection(running, saved, runningConfiguration, undo);
        foreach (var (existing, savedObject) in Match(running, saved))
        {
            var previous = existing.Clone(runningConfiguration);
            undo.Push(() => existing.AssignValuesOf(previous, runningConfiguration));
            existing.AssignValuesOf(savedObject, runningConfiguration);
        }
    }

    private static void SynchronizeCollection<T>(ICollection<T> running, ICollection<T> saved, GameConfiguration runningConfiguration, Stack<Action> undo)
        where T : class
    {
        var previous = running.ToList();
        undo.Push(() =>
        {
            running.Clear();
            previous.ForEach(running.Add);
        });
        running.AssignCollection(saved, runningConfiguration);
    }

    private static HashSet<Guid> GetIds(IEnumerable<object> objects) => objects.Select(item => item.GetId()).ToHashSet();

    private static List<(T Running, T Saved)> Match<T>(ICollection<T> running, ICollection<T> saved)
        where T : class
        => running.Join(saved, item => item.GetId(), item => item.GetId(), (item, savedItem) => (item, savedItem)).ToList();
}
