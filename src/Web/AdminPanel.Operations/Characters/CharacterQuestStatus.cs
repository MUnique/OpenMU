// <copyright file="CharacterQuestStatus.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>The state of a quest of a character.</summary>
public enum CharacterQuestStatus
{
    /// <summary>The quest is neither active nor the last finished one of its group.</summary>
    None,

    /// <summary>The quest is active.</summary>
    Active,

    /// <summary>The quest is the last finished one of its group.</summary>
    Finished,
}
