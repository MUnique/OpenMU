// <copyright file="SessionExpiryNoticeTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using Bunit;
using Microsoft.AspNetCore.Components.Web;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Components.Layout;

/// <summary>
/// Tests of the <see cref="SessionExpiryNotice"/>.
/// </summary>
[TestFixture]
public class SessionExpiryNoticeTests
{
    private const int WarningSeconds = 300;

    /// <summary>
    /// The notice is shown when the session ends soon, and disappears when it was extended.
    /// </summary>
    [Test]
    public async Task ShowsNoticeBeforeEndAsync()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAuthorization().SetAuthorized("admin");
        var notice = context.Render<SessionExpiryNotice>();
        Assert.That(notice.Markup.Trim(), Is.Empty);
        await notice.Instance.ShowStateAsync(new AdminSessionState(301, WarningSeconds)).ConfigureAwait(false);
        Assert.That(notice.Markup.Trim(), Is.Empty);
        await notice.Instance.ShowStateAsync(new AdminSessionState(181, WarningSeconds)).ConfigureAwait(false);
        Assert.That(notice.Find("[role=alert]").TextContent, Does.Contain("4"));
        await notice.Instance.ShowStateAsync(new AdminSessionState(28800, WarningSeconds)).ConfigureAwait(false);
        Assert.That(notice.Markup.Trim(), Is.Empty);
    }

    /// <summary>
    /// A closed warning doesn't come back, but the notice about the ended session is shown nevertheless.
    /// </summary>
    [Test]
    public async Task ClosedWarningDoesNotHideEndAsync()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAuthorization().SetAuthorized("admin");
        var notice = context.Render<SessionExpiryNotice>();
        await notice.Instance.ShowStateAsync(new AdminSessionState(120, WarningSeconds)).ConfigureAwait(false);
        await notice.Find(".btn-outline-secondary").ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        await notice.Instance.ShowStateAsync(new AdminSessionState(60, WarningSeconds)).ConfigureAwait(false);
        Assert.That(notice.Markup.Trim(), Is.Empty);
        await notice.Instance.ShowStateAsync(new AdminSessionState(0, WarningSeconds)).ConfigureAwait(false);
        Assert.That(notice.Find("a").GetAttribute("href"), Is.EqualTo("login"));
    }

    /// <summary>
    /// The panel works without a session until the first user exists, so nothing can end.
    /// </summary>
    [Test]
    public async Task DoesNotWatchWithoutSessionAsync()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAuthorization();
        context.Render<SessionExpiryNotice>();
        Assert.That(context.JSInterop.Invocations, Is.Empty);
    }
}
