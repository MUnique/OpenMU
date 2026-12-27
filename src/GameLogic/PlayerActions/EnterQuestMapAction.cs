// <copyright file="EnterQuestMapAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

using MUnique.OpenMU.GameLogic.PlayerActions.Quests;

/// <summary>
/// Action to enter maps which are only available for players with a specific quest,
/// through the NPCs of the <see cref="QuestMapEntranceConfiguration"/>.
/// </summary>
public class EnterQuestMapAction
{
    /// <summary>
    /// Tries to enter the quest map of the currently opened NPC.
    /// </summary>
    /// <param name="player">The player.</param>
    public async ValueTask TryEnterQuestMapAsync(Player player)
    {
        var openedNpcNumber = player.OpenedNpc?.Definition?.Number;
        var entrance = openedNpcNumber is null
            ? null
            : QuestMapEntranceFeaturePlugIn.GetActiveConfiguration(player.GameContext).Entrances.FirstOrDefault(e => e.NpcNumber == openedNpcNumber);
        if (entrance is null)
        {
            player.Logger.LogWarning("The opened NPC {NpcNumber} has no entrance to a quest map.", openedNpcNumber);
            return;
        }

        var activeQuestNumber = player.GetQuestState(entrance.QuestGroup)?.ActiveQuest?.Number;
        if (activeQuestNumber is null)
        {
            player.Logger.LogWarning("No quest is active.");
            return;
        }

        if (!entrance.QuestNumbers.Contains(activeQuestNumber.Value))
        {
            player.Logger.LogWarning($"Quest {activeQuestNumber} does not qualify to enter the map.");
            return;
        }

        var targetMap = player.GameContext.Configuration.Maps.FirstOrDefault(m => m.Number == entrance.MapNumber);
        if (targetMap is null)
        {
            player.Logger.LogError($"Map {entrance.MapNumber} wasn't found in the game configuration.");
            return;
        }

        // The map instance may still exist, after the map got deactivated.
        if (!targetMap.IsActive)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.MapIsNotActive)).ConfigureAwait(false);
            return;
        }

        var targetGate = targetMap.ExitGates.FirstOrDefault();
        if (targetGate is null)
        {
            player.Logger.LogError("Map {targetMap} has no exit gate", targetMap.Name.ValueInNeutralLanguage);
            return;
        }

        if (entrance.Price > 0 && !player.TryRemoveMoney(entrance.Price))
        {
            player.Logger.LogError($"Not enough money to enter the map.");
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.NotEnoughMoneyToEnter), targetMap.Name.GetTranslation(player.Culture)).ConfigureAwait(false);
            return;
        }

        var partyPlayers = player.Party?.PartyList.Where(p => p.IsInRange(player.Position, entrance.PartyRange)).OfType<Player>().ToList();
        if (partyPlayers is null)
        {
            await player.WarpToAsync(targetGate).ConfigureAwait(false);
            return;
        }

        foreach (var partyPlayer in partyPlayers)
        {
            await partyPlayer.WarpToAsync(targetGate).ConfigureAwait(false);
        }
    }
}