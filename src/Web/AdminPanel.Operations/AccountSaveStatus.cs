// <copyright file="AccountSaveStatus.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>The outcome of saving an edited account.</summary>
public enum AccountSaveStatus
{
    /// <summary>The changes were saved.</summary>
    Saved,

    /// <summary>The editor has no pending changes.</summary>
    NoChanges,

    /// <summary>The saved data changed since the editor was opened, so nothing was saved.</summary>
    ChangedMeanwhile,
}
