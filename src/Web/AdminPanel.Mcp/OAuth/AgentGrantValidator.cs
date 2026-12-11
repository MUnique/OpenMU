// <copyright file="AgentGrantValidator.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using System.Globalization;
using System.Security.Claims;
using System.Threading;
using MUnique.OpenMU.Persistence.AdminAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

/// <summary>
/// Checks a grant of an agent against the current state of its user, at every token refresh and at every MCP request.
/// </summary>
public sealed class AgentGrantValidator
{
    private readonly IAdminUserRepository _users;
    private readonly AdminOAuthOptions _options;
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentGrantValidator"/> class.
    /// </summary>
    /// <param name="users">The repository of the admin users.</param>
    /// <param name="options">The OAuth settings.</param>
    /// <param name="time">The time provider.</param>
    public AgentGrantValidator(IAdminUserRepository users, AdminOAuthOptions options, TimeProvider time)
    {
        this._users = users;
        this._options = options;
        this._time = time;
    }

    /// <summary>
    /// Gets the remaining lifetime of a grant.
    /// </summary>
    /// <param name="principal">The principal of the grant.</param>
    /// <param name="utcNow">The current time.</param>
    /// <returns>The remaining lifetime, which is zero or negative when the grant expired.</returns>
    public static TimeSpan GetRemainingLifetime(ClaimsPrincipal principal, DateTimeOffset utcNow)
    {
        return long.TryParse(principal.GetClaim(AdminOAuthDefaults.GrantExpiresClaimType), NumberStyles.None, CultureInfo.InvariantCulture, out var expiresAt)
            ? DateTimeOffset.FromUnixTimeSeconds(expiresAt) - utcNow
            : TimeSpan.Zero;
    }

    /// <summary>
    /// Validates the grant and determines the current roles of the agent.
    /// </summary>
    /// <param name="principal">The principal of the grant.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The user and the roles of the agent, or <c>null</c> if the grant is expired, the user is
    /// deleted or disabled, changed the password, no longer meets the two-factor requirement or
    /// lost all roles of the grant.
    /// </returns>
    public async ValueTask<(AdminUser User, IReadOnlyList<string> Roles)?> ValidateAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (GetRemainingLifetime(principal, this._time.GetUtcNow()) <= TimeSpan.Zero
            || !Guid.TryParse(principal.GetClaim(Claims.Subject), out var userId))
        {
            return null;
        }

        var user = await this._users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null
            || user.IsDisabled
            || !string.Equals(user.SecurityStamp, principal.GetClaim(AdminOAuthDefaults.SecurityStampClaimType), StringComparison.Ordinal)
            || (this._options.RequireTwoFactor && !user.IsTwoFactorEnabled))
        {
            return null;
        }

        var roles = AgentGrant.GetAgentRoles(principal.GetClaim(AdminOAuthDefaults.GrantedRoleClaimType), user.Roles);
        return AgentGrant.AllowsMcpAccess(roles) ? (user, roles) : null;
    }
}
