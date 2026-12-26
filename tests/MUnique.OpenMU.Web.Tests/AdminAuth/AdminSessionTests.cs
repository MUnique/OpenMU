// <copyright file="AdminSessionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.AdminAuth;

using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// Tests of the endpoint of the session.
/// </summary>
[TestFixture]
public class AdminSessionTests
{
    private const string SessionPath = "/auth/session";

    private readonly Mock<TimeProvider> _time = new() { CallBase = true };

    private InMemoryAdminUserRepository _users = null!;
    private AdminUser _user = null!;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private DateTimeOffset _now;

    /// <summary>
    /// Starts a host with the authentication of the panel and signs a user in.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        this._now = DateTimeOffset.UtcNow;
        this._time.Setup(time => time.GetUtcNow()).Returns(() => this._now);
        this._users = new InMemoryAdminUserRepository();
        this._user = new AdminUser { LoginName = "tester", Roles = AdminRoles.Viewer, SecurityStamp = "stamp" };
        await this._users.AddAsync(this._user).ConfigureAwait(false);

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<IAdminUserRepository>(this._users);
        builder.Services.AddAdminPanelAuth(builder.Configuration);
        builder.Services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options => options.TimeProvider = this._time.Object);
        this._app = builder.Build();
        this._app.UseAdminPanelAuth();
        this._app.MapAdminPanelAuthEndpoints();
        this._app.MapTestSignIn("/test-sign-in", this._user);
        await this._app.StartAsync().ConfigureAwait(false);
        var address = this._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        this._client = new HttpClient { BaseAddress = new Uri(address) };
        (await this._client.GetAsync("/test-sign-in").ConfigureAwait(false)).EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Stops the host.
    /// </summary>
    [TearDown]
    public async Task TearDownAsync()
    {
        this._client.Dispose();
        await this._app.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Asking for the remaining time doesn't extend the session, but the user can do that.
    /// </summary>
    [Test]
    public async Task OnlyExtendsOnRequestAsync()
    {
        this._now += TimeSpan.FromHours(7);
        await this.GetStateAsync().ConfigureAwait(false);
        this._now += TimeSpan.FromMinutes(56);
        Assert.That(await this.GetStateAsync().ConfigureAwait(false), Is.EqualTo(new AdminSessionState(240, 300)).Or.EqualTo(new AdminSessionState(239, 300)));
        Assert.That((await this.ExtendAsync().ConfigureAwait(false)).RemainingSeconds, Is.EqualTo(8 * 3600));
        this._now += TimeSpan.FromHours(1);
        Assert.That((await this.GetStateAsync().ConfigureAwait(false)).RemainingSeconds, Is.InRange((7 * 3600) - 1, 7 * 3600));
    }

    /// <summary>
    /// An ended session can't be extended.
    /// </summary>
    [Test]
    public async Task EndedSessionStaysEndedAsync()
    {
        this._now += TimeSpan.FromHours(9);
        Assert.That((await this.ExtendAsync().ConfigureAwait(false)).RemainingSeconds, Is.Zero);
        Assert.That((await this.GetStateAsync().ConfigureAwait(false)).RemainingSeconds, Is.Zero);
    }

    /// <summary>
    /// The session of a user who was disabled meanwhile can't be extended.
    /// </summary>
    [Test]
    public async Task DisabledUserCannotExtendAsync()
    {
        this._user.IsDisabled = true;
        await this._users.UpdateAsync(this._user).ConfigureAwait(false);
        Assert.That((await this.ExtendAsync().ConfigureAwait(false)).RemainingSeconds, Is.Zero);

        // The cookie isn't accepted anymore, too.
        Assert.That((await this.GetStateAsync().ConfigureAwait(false)).RemainingSeconds, Is.Zero);
    }

    /// <summary>
    /// Another website can only send simple requests, which don't extend the session.
    /// </summary>
    [Test]
    public async Task SimpleRequestCannotExtendAsync()
    {
        using var response = await this._client.PostAsync(SessionPath, null).ConfigureAwait(false);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(response.Headers.Contains("Set-Cookie"), Is.False);
    }

    private async Task<AdminSessionState> GetStateAsync() => (await this._client.GetFromJsonAsync<AdminSessionState>(SessionPath).ConfigureAwait(false))!;

    private async Task<AdminSessionState> ExtendAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SessionPath);
        request.Headers.Add(AdminAuthenticationDefaults.SessionHeaderName, "1");
        using var response = await this._client.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AdminSessionState>().ConfigureAwait(false))!;
    }
}
