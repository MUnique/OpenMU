// <copyright file="PlayerQuestExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Quests;

using MUnique.OpenMU.DataModel.Configuration.Quests;

/// <summary>
/// Quest related extension methods.
/// </summary>
public static class PlayerQuestExtensions
{
    /// <summary>
    /// Gets the state of the quest.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="group">The group of the quest.</param>
    /// <param name="number">The number of the quest.</param>
    /// <returns>The quest state, if found; Otherwise, <c>null</c>.</returns>
    public static CharacterQuestState? GetQuestState(this Player player, short group, short number)
    {
        return player.SelectedCharacter?.QuestStates.FirstOrDefault(state => state.Group == group && (state.ActiveQuest?.Number == number || state.ActiveQuest?.StartingNumber == number));
    }

    /// <summary>
    /// Gets the state of the quest of a group.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="group">The group of the quest.</param>
    /// <returns>The quest state, if found; Otherwise, <c>null</c>.</returns>
    public static CharacterQuestState? GetQuestState(this Player player, short group)
    {
        return player.SelectedCharacter?.QuestStates.FirstOrDefault(state => state.Group == group);
    }

    /// <summary>
    /// Gets the quest definition for the specified group and number depending on the players character class.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="group">The group.</param>
    /// <param name="number">The number.</param>
    /// <returns>The quest definition for the specified group and number depending on the players character class.</returns>
    public static QuestDefinition? GetQuest(this Player player, short group, short number)
    {
        var possibleQuestsOfGroup = player.OpenedNpc?.Definition.Quests
                .Where(q => q.Group == group && q.IsOfferedTo(player))
                .Where(q => q.QualifiedCharacter is null || Equals(q.QualifiedCharacter, player.SelectedCharacter?.CharacterClass))
                .Where(q => !q.EvolvesIntoInactiveClass(player))
                .Where(q => !q.IsOfAnEvolutionAlreadyHad(player))
                .OrderBy(q => q.Number);

        return possibleQuestsOfGroup?.FirstOrDefault(q => q.StartingNumber == number || q.Number == number);
    }

    /// <summary>
    /// Gets the available quests of the currently opened NPC depending on the players character class.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The available quests of the currently opened NPC depending on the players character class.</returns>
    public static IEnumerable<QuestDefinition> GetAvailableQuestsOfOpenedNpc(this Player player)
    {
        return player.GetQuestsOfOpenedNpcAtAnyLevel()
            .Where(q => q.IsInLevelRangeOf(player) || q.IsInProgressFor(player));
    }

    /// <summary>
    /// Gets the quests of the currently opened NPC depending on the players character class, including the quests
    /// which the player can't start yet or anymore because of its level.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The quests of the currently opened NPC depending on the players character class.</returns>
    public static IEnumerable<QuestDefinition> GetQuestsOfOpenedNpcAtAnyLevel(this Player player)
    {
        return player.OpenedNpc?.Definition.Quests
                   .Where(q => q.IsOfferedTo(player))
                   .Where(q => q.QualifiedCharacter is null
                               || Equals(q.QualifiedCharacter, player.SelectedCharacter?.CharacterClass))
                   .Where(q => !q.EvolvesIntoInactiveClass(player))
                   .Where(q => !q.IsOfAnEvolutionAlreadyHad(player))
               ?? Enumerable.Empty<QuestDefinition>();
    }

    /// <summary>
    /// Determines whether the quest is offered to the player: it's active and its rewards are available,
    /// or the player is doing it already. A quest which was deactivated after it was started can still be completed.
    /// </summary>
    /// <param name="quest">The quest.</param>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if the quest is offered to the player; Otherwise, <c>false</c>.</returns>
    public static bool IsOfferedTo(this QuestDefinition quest, Player player)
    {
        return (quest.IsActive && quest.HasAvailableRewards())
               || quest.IsInProgressFor(player);
    }

    /// <summary>
    /// Determines whether the player is doing the quest already: it's the active quest of its group.
    /// </summary>
    /// <param name="quest">The quest.</param>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if the quest is the active quest of the player; Otherwise, <c>false</c>.</returns>
    public static bool IsInProgressFor(this QuestDefinition quest, Player player)
    {
        return Equals(player.GetQuestState(quest.Group)?.ActiveQuest, quest);
    }

    /// <summary>
    /// Determines whether the level of the player is in the level range of the quest, which is required to start it.
    /// A started quest stays available when the player leaves the range, e.g. by the experience of its monster kills,
    /// so that it can still be completed.
    /// </summary>
    /// <param name="quest">The quest.</param>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if the level of the player is in the level range of the quest; Otherwise, <c>false</c>.</returns>
    public static bool IsInLevelRangeOf(this QuestDefinition quest, Player player)
    {
        return quest.MinimumCharacterLevel <= player.Level
               && (quest.MaximumCharacterLevel == default || quest.MaximumCharacterLevel >= player.Level);
    }

    /// <summary>
    /// Determines whether the skills which the quest rewards are available (see <see cref="MasterSkillExtensions.IsAvailable"/>).
    /// </summary>
    /// <param name="quest">The quest.</param>
    /// <returns><c>true</c>, if the rewarded skills are available; Otherwise, <c>false</c>.</returns>
    public static bool HasAvailableRewards(this QuestDefinition quest)
    {
        return quest.Rewards.All(reward => reward.RewardType != QuestRewardType.Skill || reward.SkillReward?.IsAvailable() is not false);
    }

    /// <summary>
    /// Determines whether the quest belongs to a class evolution the character already has: its class is
    /// the last generation (no <see cref="CharacterClass.NextGenerationClass"/>), and the quest's group at the opened
    /// NPC evolves a class. A character which got its last class some other way (created so, or changed by a game
    /// master) would otherwise be offered the third class quests again (Evidence of Strength and on).
    /// </summary>
    /// <param name="quest">The quest.</param>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if the quest leads to an evolution the character already has; Otherwise, <c>false</c>.</returns>
    public static bool IsOfAnEvolutionAlreadyHad(this QuestDefinition quest, Player player)
    {
        if (player.SelectedCharacter?.CharacterClass is not { NextGenerationClass: null })
        {
            return false;
        }

        return player.OpenedNpc?.Definition.Quests
            .Where(q => q.Group == quest.Group)
            .Any(q => q.Rewards.Any(reward => reward.RewardType is QuestRewardType.CharacterEvolutionFirstToSecond or QuestRewardType.CharacterEvolutionSecondToThird)) is true;
    }

    /// <summary>
    /// Determines whether the quest rewards the player with an evolution into the next
    /// generation class, which is inactive (<see cref="CharacterClass.IsActive"/>).
    /// </summary>
    /// <param name="quest">The quest.</param>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if the quest evolves the character of the player into an inactive class; Otherwise, <c>false</c>.</returns>
    public static bool EvolvesIntoInactiveClass(this QuestDefinition quest, Player player)
    {
        return player.SelectedCharacter?.CharacterClass?.NextGenerationClass is { IsActive: false }
               && quest.Rewards.Any(reward => reward.RewardType is QuestRewardType.CharacterEvolutionFirstToSecond or QuestRewardType.CharacterEvolutionSecondToThird);
    }
}