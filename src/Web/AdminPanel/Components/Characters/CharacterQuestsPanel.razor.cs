// <copyright file="CharacterQuestsPanel.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Changes the state of quests and the class of a character.
/// </summary>
public partial class CharacterQuestsPanel : CharacterPanel
{
    private static readonly CharacterQuestStatus[] States = [CharacterQuestStatus.Active, CharacterQuestStatus.Finished, CharacterQuestStatus.None];

    [Inject]
    private CharacterTaskOperations Tasks { get; set; } = null!;

    private static string GetCaption(CharacterQuestStatus state) => state switch
    {
        CharacterQuestStatus.Active => Resources.Active,
        CharacterQuestStatus.Finished => Resources.QuestFinished,
        _ => Resources.QuestNotActive,
    };

    private static string GetActionCaption(CharacterQuestStatus state) => state switch
    {
        CharacterQuestStatus.Active => Resources.StartQuest,
        CharacterQuestStatus.Finished => Resources.FinishQuest,
        _ => Resources.ResetQuestGroup,
    };

    private static string GetCssClass(CharacterQuestStatus state) => state switch
    {
        CharacterQuestStatus.Active => "text-bg-primary",
        CharacterQuestStatus.Finished => "text-bg-success",
        _ => "text-bg-secondary",
    };

    private Task SetAsync(CharacterQuest quest, CharacterQuestStatus state)
        => this.RunAsync($"{quest.Name}: {GetActionCaption(state)}", (apply, token) => this.Tasks.SetQuestStateAsync(this.Character.Name, quest.QuestId, state, apply, token, default));

    private Task EvolveAsync()
        => this.RunAsync(string.Format(Resources.EvolveClassTo, this.Character.NextClass), (apply, token) => this.Tasks.EvolveClassAsync(this.Character.Name, apply, token, default));
}
