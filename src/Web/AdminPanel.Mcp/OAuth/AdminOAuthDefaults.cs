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
    /// Gets the name of the authentication scheme which accepts the access tokens at the MCP endpoint.
    /// </summary>
    public static string AuthenticationScheme => "OpenMU.OAuth";

    /// <summary>
    /// Gets the scope which allows the access to the MCP endpoint.
    /// </summary>
    public static string McpScope => "mcp";

    /// <summary>
    /// Gets the audience of the access tokens.
    /// </summary>
    public static string Audience => "openmu-mcp";

    /// <summary>
    /// Gets the claim type of the role which the user granted to the agent.
    /// </summary>
    public static string GrantedRoleClaimType => "openmu:granted-role";

    /// <summary>
    /// Gets the claim type of the security stamp of the user, at the time of the grant.
    /// </summary>
    /// <remarks>
    /// When the user changes the password, the security stamp changes, too, which ends all connections.
    /// </remarks>
    public static string SecurityStampClaimType => "openmu:security-stamp";

    /// <summary>
    /// Gets the claim type of the end of the connection, as unix time in seconds.
    /// </summary>
    public static string GrantExpiresClaimType => "openmu:grant-expires";

    /// <summary>
    /// Gets the claim type of the display name of the agent.
    /// </summary>
    public static string ClientNameClaimType => "openmu:client-name";

    /// <summary>
    /// Gets the prefix of the client id claim of an agent connection, followed by the authorization id.
    /// </summary>
    public static string ClientIdPrefix => "oauth:";

    /// <summary>
    /// Gets the path of the MCP endpoint, relative to the base path of the admin panel.
    /// </summary>
    public static string McpPath => "mcp";

    /// <summary>
    /// Gets the path of the protected resource metadata of the MCP endpoint (RFC 9728).
    /// </summary>
    public static string ProtectedResourceMetadataPath => ".well-known/oauth-protected-resource";

    /// <summary>
    /// Gets the path of the token endpoint.
    /// </summary>
    public static string TokenEndpointPath => "connect/token";

    /// <summary>
    /// Gets the path of the revocation endpoint.
    /// </summary>
    public static string RevocationEndpointPath => "connect/revoke";

    /// <summary>
    /// Gets the name of the property of an authorization which holds the granted role.
    /// </summary>
    public static string RoleProperty => "openmu_role";

    /// <summary>
    /// Gets the name of the property of an authorization which holds the granted tool groups.
    /// </summary>
    public static string ToolGroupsProperty => "openmu_tool_groups";

    /// <summary>
    /// Gets the name of the property of an authorization which holds the end of the connection.
    /// </summary>
    public static string ExpiresAtProperty => "openmu_expires_at";

    /// <summary>
    /// Gets the name of the property of an authorization which holds the display name of the agent.
    /// </summary>
    public static string ClientNameProperty => "openmu_client_name";
}
