// <copyright file="SessionExpiryNoticeTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Moq;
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
    /// When the session couldn't be extended, there is nothing to try again after its end.
    /// </summary>
    [Test]
    public async Task EndHidesFailureAsync()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAuthorization().SetAuthorized("admin");
        var notice = context.Render<SessionExpiryNotice>();
        await notice.Instance.ShowStateAsync(new AdminSessionState(60, WarningSeconds)).ConfigureAwait(false);
        await notice.Find(".btn-primary").ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        Assert.That(notice.FindAll("p"), Has.Count.EqualTo(3));
        await notice.Instance.ShowStateAsync(new AdminSessionState(0, WarningSeconds)).ConfigureAwait(false);
        Assert.That(notice.FindAll("p"), Has.Count.EqualTo(2));
    }

    /// <summary>
    /// The browser stops watching, even if the notice was disposed before that was started.
    /// </summary>
    [Test]
    public async Task LateWatcherIsDisposedAsync()
    {
        var watcher = new Mock<IJSObjectReference>();
        var starting = new TaskCompletionSource<IJSObjectReference>();
        var module = new Mock<IJSObjectReference>();
        module.Setup(m => m.InvokeAsync<IJSObjectReference>("watch", It.IsAny<object?[]?>())).Returns(new ValueTask<IJSObjectReference>(starting.Task));
        var runtime = new Mock<IJSRuntime>();
        runtime.Setup(r => r.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]?>())).ReturnsAsync(module.Object);
        await using var context = new BunitContext();
        context.Services.AddSingleton(runtime.Object);
        context.AddAuthorization().SetAuthorized("admin");
        var notice = context.Render<SessionExpiryNotice>();
        await notice.WaitForAssertionAsync(() => module.Verify(m => m.InvokeAsync<IJSObjectReference>("watch", It.IsAny<object?[]?>()), Times.Once)).ConfigureAwait(false);
        await notice.InvokeAsync(() => notice.Instance.DisposeAsync().AsTask()).ConfigureAwait(false);
        await notice.InvokeAsync(() => starting.SetResult(watcher.Object)).ConfigureAwait(false);
        await notice.WaitForAssertionAsync(() => watcher.Verify(w => w.DisposeAsync(), Times.Once)).ConfigureAwait(false);
        Assert.That(watcher.Invocations[0].Arguments[0], Is.EqualTo("dispose"));
    }

    /// <summary>
    /// The panel works without a session until the first user exists, so nothing can end.
    /// </summary>
    [Test]
    public async Task DoesNotWatchWithoutSessionAsync()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = context.AddAuthorization();
        var notice = context.Render<SessionExpiryNotice>();
        Assert.That(context.JSInterop.Invocations, Is.Empty);

        // The first user was created and signed in, without loading the page again.
        authorization.SetAuthorized("admin");
        await notice.WaitForAssertionAsync(() => Assert.That(context.JSInterop.Invocations["import"], Has.Count.EqualTo(1))).ConfigureAwait(false);
    }

    /// <summary>
    /// When the browser doesn't answer, the user can try to extend the session again, and signing out hides the notice.
    /// </summary>
    [Test]
    public async Task MissingAnswerKeepsPageUsableAsync()
    {
        var watcher = new Mock<IJSObjectReference>();
        watcher.Setup(w => w.InvokeAsync<bool>("extend", It.IsAny<object?[]?>())).ThrowsAsync(new TaskCanceledException());
        watcher.Setup(w => w.DisposeAsync()).Throws(new JSException("gone"));
        var module = new Mock<IJSObjectReference>();
        module.Setup(m => m.InvokeAsync<IJSObjectReference>("watch", It.IsAny<object?[]?>())).ReturnsAsync(watcher.Object);
        var runtime = new Mock<IJSRuntime>();
        runtime.Setup(r => r.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]?>())).ReturnsAsync(module.Object);
        await using var context = new BunitContext();
        context.Services.AddSingleton(runtime.Object);
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("admin");
        var notice = context.Render<SessionExpiryNotice>();
        await notice.WaitForAssertionAsync(() => module.Verify(m => m.InvokeAsync<IJSObjectReference>("watch", It.IsAny<object?[]?>()), Times.Once)).ConfigureAwait(false);
        await notice.Instance.ShowStateAsync(new AdminSessionState(60, WarningSeconds)).ConfigureAwait(false);
        await notice.Find(".btn-primary").ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        Assert.That(notice.FindAll("p"), Has.Count.EqualTo(3));
        Assert.That(notice.Find(".btn-primary").HasAttribute("disabled"), Is.False);

        authorization.SetNotAuthorized();
        await notice.WaitForAssertionAsync(() => Assert.That(notice.Markup.Trim(), Is.Empty)).ConfigureAwait(false);
    }

    /// <summary>
    /// When the user signs out and in again while the script is still loading, the session is only watched once.
    /// </summary>
    [Test]
    public async Task OverlappingStartsWatchOnceAsync()
    {
        var module = new Mock<IJSObjectReference>();
        module.Setup(m => m.InvokeAsync<IJSObjectReference>("watch", It.IsAny<object?[]?>())).ReturnsAsync(Mock.Of<IJSObjectReference>(), TimeSpan.FromMilliseconds(50));
        var loading = new TaskCompletionSource<IJSObjectReference>();
        var runtime = new Mock<IJSRuntime>();
        runtime.Setup(r => r.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]?>())).Returns(() => new ValueTask<IJSObjectReference>(loading.Task));
        await using var context = new BunitContext();
        context.Services.AddSingleton(runtime.Object);
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("admin");
        var notice = context.Render<SessionExpiryNotice>();
        authorization.SetNotAuthorized();
        await notice.InvokeAsync(() => { }).ConfigureAwait(false);
        authorization.SetAuthorized("admin");
        await notice.InvokeAsync(() => { }).ConfigureAwait(false);
        loading.SetResult(module.Object);
        Assert.That(() => module.Invocations.Count(invocation => invocation.Arguments[0] is "watch"), Is.EqualTo(1).After(5000, 20));
        await Task.Delay(100).ConfigureAwait(false);
        module.Verify(m => m.InvokeAsync<IJSObjectReference>("watch", It.IsAny<object?[]?>()), Times.Once);
    }

    /// <summary>
    /// The page is usable when the script can't be loaded.
    /// </summary>
    [Test]
    public async Task MissingScriptIsIgnoredAsync()
    {
        var runtime = new Mock<IJSRuntime>();
        runtime.Setup(r => r.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]?>())).ThrowsAsync(new JSException("not found"));
        await using var context = new BunitContext();
        context.Services.AddSingleton(runtime.Object);
        context.AddAuthorization().SetAuthorized("admin");
        var notice = context.Render<SessionExpiryNotice>();
        await notice.WaitForAssertionAsync(() => runtime.Verify(r => r.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]?>()), Times.Once)).ConfigureAwait(false);
        Assert.That(notice.Markup.Trim(), Is.Empty);
    }
}
