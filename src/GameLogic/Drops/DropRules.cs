// <copyright file="DropRules.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Drops;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// The rules which decide what can drop. They are shared by the <see cref="DefaultDropGenerator"/>, which rolls the
/// drops, and by the <see cref="DropChanceCalculator"/>, which determines their chances.
/// </summary>
internal static class DropRules
{
    /// <summary>
    /// The maximum difference between the level of a monster and the drop level of a randomly
    /// selected item, so that a monster doesn't drop items which are far below its level.
    /// It doesn't apply to items which are configured explicitly in a drop item group.
    /// </summary>
    private const int DropLevelMaxGap = 12;

    /// <summary>
    /// Determines whether a drop group which isn't defined by the monster itself applies to a monster.
    /// </summary>
    /// <param name="monsterDefinition">The monster.</param>
    /// <param name="group">The drop group.</param>
    /// <returns><c>true</c>, if the group applies to the monster.</returns>
    public static bool IsGroupRelevant(MonsterDefinition monsterDefinition, DropItemGroup group)
    {
        if (group.MinimumMonsterLevel.HasValue && monsterDefinition[Stats.Level] < group.MinimumMonsterLevel)
        {
            return false;
        }

        if (group.MaximumMonsterLevel.HasValue && monsterDefinition[Stats.Level] > group.MaximumMonsterLevel)
        {
            return false;
        }

        if (group.Monster is { } monster && !monster.Equals(monsterDefinition))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Determines whether an item can drop from monsters of a level.
    /// </summary>
    /// <param name="itemDefinition">The item definition.</param>
    /// <param name="monsterLevel">The level of the monster.</param>
    /// <returns><c>true</c>, if it can drop.</returns>
    public static bool CanDropAtMonsterLevel(ItemDefinition itemDefinition, int monsterLevel)
    {
        if (itemDefinition.DropLevel > monsterLevel)
        {
            return false;
        }

        return itemDefinition.MaximumDropLevel is not { } maxDropLevel || monsterLevel <= maxDropLevel;
    }

    /// <summary>
    /// Gets the items which can be selected randomly for monsters of a level.
    /// </summary>
    /// <param name="droppableItems">The items which drop from monsters, see <see cref="GetDroppableItems"/>.</param>
    /// <param name="monsterLevel">The level of the monster.</param>
    /// <param name="isSocketItem">If set to <c>true</c>, only items with sockets are returned; otherwise, only items without them.</param>
    /// <returns>The items.</returns>
    public static List<ItemDefinition> GetRandomItems(IEnumerable<ItemDefinition> droppableItems, int monsterLevel, bool isSocketItem)
        => droppableItems
            .Where(item => CanDropAtMonsterLevel(item, monsterLevel)
                && item.DropLevel > monsterLevel - DropLevelMaxGap
                && (item.MaximumSockets > 0) == isSocketItem)
            .ToList();

    /// <summary>
    /// Gets the items which drop from monsters.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The items.</returns>
    public static List<ItemDefinition> GetDroppableItems(GameConfiguration configuration)
        => configuration.Items.Where(item => item.DropsFromMonsters).ToList();

    /// <summary>
    /// Gets the groups whose items always have the same level, regardless of the <see cref="DropItemGroup.MaximumItemLevel"/>.
    /// Quests only accept items of the <see cref="DropItemGroup.ItemLevel"/>, and events reward exactly these.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The groups of quests and mini games.</returns>
    public static HashSet<DropItemGroup> GetFixedLevelGroups(GameConfiguration configuration)
        => (configuration.Monsters ?? [])
            .SelectMany(monster => monster.Quests ?? [])
            .SelectMany(quest => quest.RequiredItems)
            .Select(requirement => requirement.DropItemGroup)
            .Concat((configuration.MiniGameDefinitions ?? []).SelectMany(miniGame => miniGame.Rewards).Select(reward => reward.ItemReward))
            .OfType<DropItemGroup>()
            .ToHashSet();

    /// <summary>
    /// Gets the items which can be ancient.
    /// </summary>
    /// <param name="droppableItems">The items which drop from monsters.</param>
    /// <returns>The items.</returns>
    public static List<ItemDefinition> GetAncientItems(IEnumerable<ItemDefinition> droppableItems)
        => droppableItems.Where(item => item.PossibleItemSetGroups.Any(HasAncientOption)).ToList();

    /// <summary>
    /// Determines whether the set has ancient options.
    /// </summary>
    /// <param name="itemSet">The item set.</param>
    /// <returns><c>true</c>, if it's an ancient set.</returns>
    public static bool HasAncientOption(ItemSetGroup itemSet)
        => itemSet.Options?.PossibleOptions.Any(option => object.Equals(option.OptionType, ItemOptionTypes.AncientOption)) ?? false;
}
