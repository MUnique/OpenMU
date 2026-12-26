// <copyright file="CharacterQuest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>A quest of the class of a character.</summary>
/// <param name="QuestId">The identifier of the quest.</param>
/// <param name="Name">The name of the quest.</param>
/// <param name="Group">The group of the quest. A character has one active and one last finished quest per group.</param>
/// <param name="Number">The number of the quest within its group.</param>
/// <param name="MinimumLevel">The minimum character level.</param>
/// <param name="EvolvesClass">Whether the quest evolves the class of the character in the game.</param>
/// <param name="State">The state of the quest.</param>
public sealed record CharacterQuest(Guid QuestId, string Name, short Group, short Number, int MinimumLevel, bool EvolvesClass, CharacterQuestStatus State);
