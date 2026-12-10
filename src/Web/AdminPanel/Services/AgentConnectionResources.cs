// <copyright file="AgentConnectionResources.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// The localized texts about the connections of hosted AI agents.
/// </summary>
public static class AgentConnectionResources
{
    /// <summary>Gets the title of the agent connections page.</summary>
    public static string Connections => Get("AgentConnections");

    /// <summary>Gets the description of the agent connections page.</summary>
    public static string ConnectionsDescription => Get("AgentConnectionsDescription");

    /// <summary>Gets the hint about agent connections on the account security page.</summary>
    public static string ConnectionsHint => Get("AgentConnectionsHint");

    /// <summary>Gets the text when no agent is connected.</summary>
    public static string NoConnections => Get("AgentNoConnections");

    /// <summary>Gets the column caption of the agent.</summary>
    public static string Client => Get("AgentClient");

    /// <summary>Gets the column caption of the user.</summary>
    public static string User => Get("AgentUser");

    /// <summary>Gets the column caption of the role.</summary>
    public static string Role => Get("AgentRole");

    /// <summary>Gets the column caption of the allowed tools.</summary>
    public static string ToolGroups => Get("AgentToolGroups");

    /// <summary>Gets the text when all tools of the role are allowed.</summary>
    public static string AllTools => Get("AgentAllTools");

    /// <summary>Gets the column caption of the connection date.</summary>
    public static string ConnectedAt => Get("AgentConnectedAt");

    /// <summary>Gets the column caption of the expiration date.</summary>
    public static string ExpiresAt => Get("AgentExpiresAt");

    /// <summary>Gets the caption of the revoke button.</summary>
    public static string Revoke => Get("AgentRevoke");

    /// <summary>Gets the question before a connection is revoked, with the agent name as argument.</summary>
    public static string RevokeQuestion => Get("AgentRevokeQuestion");

    /// <summary>Gets the message after a connection was revoked.</summary>
    public static string Revoked => Get("AgentRevoked");

    /// <summary>Gets the title of the consent page.</summary>
    public static string ConsentTitle => Get("AgentConsentTitle");

    /// <summary>Gets the question of the consent page, with the agent name as argument.</summary>
    public static string ConsentQuestion => Get("AgentConsentQuestion");

    /// <summary>Gets the caption of the client id.</summary>
    public static string ConsentClientId => Get("AgentConsentClientId");

    /// <summary>Gets the caption of the host to which the user is redirected.</summary>
    public static string ConsentRedirect => Get("AgentConsentRedirect");

    /// <summary>Gets the warning of the consent page.</summary>
    public static string ConsentWarning => Get("AgentConsentWarning");

    /// <summary>Gets the caption of the role selection.</summary>
    public static string ConsentRole => Get("AgentConsentRole");

    /// <summary>Gets the caption of the allow button.</summary>
    public static string ConsentAllow => Get("AgentConsentAllow");

    /// <summary>Gets the caption of the deny button.</summary>
    public static string ConsentDeny => Get("AgentConsentDeny");

    /// <summary>Gets the message when the consent request is invalid or expired.</summary>
    public static string ConsentInvalid => Get("AgentConsentInvalid");

    /// <summary>Gets the message when the user needs to set up two-factor authentication first.</summary>
    public static string ConsentTwoFactorRequired => Get("AgentConsentTwoFactorRequired");

    /// <summary>Gets the message when the user isn't stored, e.g. the bootstrap user.</summary>
    public static string ConsentNotAStoredUser => Get("AgentConsentNotAStoredUser");

    /// <summary>Gets the message when the user has no role which can be granted.</summary>
    public static string ConsentNoGrantableRole => Get("AgentConsentNoGrantableRole");

    private static string Get(string name) => Resources.ResourceManager.GetString(name, Resources.Culture) ?? name;
}
