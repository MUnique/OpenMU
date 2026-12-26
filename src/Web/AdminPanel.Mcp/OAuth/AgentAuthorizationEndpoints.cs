// <copyright file="AgentAuthorizationEndpoints.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

/// <summary>
/// The authorization and token endpoints, which OpenIddict passes through after it validated the request.
/// </summary>
internal static class AgentAuthorizationEndpoints
{
    /// <summary>
    /// The lifetime of a consent request. The user has to decide within this time.
    /// </summary>
    internal static readonly TimeSpan ConsentRequestLifetime = TimeSpan.FromMinutes(10);

    private static readonly HashSet<string> ConsentFields = new(StringComparer.Ordinal)
    {
        AgentConsentRequest.DecisionField,
        AgentConsentRequest.RoleField,
        AgentConsentRequest.ToolGroupsField,
        "__RequestVerificationToken",
    };

    /// <summary>
    /// Gets the base URI of the admin panel, with a trailing slash.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The base URI.</returns>
    internal static string GetBaseUri(HttpRequest request) => $"{request.Scheme}://{request.Host}{request.PathBase}/";

    /// <summary>
    /// Gets the URI of the MCP endpoint, which is the resource which the agents access.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The URI of the MCP endpoint.</returns>
    internal static string GetResourceUri(HttpRequest request) => GetBaseUri(request) + AdminOAuthDefaults.McpPath;

    /// <summary>
    /// Handles an authorization request, which comes from the agent (GET) or from the consent page (POST).
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <returns>The result.</returns>
    internal static async Task<IResult> AuthorizeAsync(HttpContext context)
    {
        var request = context.GetOpenIddictServerRequest()
                      ?? throw new InvalidOperationException("The OpenIddict server request can't be retrieved.");
        var services = context.RequestServices;
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AgentAuthorizationEndpoints));
        var isPost = HttpMethods.IsPost(context.Request.Method);

        if (!HasValidResource(request, context.Request))
        {
            return Forbid(Errors.InvalidTarget, "The requested resource is not the MCP endpoint of this server.");
        }

        var authentication = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        if (!authentication.Succeeded || !Guid.TryParse(authentication.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            if (isPost || request.HasPromptValue(PromptValues.None))
            {
                return Forbid(Errors.LoginRequired, "The user is not logged in.");
            }

            // The login page only accepts return urls relative to the base path.
            var returnUrl = AgentConsentRequest.AuthorizationEndpointPath + context.Request.QueryString;
            return Results.Redirect($"{context.Request.PathBase}/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        }

        // The bootstrap user isn't stored, so it can't connect agents.
        var user = await FindSignedInUserAsync(authentication.Principal, userId, services, context.RequestAborted).ConfigureAwait(false);
        var options = services.GetRequiredService<AdminOAuthOptions>();
        var applicationManager = services.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await applicationManager.FindByClientIdAsync(request.ClientId!, context.RequestAborted).ConfigureAwait(false)
                          ?? throw new InvalidOperationException("The application of the agent doesn't exist.");
        var clientName = await applicationManager.GetDisplayNameAsync(application, context.RequestAborted).ConfigureAwait(false) ?? request.ClientId!;
        var grantableRoles = AgentGrant.GetGrantableRoles(user?.Roles);
        AgentConsentError? error = user switch
        {
            null => AgentConsentError.NotAStoredUser,
            { } when options.RequireTwoFactor && !user.IsTwoFactorEnabled => AgentConsentError.TwoFactorRequired,
            { } when grantableRoles.Count == 0 => AgentConsentError.NoGrantableRole,
            _ => null,
        };

        if (!isPost)
        {
            var consentRequest = new AgentConsentRequest(
                userId,
                request.ClientId!,
                clientName,
                request.RedirectUri!,
                grantableRoles,
                context.Request.Query
                    .Where(p => p.Value.Count == 1 && !ConsentFields.Contains(p.Key))
                    .Select(p => new KeyValuePair<string, string>(p.Key, p.Value[0]!))
                    .ToList(),
                error);
            var protector = services.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector(AgentConsentRequest.ProtectorPurpose)
                .ToTimeLimitedDataProtector();
            var token = protector.Protect(JsonSerializer.Serialize(consentRequest), ConsentRequestLifetime);
            return Results.Redirect($"{context.Request.PathBase}/{AgentConsentRequest.ConsentPagePath}?request={Uri.EscapeDataString(token)}");
        }

        try
        {
            await services.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context).ConfigureAwait(false);
        }
        catch (AntiforgeryValidationException ex)
        {
            logger.LogWarning(ex, "Refused an agent authorization because of an invalid antiforgery token.");
            return Results.BadRequest();
        }

        var decision = (string?)request.GetParameter(AgentConsentRequest.DecisionField);
        if (decision != AgentConsentRequest.AllowDecision || error is not null || user is null)
        {
            return Forbid(Errors.AccessDenied, "The user denied the authorization.");
        }

        var role = (string?)request.GetParameter(AgentConsentRequest.RoleField);
        var toolGroups = ((string?)request.GetParameter(AgentConsentRequest.ToolGroupsField))?.Trim() ?? string.Empty;
        if (role is null || !grantableRoles.Contains(role, StringComparer.Ordinal) || !AdminToolGroups.IsValid(toolGroups))
        {
            return Forbid(Errors.InvalidRequest, "The selected role or tool groups are invalid.");
        }

        var time = services.GetRequiredService<TimeProvider>();
        var now = time.GetUtcNow();
        var expiresAt = now + options.MaximumGrantLifetime;
        var identity = CreateIdentity(user, role, toolGroups, clientName, expiresAt);

        // A refresh token is only issued with the offline access scope. The agent gets it even if it
        // didn't ask for it, so it stays connected for the lifetime of the grant.
        identity.SetScopes(AdminOAuthDefaults.McpScope, Scopes.OfflineAccess);
        identity.SetAudiences(AdminOAuthDefaults.Audience);

        var authorizationManager = services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = await applicationManager.GetIdAsync(application, context.RequestAborted).ConfigureAwait(false),
            CreationDate = now,
            Status = Statuses.Valid,
            Subject = user.Id.ToString(),
            Type = AuthorizationTypes.Permanent,
        };
        descriptor.Scopes.Add(AdminOAuthDefaults.McpScope);
        descriptor.Scopes.Add(Scopes.OfflineAccess);
        descriptor.Properties[AdminOAuthDefaults.RoleProperty] = JsonSerializer.SerializeToElement(role);
        descriptor.Properties[AdminOAuthDefaults.ToolGroupsProperty] = JsonSerializer.SerializeToElement(toolGroups);
        descriptor.Properties[AdminOAuthDefaults.ClientNameProperty] = JsonSerializer.SerializeToElement(clientName);
        descriptor.Properties[AdminOAuthDefaults.ExpiresAtProperty] = JsonSerializer.SerializeToElement(expiresAt);
        var authorization = await authorizationManager.CreateAsync(descriptor, context.RequestAborted).ConfigureAwait(false);
        identity.SetAuthorizationId(await authorizationManager.GetIdAsync(authorization, context.RequestAborted).ConfigureAwait(false));
        SetLifetimesAndDestinations(identity, options, expiresAt - now);

        logger.LogInformation(
            "The admin user {LoginName} connected the agent {ClientId} with the role {Role}.",
            user.LoginName,
            request.ClientId,
            role);
        return Results.SignIn(new ClaimsPrincipal(identity), properties: null, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    /// <summary>
    /// Handles a token request, which redeems an authorization code or a refresh token.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <returns>The result.</returns>
    internal static async Task<IResult> ExchangeAsync(HttpContext context)
    {
        var request = context.GetOpenIddictServerRequest()
                      ?? throw new InvalidOperationException("The OpenIddict server request can't be retrieved.");
        if (!request.IsAuthorizationCodeGrantType() && !request.IsRefreshTokenGrantType())
        {
            return Forbid(Errors.UnsupportedGrantType, "The grant type is not supported.");
        }

        if (!HasValidResource(request, context.Request))
        {
            return Forbid(Errors.InvalidTarget, "The requested resource is not the MCP endpoint of this server.");
        }

        var result = await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme).ConfigureAwait(false);
        if (result.Principal is not { } principal)
        {
            return Forbid(Errors.InvalidGrant, "The grant is invalid.");
        }

        var services = context.RequestServices;
        var validator = services.GetRequiredService<AgentGrantValidator>();
        if (await validator.ValidateAsync(principal, context.RequestAborted).ConfigureAwait(false) is null)
        {
            return Forbid(Errors.InvalidGrant, "The connection of the agent has ended. Please connect it again.");
        }

        var identity = new ClaimsIdentity(principal.Claims, TokenValidationParameters.DefaultAuthenticationType, Claims.Name, Claims.Role);
        var remaining = AgentGrantValidator.GetRemainingLifetime(principal, services.GetRequiredService<TimeProvider>().GetUtcNow());
        SetLifetimesAndDestinations(identity, services.GetRequiredService<AdminOAuthOptions>(), remaining);
        return Results.SignIn(new ClaimsPrincipal(identity), properties: null, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    /// <summary>
    /// Writes the protected resource metadata of the MCP endpoint (RFC 9728), which tells agents where to get an authorization.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <returns>The result.</returns>
    internal static IResult GetProtectedResourceMetadata(HttpContext context)
    {
        var baseUri = GetBaseUri(context.Request);
        return Results.Json(new Dictionary<string, object>
        {
            ["resource"] = GetResourceUri(context.Request),
            ["authorization_servers"] = new[] { baseUri },
            ["scopes_supported"] = new[] { AdminOAuthDefaults.McpScope },
            ["bearer_methods_supported"] = new[] { "header" },
            ["resource_name"] = "OpenMU Admin Panel",
        });
    }

    private static ClaimsIdentity CreateIdentity(AdminUser user, string role, string toolGroups, string clientName, DateTimeOffset expiresAt)
    {
        var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType, Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, user.Id.ToString())
            .SetClaim(Claims.Name, user.LoginName)
            .SetClaim(AdminOAuthDefaults.GrantedRoleClaimType, role)
            .SetClaim(AdminToolGroups.ClaimType, toolGroups)
            .SetClaim(AdminOAuthDefaults.ClientNameClaimType, clientName)
            .SetClaim(AdminOAuthDefaults.SecurityStampClaimType, user.SecurityStamp)
            .SetClaim(AdminOAuthDefaults.GrantExpiresClaimType, expiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        return identity;
    }

    private static void SetLifetimesAndDestinations(ClaimsIdentity identity, AdminOAuthOptions options, TimeSpan remaining)
    {
        // No token outlives the connection.
        identity.SetAccessTokenLifetime(remaining < options.AccessTokenLifetime ? remaining : options.AccessTokenLifetime);
        identity.SetRefreshTokenLifetime(remaining < options.RefreshTokenLifetime ? remaining : options.RefreshTokenLifetime);
        identity.SetDestinations(static _ => [Destinations.AccessToken]);
    }

    private static bool HasValidResource(OpenIddictRequest request, HttpRequest httpRequest)
    {
        var expected = GetResourceUri(httpRequest);
        return request.GetResources().All(resource => string.Equals(resource.TrimEnd('/'), expected, StringComparison.OrdinalIgnoreCase));
    }

    private static async ValueTask<AdminUser?> FindSignedInUserAsync(ClaimsPrincipal principal, Guid userId, IServiceProvider services, CancellationToken cancellationToken)
    {
        // The cookie of the panel holds the security stamp in a claim of the same type.
        var user = await services.GetRequiredService<IAdminUserRepository>().GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        var isValid = user is { IsDisabled: false }
                      && string.Equals(user.SecurityStamp, principal.FindFirstValue(AdminOAuthDefaults.SecurityStampClaimType), StringComparison.Ordinal);
        return isValid ? user : null;
    }

    private static IResult Forbid(string error, string description)
    {
        var properties = new AuthenticationProperties(new Dictionary<string, string?>
        {
            [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
        });
        return Results.Forbid(properties, [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
    }
}
