// <copyright file="DropChanceCalculator.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Drops;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Calculates the real chances of drops by the same rules as the <see cref="DefaultDropGenerator"/>.
/// </summary>
/// <remarks>
/// Drops which depend on the player aren't included: the drops of its active quests, its own drop groups
/// and its bonus on the item drop rate. An instance caches lists of items, so create a new one after the
/// configuration was changed.
/// </remarks>
public sealed class DropChanceCalculator
{
    private readonly List<ItemDefinition> _droppableItems;
    private readonly List<ItemDefinition> _ancientItems;
    private readonly Dictionary<(int Level, bool IsSocketItem), IReadOnlyList<ItemDefinition>> _randomItems = [];
    private readonly int _excellentItemDropLevelDelta;
    private readonly int _itemDropLevelGap;

    /// <summary>
    /// Initializes a new instance of the <see cref="DropChanceCalculator"/> class.
    /// </summary>
    /// <param name="configuration">The game configuration.</param>
    public DropChanceCalculator(GameConfiguration configuration)
    {
        this._droppableItems = DropRules.GetDroppableItems(configuration);
        this._ancientItems = DropRules.GetAncientItems(this._droppableItems).Where(item => item.IsActive).ToList();
        this._excellentItemDropLevelDelta = configuration.ExcellentItemDropLevelDelta;
        this._itemDropLevelGap = configuration.ItemDropLevelGap;
    }

    /// <summary>
    /// Gets the groups which apply to a monster on a map, in the order in which the drop generator considers them.
    /// </summary>
    /// <param name="monster">The monster.</param>
    /// <param name="map">The map on which it's killed; <c>null</c>, to consider just the groups of the monster.</param>
    /// <returns>The groups. A group which is assigned to the monster and to the map is returned twice, because it's rolled twice.</returns>
    public static IReadOnlyList<DropItemGroup> GetGroups(MonsterDefinition monster, GameMapDefinition? map)
    {
        var groups = monster.DropItemGroups.ToList();
        if (map is not null)
        {
            groups.AddRange(map.DropItemGroups.Where(group => IsGroupOfMapRelevant(monster, group)));
        }

        if (monster.DropsNoZen)
        {
            groups.RemoveAll(group => group.ItemType == SpecialItemType.Money);
        }

        return groups;
    }

    /// <summary>
    /// Determines whether a group applies to a monster, if it's assigned to the map of the monster.
    /// </summary>
    /// <param name="monster">The monster.</param>
    /// <param name="group">The group.</param>
    /// <returns><c>true</c>, if the monster can drop it.</returns>
    public static bool IsGroupOfMapRelevant(MonsterDefinition monster, DropItemGroup group)
        => monster.ObjectKind != NpcObjectKind.Destructible
           && !(monster.DropsNoZen && group.ItemType == SpecialItemType.Money)
           && (HasLevel(monster) || group is { MinimumMonsterLevel: null, MaximumMonsterLevel: null })
           && DropRules.IsGroupRelevant(monster, group);

    /// <summary>
    /// Gets the real chance of each group of a box.
    /// </summary>
    /// <param name="groups">The groups of the box for one source item level.</param>
    /// <returns>The groups with their chances.</returns>
    public static IReadOnlyList<(DropItemGroup Group, double Chance)> GetBoxChances(IEnumerable<DropItemGroup> groups)
    {
        var remaining = 1.0;
        var result = new List<(DropItemGroup Group, double Chance)>();
        foreach (var group in groups.OrderBy(group => group.Chance))
        {
            var chance = Math.Min(remaining, group.Chance);
            remaining -= chance;
            result.Add((group, chance));
        }

        return result;
    }

    /// <summary>
    /// Calculates the chances per kill of a monster.
    /// </summary>
    /// <param name="monster">The monster.</param>
    /// <param name="map">The map on which it's killed; <c>null</c>, to consider just the groups of the monster.</param>
    /// <returns>The chances; <c>null</c>, if a group has an invalid chance.</returns>
    public DropChances? CalculateKill(MonsterDefinition monster, GameMapDefinition? map)
    {
        var groups = GetGroups(monster, map);
        if (!AreChancesValid(groups))
        {
            return null;
        }

        var rolls = Math.Max(0, monster.NumberOfMaximumItemDrops);
        var guaranteed = groups.Where(group => group.Chance >= 1.0).Select(group => new DropGroupChance(group, 1, 1, 1, this.GetItems(monster, group))).ToList();
        var ignored = guaranteed.Skip(rolls).Select(group => group with { Chance = 0, ChancePerRoll = 0, Rolls = 0 }).ToList();
        guaranteed = guaranteed.Take(rolls).ToList();

        var remainingRolls = rolls - guaranteed.Count;
        var randomGroups = groups.Where(group => group.Chance < 1.0).ToList();
        var total = randomGroups.Sum(group => group.Chance);
        var scale = Math.Max(1.0, total);
        var random = randomGroups
            .Select(group => CreateRandom(group, group.Chance / scale, remainingRolls, this.GetItems(monster, group)))
            .OrderByDescending(group => group.ChancePerRoll)
            .ToList();
        return new DropChances(guaranteed, random, Math.Max(0, 1.0 - total), ignored);
    }

    /// <summary>
    /// Calculates the chances per opened box.
    /// </summary>
    /// <param name="groups">The groups of the box for one source item level.</param>
    /// <returns>The chances; <c>null</c>, if a group has an invalid chance.</returns>
    public DropChances? CalculateBox(IEnumerable<ItemDropItemGroup> groups)
    {
        var orderedGroups = groups.OrderBy(group => group.Chance).ToList<DropItemGroup>();
        if (!AreChancesValid(orderedGroups))
        {
            return null;
        }

        // One roll from 0 to 1 passes through the groups, starting with the lowest chance. When the
        // chances add up to more than 1, the last groups are never or less often reached.
        var chances = GetBoxChances(orderedGroups);
        return new DropChances(
            [],
            chances.Select(entry => new DropGroupChance(entry.Group, entry.Chance, entry.Chance, 1, this.GetSelectableItems(entry.Group, entry.Group.PossibleItems))).OrderByDescending(group => group.Chance).ToList(),
            Math.Max(0, 1.0 - chances.Sum(entry => entry.Chance)),
            []);
    }

    /// <summary>
    /// Calculates the chances per given reward of a mini game.
    /// </summary>
    /// <param name="group">The group of the reward.</param>
    /// <returns>The chances; <c>null</c>, if the group has an invalid chance.</returns>
    public DropChances? CalculateReward(DropItemGroup group)
    {
        if (!AreChancesValid([group]))
        {
            return null;
        }

        // A reward without a chance is always given, see MiniGameRewardService.
        var chance = group.Chance is 0 or >= 1 ? 1 : group.Chance;
        var result = new DropGroupChance(group, chance, chance, 1, this.GetSelectableItems(group, group.PossibleItems));
        return new DropChances([], [result], 1.0 - chance, []);
    }

    private static bool AreChancesValid(IEnumerable<DropItemGroup> groups)
        => groups.All(group => double.IsFinite(group.Chance) && group.Chance >= 0);

    private static bool HasLevel(MonsterDefinition monster)
        => monster.Attributes.Any(attribute => attribute.AttributeDefinition == Stats.Level);

    /// <summary>
    /// Gets the level of the monster, or a level for which no item drops, if it has none. That's the case for destructible objects.
    /// </summary>
    private static int GetLevel(MonsterDefinition monster) => HasLevel(monster) ? (int)monster[Stats.Level] : -1;

    private static DropGroupChance CreateRandom(DropItemGroup group, double chancePerRoll, int rolls, IReadOnlyList<ItemDefinition> items)
        => new(group, DropChances.ToChance(Math.Pow(1.0 - chancePerRoll, rolls)), chancePerRoll, rolls, items);

    /// <summary>
    /// Gets the items of a group like <c>GenerateItemDropOrMoney</c> of the drop generator.
    /// </summary>
    private IReadOnlyList<ItemDefinition> GetItems(MonsterDefinition monster, DropItemGroup group)
    {
        if (group.PossibleItems.Count > 0)
        {
            // The items of the groups of the monster itself drop independent of its level.
            return monster.DropItemGroups.Contains(group)
                ? this.GetSelectableItems(group, group.PossibleItems)
                : this.GetSelectableItems(group, group.PossibleItems.Where(item => DropRules.CanDropAtMonsterLevel(item, GetLevel(monster))));
        }

        return group.ItemType switch
        {
            SpecialItemType.Ancient => this._ancientItems,
            SpecialItemType.Excellent => this.GetRandomItems(GetLevel(monster) - this._excellentItemDropLevelDelta, false),
            SpecialItemType.RandomItem => this.GetRandomItems(GetLevel(monster), false),
            SpecialItemType.SocketItem => this.GetRandomItems(GetLevel(monster), true),
            _ => [],
        };
    }

    /// <summary>
    /// Gets the items of a group with explicitly configured items.
    /// </summary>
    private IReadOnlyList<ItemDefinition> GetSelectableItems(DropItemGroup group, IEnumerable<ItemDefinition> possibleItems)
        => group.ItemType switch
        {
            SpecialItemType.Ancient => this._ancientItems,
            SpecialItemType.Excellent => possibleItems.Where(item => item is { IsActive: true, MaximumSockets: 0 }).ToList(),
            _ => possibleItems.Where(item => item.IsActive).ToList(),
        };

    private IReadOnlyList<ItemDefinition> GetRandomItems(int level, bool isSocketItem)
    {
        if (level is < byte.MinValue or > byte.MaxValue)
        {
            return [];
        }

        if (!this._randomItems.TryGetValue((level, isSocketItem), out var items))
        {
            items = DropRules.GetRandomItems(this._droppableItems, level, this._itemDropLevelGap, isSocketItem).Where(item => item.IsActive).ToList();
            this._randomItems.Add((level, isSocketItem), items);
        }

        return items;
    }
}
