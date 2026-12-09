// <copyright file="AdminOAuthDefaults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

/// <summary>
/// Constants of the OAuth authorization server for hosted agents.
/// </summary>
public static class AdminOAuthDefaults
{
    /// <summary>
    /// The name of the authentication scheme which accepts the access tokens at the MCP endpoint.
    /// </summary>
    public const string AuthenticationScheme = "OpenMU.OAuth";

    /// <summary>
    /// The scope which allows the access to the MCP endpoint.
    /// </summary>
    public const string McpScope = "mcp";

    /// <summary>
    /// The audience of the access tokens.
    /// </summary>
    public const string Audience = "openmu-mcp";

    /// <summary>
    /// The claim type of the role which the user granted to the agent.
    /// </summary>
    public const string GrantedRoleClaimType = "openmu:granted-role";

    /// <summary>
    /// The claim type of the security stamp of the user, at the time of the grant.
    /// </summary>
    /// <remarks>
    /// When the user changes the password, the security stamp changes, too, which ends all connections.
    /// </remarks>
    public const string SecurityStampClaimType = "openmu:security-stamp";

    /// <summary>
    /// The claim type of the end of the connection, as unix time in seconds.
    /// </summary>
    public const string GrantExpiresClaimType = "openmu:grant-expires";

    /// <summary>
    /// The claim type of the display name of the agent.
    /// </summary>
    public const string ClientNameClaimType = "openmu:client-name";

    /// <summary>
    /// The prefix of the client id claim of an agent connection, followed by the authorization id.
    /// </summary>
    public const string ClientIdPrefix = "oauth:";

    /// <summary>
    /// The path of the MCP endpoint, relative to the base path of the admin panel.
    /// </summary>
    public const string McpPath = "mcp";

    /// <summary>
    /// The path of the protected resource metadata of the MCP endpoint (RFC 9728).
    /// </summary>
    public const string ProtectedResourceMetadataPath = ".well-known/oauth-protected-resource";

    /// <summary>
    /// The path of the token endpoint.
    /// </summary>
    public const string TokenEndpointPath = "connect/token";

    /// <summary>
    /// The path of the revocation endpoint.
    /// </summary>
    public const string RevocationEndpointPath = "connect/revoke";

    /// <summary>
    /// The name of the property of an authorization which holds the granted role.
    /// </summary>
    public const string RoleProperty = "openmu_role";

    /// <summary>
    /// The name of the property of an authorization which holds the granted tool groups.
    /// </summary>
    public const string ToolGroupsProperty = "openmu_tool_groups";

    /// <summary>
    /// The name of the property of an authorization which holds the end of the connection.
    /// </summary>
    public const string ExpiresAtProperty = "openmu_expires_at";

    /// <summary>
    /// The name of the property of an authorization which holds the display name of the agent.
    /// </summary>
    public const string ClientNameProperty = "openmu_client_name";
}
