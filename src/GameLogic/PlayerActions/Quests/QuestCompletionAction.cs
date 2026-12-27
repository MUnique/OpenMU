// <copyright file="QuestCompletionAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Quests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.Quest;
using MUnique.OpenMU.Persistence;

/// <summary>
/// A player action which implements the completion of a quest.
/// </summary>
public class QuestCompletionAction
{
    /// <summary>
    /// Tries to completes the quest of the given group and number for the specified player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="group">The group.</param>
    /// <param name="number">The number.</param>
    public async ValueTask CompleteQuestAsync(Player player, short group, short number)
    {
        using var loggerScope = player.Logger.BeginScope(this.GetType());
        var questState = player.GetQuestState(group, number);
        var activeQuest = questState?.ActiveQuest;
        if (activeQuest is null)
        {
            player.Logger.LogDebug("Failed, no active quest");
            return;
        }

        if (GetHandedInItems(player, activeQuest) is not { } handedInItems)
        {
            return;
        }

        foreach (var requiredKills in activeQuest.RequiredMonsterKills)
        {
            var currentKillCount = questState!.RequirementStates.FirstOrDefault(r => object.Equals(r.Requirement, requiredKills))?.KillCount ?? 0;
            if (currentKillCount >= requiredKills.MinimumNumber)
            {
                continue;
            }

            player.Logger.LogDebug("Failed, required kills of monster {0}: {1}/{2};", requiredKills.Monster?.Designation, currentKillCount, requiredKills.MinimumNumber);
            return;
        }

        if (activeQuest.RequiresClientAction && !questState!.ClientActionPerformed)
        {
            player.Logger.LogDebug("Failed, client action not performed.");
            return;
        }

        if (activeQuest.EvolvesIntoInactiveClass(player))
        {
            player.Logger.LogDebug("Failed, the quest evolves into the inactive class {0}.", player.SelectedCharacter?.CharacterClass?.NextGenerationClass);
            return;
        }

        if (!activeQuest.HasAvailableRewards())
        {
            player.Logger.LogDebug("Failed, quest {0}/{1} rewards a skill which isn't available.", activeQuest.Group, activeQuest.Number);
            return;
        }

        // An item reward without item would throw while the rewards are added, after the items were taken.
        if (activeQuest.Rewards.Any(reward => reward.RewardType == QuestRewardType.Item && reward.ItemReward is null))
        {
            player.Logger.LogError("Failed, quest {0}/{1} has an item reward without item.", activeQuest.Group, activeQuest.Number);
            return;
        }

        if (GetRefusal(player, activeQuest, handedInItems) is { } refusal)
        {
            player.Logger.LogDebug("Refused, {0}.", refusal);
            await player.InvokeViewPlugInAsync<IQuestCompletionResponsePlugIn>(p => p.QuestCompletionRefusedAsync(activeQuest, refusal)).ConfigureAwait(false);
            return;
        }

        questState!.LastFinishedQuest = activeQuest;
        foreach (var item in handedInItems)
        {
            await player.DestroyInventoryItemAsync(item).ConfigureAwait(false);
        }

        foreach (var reward in activeQuest.Rewards)
        {
            await AddRewardAsync(player, reward, activeQuest).ConfigureAwait(false);
        }

        await questState.ClearAsync(player.PersistenceContext).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IQuestCompletionResponsePlugIn>(p => p.QuestCompletedAsync(activeQuest)).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the items of the inventory which are handed in for the required items of the quest. Each item is handed in
    /// for one requirement only; the requirements of a level pick first, so that an item of any level doesn't take the
    /// item which a requirement of a level needs. Equipped items aren't handed in.
    /// </summary>
    /// <returns>The handed in items, or <c>null</c> if the inventory doesn't have the required items.</returns>
    private static List<Item>? GetHandedInItems(Player player, QuestDefinition quest)
    {
        var handedInItems = new List<Item>();
        foreach (var requiredItem in quest.RequiredItems.OrderBy(requiredItem => requiredItem.DropItemGroup?.ItemLevel is null))
        {
            var requiredLevel = requiredItem.DropItemGroup?.ItemLevel;
            var items = player.Inventory?.Items
                .Where(item => item.ItemSlot > InventoryConstants.LastEquippableItemSlotIndex
                               && Equals(item.Definition, requiredItem.Item)
                               && (requiredLevel is null || requiredLevel == item.Level)
                               && !handedInItems.Contains(item))
                .Take(requiredItem.MinimumNumber)
                .ToList() ?? [];
            if (items.Count < requiredItem.MinimumNumber)
            {
                player.Logger.LogDebug("Failed, required item not found: {0}", requiredItem.Item?.GetNameForLevel(requiredLevel ?? 0));
                return null;
            }

            handedInItems.AddRange(items);
        }

        return handedInItems;
    }

    /// <summary>
    /// Gets the reason why the player can't take the rewards of the quest, or <c>null</c> if the player can take them.
    /// The space of the handed in items counts as free, because they are removed before the rewards are added.
    /// </summary>
    private static QuestCompletionRefusal? GetRefusal(Player player, QuestDefinition quest, ICollection<Item> handedInItems)
    {
        var itemRewards = quest.Rewards
            .Where(reward => reward.RewardType == QuestRewardType.Item)
            .Select(reward => reward.ItemReward)
            .OfType<Item>()
            .ToList();
        if (itemRewards.Count > 0 && player.Inventory?.CanAddItems(itemRewards, handedInItems) is not true)
        {
            return QuestCompletionRefusal.InventoryFull;
        }

        var moneyReward = quest.Rewards
            .Where(reward => reward.RewardType == QuestRewardType.Money)
            .Sum(reward => (long)reward.Value);
        if (moneyReward > 0 && (moneyReward > int.MaxValue || !player.CanAddMoney((int)moneyReward)))
        {
            return QuestCompletionRefusal.ZenLimitReached;
        }

        return null;
    }

    private static async ValueTask AddRewardAsync(Player player, QuestReward reward, QuestDefinition quest)
    {
        switch (reward.RewardType)
        {
            case QuestRewardType.Attribute:
                var attribute = player.SelectedCharacter!.Attributes.FirstOrDefault(a => object.Equals(a.Definition, reward.AttributeReward));
                if (attribute is null)
                {
                    attribute = player.PersistenceContext.CreateNew<StatAttribute>(reward.AttributeReward, 0);
                    player.SelectedCharacter.Attributes.Add(attribute);

                    // The attribute system of the player read the stats of the character when it entered the game.
                    player.Attributes?.TryAddStatAttribute(attribute);
                }

                attribute.Value += reward.Value;

                // Compensate level-up points when doing a quest at a later level. The level can also be below the one of the quest,
                // e.g. after a character reset. Then there is nothing to compensate, and no points must be taken.
                if (attribute.Definition == Stats.PointsPerLevelUp)
                {
                    var playerLevel = (int)player.Attributes![Stats.Level];
                    player.SelectedCharacter.LevelUpPoints += Math.Max(0, playerLevel - quest.MinimumCharacterLevel) * reward.Value;
                }

                await player.InvokeViewPlugInAsync<ILegacyQuestRewardPlugIn>(p => p.ShowAsync(player, QuestRewardType.Attribute, reward.Value, attribute.Definition)).ConfigureAwait(false);
                break;
            case QuestRewardType.Item:
                var item = player.PersistenceContext.CreateNew<Item>();
                item.AssignValues(reward.ItemReward ?? throw new InvalidOperationException($"Reward {reward.GetId()} is defined as item reward, but has no item assigned"));
                if (await player.Inventory!.AddItemAsync(item).ConfigureAwait(false))
                {
                    await player.InvokeViewPlugInAsync<IItemAppearPlugIn>(p => p.ItemAppearAsync(item)).ConfigureAwait(false);
                }
                else if (player.CurrentMap is { } currentMap)
                {
                    var (droppedItem, wasPersisted) = player.ReleaseItemForDrop(item);
                    await currentMap.AddAsync(new DroppedItem(droppedItem, player.Position, currentMap, player, player.GetAsEnumerable(), wasPersisted)).ConfigureAwait(false);
                }
                else
                {
                    // Not saved, so that it doesn't stay on the database without a storage.
                    player.PersistenceContext.Detach(item);
                    player.Logger.LogWarning("Quest reward item {Item} of player {Player} is lost: the inventory is full and the player is on no map.", item, player);
                }

                break;
            case QuestRewardType.LevelUpPoints:
                player.SelectedCharacter!.LevelUpPoints += reward.Value;
                await player.InvokeViewPlugInAsync<ILegacyQuestRewardPlugIn>(p => p.ShowAsync(player, QuestRewardType.LevelUpPoints, reward.Value, null)).ConfigureAwait(false);
                break;
            case QuestRewardType.CharacterEvolutionFirstToSecond:
                {
                    var previousClass = player.SelectedCharacter!.CharacterClass
                                        ?? throw new InvalidOperationException($"Character has no class");
                    player.SelectedCharacter.CharacterClass = previousClass.NextGenerationClass
                                                              ?? throw new InvalidOperationException($"Current character class has no next generation");
                    player.ApplyCharacterClassChange(previousClass);
                    await player.ForEachWorldObserverAsync<ILegacyQuestRewardPlugIn>(
                        p => p.ShowAsync(
                            player,
                            QuestRewardType.CharacterEvolutionFirstToSecond,
                            reward.Value,
                            null),
                        true).ConfigureAwait(false);
                    break;
                }

            case QuestRewardType.CharacterEvolutionSecondToThird:
                {
                    var previousClass = player.SelectedCharacter!.CharacterClass
                                        ?? throw new InvalidOperationException($"Character has no class");
                    player.SelectedCharacter.CharacterClass = previousClass.NextGenerationClass
                                                              ?? throw new InvalidOperationException($"Current character class has no next generation");
                    player.ApplyCharacterClassChange(previousClass);
                    await player.ForEachWorldObserverAsync<ILegacyQuestRewardPlugIn>(
                        p => p.ShowAsync(
                            player,
                            QuestRewardType.CharacterEvolutionSecondToThird,
                            reward.Value,
                            null),
                        true).ConfigureAwait(false);
                    await player.InvokeViewPlugInAsync<IUpdateMasterStatsPlugIn>(p => p.SendMasterStatsAsync()).ConfigureAwait(false);
                    break;
                }

            case QuestRewardType.Experience:
                await player.AddExperienceAsync(reward.Value, null).ConfigureAwait(false);
                break;
            case QuestRewardType.Money:
                player.TryAddMoney(reward.Value);
                await player.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);
                break;
            case QuestRewardType.GensAttribution:
                // not yet implemented.
                break;
            case QuestRewardType.Skill:
                if (reward.SkillReward is not { } skill)
                {
                    player.Logger.LogError("Reward has no skill defined.");
                    return;
                }

                if (player.SkillList is not { } skillList)
                {
                    player.Logger.LogError("Can't reward the skill; SkillList is null.");
                    return;
                }

                if (!skillList.ContainsSkill(skill.Number.ToUnsigned()))
                {
                    await skillList.AddLearnedSkillAsync(skill).ConfigureAwait(false);
                }
                else
                {
                    player.Logger.LogWarning($"Skill {skill} is already learned.");
                }

                break;
            default:
                player.Logger.LogWarning("Unknown reward type: {0}", reward.RewardType);
                break;
        }
    }
}