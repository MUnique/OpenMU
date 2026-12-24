// <copyright file="AccountPresence.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>Describes who currently owns the state of an account: a game server, or the saved data.</summary>
public enum AccountPresence
{
    /// <summary>No game server holds the account, so its saved data can be edited.</summary>
    Offline,

    /// <summary>A player is logged in; the game server overwrites edits of the saved data.</summary>
    Online,

    /// <summary>
    /// A character of the account is offline leveling. The login server doesn't know the account as online,
    /// but a game server still holds its state and overwrites edits of the saved data.
    /// </summary>
    OfflineLeveling,

    /// <summary>The account is reserved by another edit, or its state could not be determined.</summary>
    Unavailable,
}
