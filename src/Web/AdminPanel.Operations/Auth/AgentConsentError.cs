// <copyright file="AgentConsentError.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// The reasons why an admin user can't authorize an AI agent.
/// </summary>
public enum AgentConsentError
{
    /// <summary>
    /// The user has no second factor, but it's required for authorizing agents.
    /// </summary>
    TwoFactorRequired,

    /// <summary>
    /// The user is a bootstrap user, which isn't stored and therefore can't own an authorization.
    /// </summary>
    NotAStoredUser,

    /// <summary>
    /// The user has no role which can be granted to an agent.
    /// </summary>
    NoGrantableRole,
}
