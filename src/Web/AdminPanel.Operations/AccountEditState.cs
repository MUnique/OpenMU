// <copyright file="AccountEditState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>The state of an account when an editor of its saved data is opened.</summary>
/// <param name="LoginName">The login name.</param>
/// <param name="Presence">Who currently holds the state of the account.</param>
/// <param name="ServerId">The game server which holds the account, if known.</param>
/// <param name="Version">The fingerprint of the saved data, which is passed when saving.</param>
public sealed record AccountEditState(string LoginName, AccountPresence Presence, int? ServerId, string Version);
