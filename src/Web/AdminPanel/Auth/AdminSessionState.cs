// <copyright file="AdminSessionState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// The state of a session.
/// </summary>
/// <param name="RemainingSeconds">The seconds until the session ends, or zero if there is no session anymore.</param>
/// <param name="WarningSeconds">The seconds before the end at which the user is warned.</param>
public sealed record AdminSessionState(int RemainingSeconds, int WarningSeconds);
