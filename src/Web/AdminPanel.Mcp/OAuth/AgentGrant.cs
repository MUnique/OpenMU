// <copyright file="AgentGrant.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>
/// The rules about what a user can grant to an agent, and what the agent can do with it.
/// </summary>
public static class AgentGrant
{
    private static readonly string[] McpRoles = [AdminRoles.Viewer, AdminRoles.Operator, AdminRoles.Administrator, AdminRoles.CashShop];

    /// <summary>
    /// Gets the roles which a user can grant to an agent: the roles of the MCP endpoint which the user has.
    /// </summary>
    /// <param name="userRoles">The assigned roles of the user, as comma separated list.</param>
    /// <returns>The grantable roles, from the lowest to the highest.</returns>
    public static IReadOnlyList<string> GetGrantableRoles(string? userRoles)
    {
        var effectiveRoles = GetEffectiveRoles(userRoles);
        return McpRoles.Where(effectiveRoles.Contains).ToList();
    }

    /// <summary>
    /// Gets the roles of an agent: the effective roles of the granted role, capped at the current roles of the user.
    /// </summary>
    /// <param name="grantedRole">The role which the user granted to the agent.</param>
    /// <param name="userRoles">The current assigned roles of the user, as comma separated list.</param>
    /// <returns>The roles of the agent. It's empty, if the user lost all roles of the grant.</returns>
    public static IReadOnlyList<string> GetAgentRoles(string? grantedRole, string? userRoles)
    {
        if (string.IsNullOrEmpty(grantedRole) || !McpRoles.Contains(grantedRole, StringComparer.Ordinal))
        {
            return [];
        }

        var userEffectiveRoles = GetEffectiveRoles(userRoles);
        return AdminRoles.GetEffectiveRoles(grantedRole).Where(userEffectiveRoles.Contains).Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Determines whether the roles allow the access to the MCP endpoint.
    /// </summary>
    /// <param name="roles">The roles.</param>
    /// <returns><c>true</c>, if the roles allow the access.</returns>
    public static bool AllowsMcpAccess(IReadOnlyList<string> roles)
        => roles.Contains(AdminRoles.Viewer, StringComparer.Ordinal) || roles.Contains(AdminRoles.CashShop, StringComparer.Ordinal);

    /// <summary>
    /// Gets the name of an agent connection, as it appears in the audit history.
    /// </summary>
    /// <param name="clientName">The name of the agent.</param>
    /// <param name="loginName">The login name of the user.</param>
    /// <returns>The name, which includes the user.</returns>
    public static string GetConnectionName(string clientName, string loginName) => $"{clientName} ({loginName})";

    private static HashSet<string> GetEffectiveRoles(string? assignedRoles)
        => (assignedRoles ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(AdminRoles.GetEffectiveRoles)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
