// <copyright file="AdminOAuthOptions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

/// <summary>
/// Settings of the OAuth authorization server, which lets hosted AI agents connect to the
/// MCP endpoint on behalf of an admin panel user. They are bound from <c>AdminPanel:Mcp:OAuth</c>.
/// </summary>
public sealed class AdminOAuthOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether hosted agents can connect with OAuth. Defaults to off.
    /// </summary>
    /// <remarks>It requires the MCP endpoint to be enabled, too.</remarks>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets the host names of the agents which may connect, e.g. <c>claude.ai</c>.
    /// </summary>
    /// <remarks>
    /// An agent identifies itself with the https URL of its client metadata document. When its host
    /// isn't in this list, the request is refused before the user logs in. The list is empty by
    /// default, so no agent can connect until the server admin trusts it.
    /// </remarks>
    public List<string> TrustedClientHosts { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether only users with two-factor authentication can connect an agent.
    /// </summary>
    public bool RequireTwoFactor { get; set; } = true;

    /// <summary>
    /// Gets or sets the lifetime of an access token.
    /// </summary>
    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Gets or sets the lifetime of a refresh token. Each refresh issues a new one, so an agent which
    /// is used regularly stays connected.
    /// </summary>
    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(14);

    /// <summary>
    /// Gets or sets the maximum lifetime of a connection. After that, the user has to connect the agent again.
    /// </summary>
    public TimeSpan MaximumGrantLifetime { get; set; } = TimeSpan.FromDays(90);

    /// <summary>
    /// Determines whether the host of a client id is trusted.
    /// </summary>
    /// <param name="clientId">The client id, which is the URL of the client metadata document.</param>
    /// <returns><c>true</c>, if the client id is an https URL of a trusted host.</returns>
    public bool IsTrustedClient(string? clientId)
    {
        return Uri.TryCreate(clientId, UriKind.Absolute, out var uri)
               && uri.Scheme == Uri.UriSchemeHttps
               && uri.IsDefaultPort
               && string.IsNullOrEmpty(uri.UserInfo)
               && string.IsNullOrEmpty(uri.Fragment)
               && uri.AbsolutePath.Length > 1
               && this.TrustedClientHosts.Any(host => string.Equals(host.Trim(), uri.IdnHost, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Checks the settings.
    /// </summary>
    /// <exception cref="ArgumentException">If a setting is invalid.</exception>
    public void Validate()
    {
        if (this.AccessTokenLifetime <= TimeSpan.Zero
            || this.RefreshTokenLifetime <= TimeSpan.Zero
            || this.MaximumGrantLifetime <= TimeSpan.Zero)
        {
            throw new ArgumentException("The OAuth token lifetimes must be positive.");
        }
    }
}
