// <copyright file="AdminOAuthExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// Registers and maps the OAuth authorization server, which lets hosted agents connect to the MCP endpoint.
/// </summary>
internal static class AdminOAuthExtensions
{
    /// <summary>
    /// The paths of the OAuth endpoints, relative to the base path.
    /// </summary>
    internal static readonly string[] EndpointPaths =
    [
        "/connect",
        "/" + AdminOAuthDefaults.ProtectedResourceMetadataPath,
        "/.well-known/openid-configuration",
        "/.well-known/oauth-authorization-server",
    ];

    /// <summary>
    /// Adds the OAuth authorization server.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="options">The OAuth settings.</param>
    internal static void AddAdminOAuth(this IServiceCollection services, AdminOAuthOptions options)
    {
        options.Validate();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(options);
        services.AddSingleton<ClientMetadataResolver>();
        services.AddSingleton<AgentGrantValidator>();
        services.AddSingleton<IAgentConnectionService, AgentConnectionService>();
        services.AddHostedService<AgentConnectionPruning>();
        services.AddHttpClient(ClientMetadataResolver.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(ClientMetadataResolver.CreateHttpHandler);

        services.AddOpenIddict()
            .AddServer(server =>
            {
                server.SetAuthorizationEndpointUris(AgentConsentRequest.AuthorizationEndpointPath)
                    .SetTokenEndpointUris(AdminOAuthDefaults.TokenEndpointPath)
                    .SetRevocationEndpointUris(AdminOAuthDefaults.RevocationEndpointPath)
                    .SetConfigurationEndpointUris(".well-known/openid-configuration", ".well-known/oauth-authorization-server");
                server.AllowAuthorizationCodeFlow()
                    .AllowRefreshTokenFlow()
                    .RequireProofKeyForCodeExchange();

                // OAuth 2.1 only allows the S256 method of PKCE.
                server.Configure(settings => settings.CodeChallengeMethods.Remove(OpenIddict.Abstractions.OpenIddictConstants.CodeChallengeMethods.Plain));
                server.RegisterScopes(AdminOAuthDefaults.McpScope, OpenIddict.Abstractions.OpenIddictConstants.Scopes.OfflineAccess);
                server.SetAccessTokenLifetime(options.AccessTokenLifetime)
                    .SetRefreshTokenLifetime(options.RefreshTokenLifetime);

                // The resource is the MCP endpoint, which depends on the host name of the request.
                // It's validated by the passthrough endpoints.
                server.DisableResourceValidation()
                    .IgnoreResourcePermissions();

                // The tokens are protected with the data protection key ring of the admin panel, which
                // is persisted and shared by the admin panel instances, so they stay valid after a restart.
                // No identity token or JWT is issued, so the signing and encryption keys aren't used.
                server.UseDataProtection();
                server.AddEphemeralEncryptionKey()
                    .AddEphemeralSigningKey();

                // The transport security is checked by the MCP protection, which also allows local requests over HTTP.
                server.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough()
                    .DisableTransportSecurityRequirement();

                server.AddEventHandler(ClientMetadataHandlers.ResolveForAuthorizationRequest.Descriptor)
                    .AddEventHandler(ClientMetadataHandlers.RequireTrustedClientForTokenRequest.Descriptor)
                    .AddEventHandler(ClientMetadataHandlers.AttachClientMetadataDocumentSupport.Descriptor);
            })
            .AddValidation(validation =>
            {
                validation.UseLocalServer();
                validation.UseDataProtection();
                validation.UseAspNetCore();
                validation.AddAudiences(AdminOAuthDefaults.Audience);
                validation.EnableAuthorizationEntryValidation();
                validation.EnableTokenEntryValidation();
            });

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, AgentAuthenticationHandler>(AdminOAuthDefaults.AuthenticationScheme, null);
    }

    /// <summary>
    /// Maps the endpoints of the OAuth authorization server.
    /// </summary>
    /// <param name="app">The application.</param>
    internal static void MapAdminOAuth(this WebApplication app)
    {
        app.MapMethods("/" + AgentConsentRequest.AuthorizationEndpointPath, [HttpMethods.Get, HttpMethods.Post], (Delegate)AgentAuthorizationEndpoints.AuthorizeAsync)
            .ExcludeFromDescription();
        app.MapPost("/" + AdminOAuthDefaults.TokenEndpointPath, (Delegate)AgentAuthorizationEndpoints.ExchangeAsync)
            .ExcludeFromDescription();
        app.MapGet("/" + AdminOAuthDefaults.ProtectedResourceMetadataPath, AgentAuthorizationEndpoints.GetProtectedResourceMetadata)
            .ExcludeFromDescription();
        app.MapGet("/" + AdminOAuthDefaults.ProtectedResourceMetadataPath + "/" + AdminOAuthDefaults.McpPath, AgentAuthorizationEndpoints.GetProtectedResourceMetadata)
            .ExcludeFromDescription();
    }
}
