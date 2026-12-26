// <copyright file="AgentConnection.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// An AI agent which an admin user authorized through OAuth.
/// </summary>
/// <param name="Id">The identifier of the authorization.</param>
/// <param name="UserId">The identifier of the admin user who authorized the agent.</param>
/// <param name="ClientId">The client identifier of the agent.</param>
/// <param name="ClientName">The name of the agent.</param>
/// <param name="Role">The role which the user granted.</param>
/// <param name="AllowedToolGroups">The allowed MCP tools; empty for all tools of the role.</param>
/// <param name="CreatedAt">The time when the user authorized the agent.</param>
/// <param name="ExpiresAt">The time when the authorization ends at the latest.</param>
public sealed record AgentConnection(
    string Id,
    Guid UserId,
    string ClientId,
    string ClientName,
    string Role,
    string AllowedToolGroups,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ExpiresAt);
