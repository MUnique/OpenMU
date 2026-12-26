// <copyright file="AgentAuthenticationHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;

/// <summary>
/// Authenticates hosted agents at the MCP endpoint by their OAuth access token.
/// </summary>
/// <remarks>
/// OpenIddict validates the token itself, and that its connection wasn't revoked.
/// On top of that, the user who connected the agent is checked at every request, so disabling
/// the user or removing a role takes effect immediately, and not only when the token expires.
/// </remarks>
public sealed class AgentAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private const string BearerPrefix = "Bearer ";

    private readonly AgentGrantValidator _validator;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentAuthenticationHandler"/> class.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The logger factory.</param>
    /// <param name="encoder">The URL encoder.</param>
    /// <param name="validator">The validator of the grants.</param>
    public AgentAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        AgentGrantValidator validator)
        : base(options, logger, encoder)
    {
        this._validator = validator;
    }

    /// <summary>
    /// Determines whether the bearer token is an access token, and not an API key.
    /// </summary>
    /// <param name="authorization">The value of the authorization header.</param>
    /// <returns><c>true</c>, if it's a bearer token which is not an API key.</returns>
    internal static bool IsAccessToken(string? authorization)
        => authorization is { Length: > 7 }
           && authorization.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase)
           && !authorization.AsSpan(BearerPrefix.Length).Trim().StartsWith(ApiKeyAuthenticationDefaults.KeyPrefix, StringComparison.Ordinal);

    /// <inheritdoc />
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!IsAccessToken(this.Request.Headers.Authorization.ToString()))
        {
            return AuthenticateResult.NoResult();
        }

        var result = await this.Context.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return result.None ? AuthenticateResult.NoResult() : AuthenticateResult.Fail("The access token is invalid.");
        }

        var principal = result.Principal;
        if (!principal.HasScope(AdminOAuthDefaults.McpScope)
            || principal.GetAuthorizationId() is not { } authorizationId
            || await this._validator.ValidateAsync(principal, this.Context.RequestAborted).ConfigureAwait(false) is not { } grant)
        {
            this.Logger.LogInformation("Refused an agent request because its connection has ended.");
            return AuthenticateResult.Fail("The connection of the agent has ended.");
        }

        var clientName = principal.GetClaim(AdminOAuthDefaults.ClientNameClaimType) ?? principal.GetClaim(OpenIddictConstants.Claims.ClientId) ?? "Agent";
        var name = AgentGrant.GetConnectionName(clientName, grant.User.LoginName);
        var claims = new List<Claim>
        {
            new(ApiKeyAuthenticationDefaults.ClientIdClaimType, AdminOAuthDefaults.ClientIdPrefix + authorizationId),
            new(ClaimTypes.Name, name),
            new(ApiKeyAuthenticationDefaults.ClientNameClaimType, name),
            new(AdminToolGroups.ClaimType, principal.GetClaim(AdminToolGroups.ClaimType) ?? string.Empty),
        };
        claims.AddRange(grant.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var identity = new ClaimsIdentity(claims, AdminOAuthDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), this.Scheme.Name));
    }

    /// <inheritdoc />
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        // Tells the agent where to find the authorization server (RFC 9728). It replaces the
        // challenge of the API key scheme, which is a bearer scheme, too.
        var metadataUri = AgentAuthorizationEndpoints.GetBaseUri(this.Request) + AdminOAuthDefaults.ProtectedResourceMetadataPath + "/" + AdminOAuthDefaults.McpPath;
        this.Response.StatusCode = StatusCodes.Status401Unauthorized;
        this.Response.Headers[HeaderNames.WWWAuthenticate] = $"Bearer resource_metadata=\"{metadataUri}\", scope=\"{AdminOAuthDefaults.McpScope}\"";
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        this.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
