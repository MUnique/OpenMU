// <copyright file="AgentOAuthPostgreSqlTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp.OAuth;

using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Mcp;
using MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Tests.AdminAuth;

/// <summary>
/// Connects a hosted agent with OAuth, the way an MCP client does it, against a real HTTP host
/// whose authorization server stores its data in PostgreSQL.
/// </summary>
/// <remarks>Run alone with OPENMU_TEST_MCP_POSTGRES pointing to an empty disposable PostgreSQL database.</remarks>
[TestFixture]
[Explicit("Requires an empty disposable PostgreSQL database and a separate test process.")]
[NonParallelizable]
public sealed class AgentOAuthPostgreSqlTests : IDisposable
{
    private const string ClientId = "https://agent.test/oauth/client.json";
    private const string RedirectUri = "https://agent.test/callback";
    private const string ClientName = "Test Agent";

    private static bool _isDatabaseInitialized;

    private WebApplication _app = null!;
    private HttpClient _http = null!;
    private AdminUser _alice = null!;

    /// <summary>Starts the admin host with OAuth and a migrated admin database.</summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        var connection = Environment.GetEnvironmentVariable("OPENMU_TEST_MCP_POSTGRES");
        Assert.That(connection, Is.Not.Null.And.Not.Empty, "Set OPENMU_TEST_MCP_POSTGRES to an empty disposable database.");
        InitializeDatabaseConnection(connection!);

        await using (var context = new AdminPanelContext())
        {
            await context.Database.MigrateAsync().ConfigureAwait(false);
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AdminPanel:Mcp:Enabled"] = "true",
            ["AdminPanel:Mcp:OAuth:Enabled"] = "true",
            ["AdminPanel:Mcp:OAuth:TrustedClientHosts:0"] = "agent.test",
            ["AdminPanel:Auth:DataProtectionKeyPath"] = Path.Combine(Path.GetTempPath(), "openmu-oauth-test-keys"),
        });
        builder.Services.AddSingleton(Mock.Of<IModalService>());
        builder.Services.AddSingleton(Mock.Of<IToastService>());
        builder.Services.AddSingleton(new SetupService(Mock.Of<IMigratableDatabaseContextProvider>(), new PlugInManager([], NullLoggerFactory.Instance, null, null)));
        builder.Services.AddAdminUserRepository();
        builder.Services.AddAdminPanelAuth(builder.Configuration);
        builder.Services.AddAntiforgery();
        builder.Services.AddAdminMcp(builder.Configuration);
        builder.Services.AddHttpClient(ClientMetadataResolver.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new ClientMetadataStub());
        this._app = builder.Build();
        this._app.UseRouting();
        this._app.UseAdminMcpProtection();
        this._app.UseAdminPanelAuth();
        this._app.UseAntiforgery();
        this._app.MapAdminMcp();
        this._app.MapGet("/test-antiforgery", (HttpContext http) => http.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(http).RequestToken);
        this._app.MapGet("/test-whoami", (HttpContext http) => new
        {
            name = http.User.Identity?.Name,
            client = http.User.FindFirstValue(ApiKeyAuthenticationDefaults.ClientIdClaimType),
            roles = http.User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray(),
        }).RequireAuthorization(AdminPolicies.McpAccess);

        var users = this._app.Services.GetRequiredService<IAdminUserRepository>();
        this._alice = new AdminUser
        {
            Id = Guid.NewGuid(),
            LoginName = "alice" + Guid.NewGuid().ToString("N")[..6],
            PasswordHash = "unused",
            SecurityStamp = Guid.NewGuid().ToString("N"),
            Roles = AdminRoles.Operator,
            IsTwoFactorEnabled = true,
        };
        this._alice.NormalizedLoginName = this._alice.LoginName.ToUpperInvariant();
        await users.AddAsync(this._alice).ConfigureAwait(false);
        this._app.MapTestSignIn("/test-cookie", this._alice);

        await this._app.StartAsync().ConfigureAwait(false);
        this._http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false, CookieContainer = new CookieContainer() })
        {
            BaseAddress = new Uri(this._app.Urls.Single()),
        };
    }

    /// <summary>Stops the host.</summary>
    [TearDown]
    public async Task TearDownAsync()
    {
        this.Dispose();
        if (this._app is { } app)
        {
            await app.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// An agent discovers the authorization server, the user logs in and allows it, and the agent
    /// uses the MCP endpoint with the identity of the user and the granted role, until the user revokes it.
    /// </summary>
    [Test]
    public async Task AgentConnectsUsesAndLosesAccessAsync()
    {
        // Discovery, as an MCP client does it.
        using var unauthorized = await this._http.PostAsJsonAsync("/mcp", new { }).ConfigureAwait(false);
        Assert.That(unauthorized.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        var challenge = unauthorized.Headers.WwwAuthenticate.Single().ToString();
        var metadataUri = challenge.Split('"')[1];
        Assert.That(challenge, Does.StartWith("Bearer resource_metadata="));
        var resourceMetadata = await this._http.GetFromJsonAsync<JsonObject>(metadataUri).ConfigureAwait(false);
        var resource = resourceMetadata!["resource"]!.GetValue<string>();
        Assert.That(resource, Is.EqualTo(this._http.BaseAddress + "mcp"));
        var issuer = resourceMetadata["authorization_servers"]![0]!.GetValue<string>();
        var serverMetadata = await this._http.GetFromJsonAsync<JsonObject>(issuer + ".well-known/oauth-authorization-server").ConfigureAwait(false);
        Assert.That(serverMetadata!["client_id_metadata_document_supported"]!.GetValue<bool>(), Is.True);
        Assert.That(serverMetadata["code_challenge_methods_supported"]!.AsArray().Select(m => m!.GetValue<string>()), Is.EqualTo(new[] { "S256" }));
        Assert.That(serverMetadata["issuer"]!.GetValue<string>(), Is.EqualTo(issuer));
        var authorizationEndpoint = serverMetadata["authorization_endpoint"]!.GetValue<string>();
        var tokenEndpoint = serverMetadata["token_endpoint"]!.GetValue<string>();

        // Not logged in yet: to the login page, which returns to the authorization request afterwards.
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var authorizeUri = authorizationEndpoint + "?" + string.Join('&', new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "mcp",
            ["state"] = "the-state",
            ["resource"] = resource,
            ["code_challenge"] = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = "S256",
        }.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
        using (var toLogin = await this._http.GetAsync(authorizeUri).ConfigureAwait(false))
        {
            Assert.That(toLogin.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(toLogin.Headers.Location!.OriginalString, Does.StartWith("/login?returnUrl=connect%2Fauthorize%3Fclient_id%3D"));
        }

        // Logged in: to the consent page, with a request which only this user can read.
        (await this._http.GetAsync("/test-cookie").ConfigureAwait(false)).Dispose();
        var consent = await this.GetConsentRequestAsync(authorizeUri).ConfigureAwait(false);
        Assert.That(consent.ClientName, Is.EqualTo(ClientName));
        Assert.That(consent.ClientHost, Is.EqualTo("agent.test"));
        Assert.That(consent.UserId, Is.EqualTo(this._alice.Id));
        Assert.That(consent.GrantableRoles, Is.EqualTo(new[] { AdminRoles.Viewer, AdminRoles.Operator }));
        Assert.That(consent.Error, Is.Null);

        // A role above the own role can't be granted.
        using (var tooHigh = await this.PostConsentAsync(consent, AgentConsentRequest.AllowDecision, AdminRoles.Administrator).ConfigureAwait(false))
        {
            Assert.That(tooHigh.Headers.Location!.Query, Does.Contain("error=invalid_request"));
        }

        var code = await this.AllowAsync(authorizeUri, AdminRoles.Viewer, "config_*").ConfigureAwait(false);
        var tokens = await this.RedeemAsync(tokenEndpoint, new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["code_verifier"] = verifier,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = ClientId,
            ["resource"] = resource,
        }).ConfigureAwait(false);
        Assert.That(tokens["expires_in"]!.GetValue<int>(), Is.InRange(3500, 3600));

        // The agent acts as the user, with the granted role only.
        var whoAmI = await this.WhoAmIAsync(tokens["access_token"]!.GetValue<string>()).ConfigureAwait(false);
        Assert.That(whoAmI!["name"]!.GetValue<string>(), Is.EqualTo($"{ClientName} ({this._alice.LoginName})"));
        Assert.That(whoAmI["client"]!.GetValue<string>(), Does.StartWith(AdminOAuthDefaults.ClientIdPrefix));
        Assert.That(whoAmI["roles"]!.AsArray().Select(r => r!.GetValue<string>()), Is.EqualTo(new[] { AdminRoles.Viewer }));

        // A refresh rotates the refresh token.
        var refreshed = await this.RedeemAsync(tokenEndpoint, new()
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = tokens["refresh_token"]!.GetValue<string>(),
            ["client_id"] = ClientId,
            ["resource"] = resource,
        }).ConfigureAwait(false);
        Assert.That(refreshed["refresh_token"]!.GetValue<string>(), Is.Not.EqualTo(tokens["refresh_token"]!.GetValue<string>()));
        var accessToken = refreshed["access_token"]!.GetValue<string>();
        Assert.That(await this.WhoAmIAsync(accessToken).ConfigureAwait(false), Is.Not.Null);

        // The connection is listed for the user, and revoking it stops the agent at once.
        var connections = this._app.Services.GetRequiredService<IAgentConnectionService>();
        var connection = (await connections.GetConnectionsAsync(this._alice.Id).ConfigureAwait(false)).Single();
        Assert.That(connection.ClientId, Is.EqualTo(ClientId));
        Assert.That(connection.Role, Is.EqualTo(AdminRoles.Viewer));
        Assert.That(connection.AllowedToolGroups, Is.EqualTo("config_*"));
        Assert.That(await connections.RevokeAsync(connection.Id, Guid.NewGuid()).ConfigureAwait(false), Is.False, "Only the own connections can be revoked.");
        Assert.That(await connections.RevokeAsync(connection.Id, this._alice.Id).ConfigureAwait(false), Is.True);
        Assert.That(await this.WhoAmIAsync(accessToken).ConfigureAwait(false), Is.Null);
        using (var refreshAfterRevoke = await this._http.PostAsync(tokenEndpoint, new FormUrlEncodedContent(new Dictionary<string, string>
               {
                   ["grant_type"] = "refresh_token",
                   ["refresh_token"] = refreshed["refresh_token"]!.GetValue<string>(),
                   ["client_id"] = ClientId,
               })).ConfigureAwait(false))
        {
            Assert.That(refreshAfterRevoke.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        // A new connection stops working as soon as the user is disabled.
        var secondVerifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var secondAuthorizeUri = authorizeUri.Replace(Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))), Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(secondVerifier))), StringComparison.Ordinal);
        var secondCode = await this.AllowAsync(secondAuthorizeUri, AdminRoles.Operator, string.Empty).ConfigureAwait(false);
        var secondTokens = await this.RedeemAsync(tokenEndpoint, new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = secondCode,
            ["code_verifier"] = secondVerifier,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = ClientId,
        }).ConfigureAwait(false);
        var secondAccessToken = secondTokens["access_token"]!.GetValue<string>();
        var roles = (await this.WhoAmIAsync(secondAccessToken).ConfigureAwait(false))!["roles"]!.AsArray().Select(r => r!.GetValue<string>());
        Assert.That(roles, Is.EquivalentTo(new[] { AdminRoles.Viewer, AdminRoles.Operator }));

        var users = this._app.Services.GetRequiredService<IAdminUserRepository>();
        var stored = (await users.GetByIdAsync(this._alice.Id).ConfigureAwait(false))!;
        stored.Roles = AdminRoles.Viewer;
        await users.UpdateAsync(stored).ConfigureAwait(false);
        roles = (await this.WhoAmIAsync(secondAccessToken).ConfigureAwait(false))!["roles"]!.AsArray().Select(r => r!.GetValue<string>());
        Assert.That(roles, Is.EqualTo(new[] { AdminRoles.Viewer }), "The roles are capped at the current roles of the user.");

        stored.IsDisabled = true;
        await users.UpdateAsync(stored).ConfigureAwait(false);
        Assert.That(await this.WhoAmIAsync(secondAccessToken).ConfigureAwait(false), Is.Null);
    }

    /// <summary>An agent of a host which the server admin doesn't trust is refused before the user logs in.</summary>
    [Test]
    public async Task UntrustedAgentIsRefusedAsync()
    {
        using var response = await this._http.GetAsync(
            "/connect/authorize?client_id=" + Uri.EscapeDataString("https://evil.test/client.json")
            + "&redirect_uri=" + Uri.EscapeDataString("https://evil.test/callback")
            + "&response_type=code&scope=mcp&code_challenge=" + Base64Url(SHA256.HashData([1])) + "&code_challenge_method=S256").ConfigureAwait(false);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest).Or.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(response.Headers.Location, Is.Null, "Neither the login page nor the agent is involved.");
        Assert.That(await response.Content.ReadAsStringAsync().ConfigureAwait(false), Does.Contain("invalid_client"));
    }

    /// <summary>Disposes the HTTP client owned by this fixture.</summary>
    public void Dispose()
    {
        this._http?.Dispose();
    }

    private static void InitializeDatabaseConnection(string connection)
    {
        // The connection configuration can only be initialized once per process.
        if (!_isDatabaseInitialized)
        {
            ConnectionConfigurator.Initialize(new PostgreSqlTestDatabaseSettings(connection));
            _isDatabaseInitialized = true;
        }
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private async Task<AgentConsentRequest> GetConsentRequestAsync(string authorizeUri)
    {
        using var toConsent = await this._http.GetAsync(authorizeUri).ConfigureAwait(false);
        Assert.That(toConsent.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        var location = toConsent.Headers.Location!.OriginalString;
        Assert.That(location, Does.StartWith("/" + AgentConsentRequest.ConsentPagePath + "?request="));
        var token = Uri.UnescapeDataString(location[(location.IndexOf('=') + 1)..]);
        var json = this._app.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(AgentConsentRequest.ProtectorPurpose)
            .ToTimeLimitedDataProtector()
            .Unprotect(token);
        return JsonSerializer.Deserialize<AgentConsentRequest>(json)!;
    }

    private async Task<HttpResponseMessage> PostConsentAsync(AgentConsentRequest consent, string decision, string role, string toolGroups = "")
    {
        var antiforgeryToken = await this._http.GetStringAsync("/test-antiforgery").ConfigureAwait(false);
        var fields = consent.Parameters.ToDictionary(p => p.Key, p => p.Value);
        fields[AgentConsentRequest.DecisionField] = decision;
        fields[AgentConsentRequest.RoleField] = role;
        fields[AgentConsentRequest.ToolGroupsField] = toolGroups;
        fields["__RequestVerificationToken"] = antiforgeryToken;
        var response = await this._http.PostAsync("/" + AgentConsentRequest.AuthorizationEndpointPath, new FormUrlEncodedContent(fields)).ConfigureAwait(false);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        return response;
    }

    private async Task<string> AllowAsync(string authorizeUri, string role, string toolGroups)
    {
        var consent = await this.GetConsentRequestAsync(authorizeUri).ConfigureAwait(false);
        using var allowed = await this.PostConsentAsync(consent, AgentConsentRequest.AllowDecision, role, toolGroups).ConfigureAwait(false);
        var location = allowed.Headers.Location!;
        Assert.That(location.GetLeftPart(UriPartial.Path), Is.EqualTo(RedirectUri));
        var query = location.Query.TrimStart('?').Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
        Assert.That(query["state"], Is.EqualTo("the-state"));
        return query["code"];
    }

    private async Task<JsonObject> RedeemAsync(string tokenEndpoint, Dictionary<string, string> fields)
    {
        using var response = await this._http.PostAsync(tokenEndpoint, new FormUrlEncodedContent(fields)).ConfigureAwait(false);
        var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), content);
        return JsonNode.Parse(content)!.AsObject();
    }

    private async Task<JsonObject?> WhoAmIAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test-whoami");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        // Without the cookie of the user, so only the access token counts.
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = this._http.BaseAddress };
        using var response = await client.SendAsync(request).ConfigureAwait(false);
        return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<JsonObject>().ConfigureAwait(false) : null;
    }

    /// <summary>Serves the client metadata document of the test agent instead of fetching it.</summary>
    private sealed class ClientMetadataStub : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.ToString() != ClientId)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            var document = new
            {
                client_id = ClientId,
                client_name = ClientName,
                redirect_uris = new[] { RedirectUri },
                token_endpoint_auth_method = "none",
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(document) });
        }
    }
}
