// <copyright file="NavMenuTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests;

using MUnique.OpenMU.Web.Tests.AdminAuth;
using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.Network.Analyzer;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Components.Layout;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// Tests for the <see cref="NavMenu"/>.
/// </summary>
[TestFixture]
public class NavMenuTests
{
    /// <summary>
    /// Tests that the menu can render after the services of its connection are disposed.
    /// The menu renders again when its background loading completes, which can happen after
    /// the browser tab was closed; it threw an <see cref="ObjectDisposedException"/> then.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task RendersAfterServicesAreDisposed()
    {
        var loadingIsHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var context = CreateContext(loadingIsHeld, AdminPolicies.Administrator);
        var menu = await RenderMenuAsync(context, loadingIsHeld).ConfigureAwait(false);
        Assert.That(menu.FindAll("a[href='network-analyzer']"), Has.Count.EqualTo(1));

        context.Services.Dispose();

        // Toggling the menu renders it again, without resolving services in the test itself.
        Assert.DoesNotThrowAsync(() => menu.Find("button.navbar-toggler")
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));
    }

    /// <summary>
    /// Tests that the system and inspect pages are grouped into collapsible groups,
    /// which are collapsed at first and expand with a click on their header. Only one is open at a time.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task SystemAndInspectPagesAreGrouped()
    {
        var loadingIsHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var context = CreateContext(loadingIsHeld, AdminPolicies.Administrator);
        var menu = await RenderMenuAsync(context, loadingIsHeld).ConfigureAwait(false);

        var groups = menu.FindAll("li.dropdown");
        var access = groups[0];
        var inspect = groups[1];
        Assert.That(access.QuerySelectorAll("a[href='users']"), Has.Length.EqualTo(1));
        Assert.That(access.QuerySelectorAll("a[href='api-keys']"), Has.Length.EqualTo(1));
        Assert.That(inspect.QuerySelectorAll("a[href='network-analyzer']"), Has.Length.EqualTo(1));
        Assert.That(menu.FindAll("li.dropdown > div.show"), Is.Empty);

        await menu.FindAll("li.dropdown > a.dropdown-toggle")[0]
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs())
            .ConfigureAwait(false);

        Assert.That(menu.FindAll("li.dropdown")[0].ClassList, Does.Contain("expanded"));
        Assert.That(menu.FindAll("li.dropdown > div.show"), Has.Count.EqualTo(1));

        await menu.FindAll("li.dropdown > a.dropdown-toggle")[1]
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs())
            .ConfigureAwait(false);

        Assert.That(GetOpenGroups(menu), Is.EqualTo(new[] { "Inspect" }));

        await menu.FindAll("li.dropdown > a.dropdown-toggle")[1]
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs())
            .ConfigureAwait(false);

        Assert.That(GetOpenGroups(menu), Is.Empty);
    }

    /// <summary>
    /// Tests that the group of the current page is open, and that it changes when a page of another group is shown.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task GroupOfCurrentPageIsOpen()
    {
        var loadingIsHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var context = CreateContext(loadingIsHeld, AdminPolicies.Administrator);
        var navigation = context.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("network-analyzer/archive/1");
        var menu = await RenderMenuAsync(context, loadingIsHeld).ConfigureAwait(false);
        Assert.That(GetOpenGroups(menu), Is.EqualTo(new[] { "Inspect" }));

        await menu.InvokeAsync(() => navigation.NavigateTo("users")).ConfigureAwait(false);
        Assert.That(GetOpenGroups(menu), Is.EqualTo(new[] { "Access and integrations" }));

        await menu.InvokeAsync(() => navigation.NavigateTo("accounts")).ConfigureAwait(false);
        Assert.That(GetOpenGroups(menu), Is.EqualTo(new[] { "Access and integrations" }), "A page without a group keeps the open one.");
    }

    /// <summary>
    /// Tests which pages belong to a link.
    /// </summary>
    /// <param name="path">The path of the page.</param>
    /// <param name="href">The address of the link.</param>
    /// <returns>Whether the page belongs to the link.</returns>
    [TestCase("plugins", "plugins", ExpectedResult = true)]
    [TestCase("plugins?filter=1", "plugins", ExpectedResult = true)]
    [TestCase("plugins#data", "plugins", ExpectedResult = true)]
    [TestCase("plugins/initial-items", "plugins", ExpectedResult = true)]
    [TestCase("setup-other", "setup", ExpectedResult = false)]
    [TestCase("", "setup", ExpectedResult = false)]
    [TestCase("edit-config-grid/Items.ItemDefinition", "edit-config-grid/Items.ItemDefinition/", ExpectedResult = true)]
    [TestCase("edit-config/Items.ItemDefinition/1", "edit-config-grid/Items.ItemDefinition/", ExpectedResult = true)]
    [TestCase("edit-config/Items.ItemDefinitionOther/1", "edit-config-grid/Items.ItemDefinition/", ExpectedResult = false)]
    [TestCase("edit-config/GameConfiguration/1/hide-collections", "edit-config/GameConfiguration/", ExpectedResult = true)]
    public bool PageBelongsToLink(string path, string href) => NavMenuGroup.IsPageOfLink(path, href);

    private static string[] GetOpenGroups(IRenderedComponent<NavMenu> menu)
        => menu.FindAll("li.dropdown.expanded .nav-group__title").Select(t => t.TextContent).ToArray();

    /// <summary>
    /// Renders the menu and waits until its background loading is held by <see cref="CreateContext"/>.
    /// Otherwise, the menu could render again while a test disposes the services or clicks on an element.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="loadingIsHeld">The source which is completed when the loading is held.</param>
    /// <returns>The menu, which doesn't render anymore on its own.</returns>
    private static async Task<IRenderedComponent<NavMenu>> RenderMenuAsync(BunitContext context, TaskCompletionSource loadingIsHeld)
    {
        var menu = context.Render<NavMenu>();
        await loadingIsHeld.Task.WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        return menu;
    }

    private static BunitContext CreateContext(TaskCompletionSource loadingIsHeld, params string[] policies)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("admin");
        authorization.SetRoles(AdminRoles.Administrator);
        authorization.SetPolicies(policies);

        var contextProvider = new Mock<IMigratableDatabaseContextProvider>();

        // The menu has rendered the start of the loading before it connects to the database, and it never gets an answer.
        contextProvider.Setup(p => p.CanConnectToDatabaseAsync(It.IsAny<CancellationToken>()))
            .Callback(() => loadingIsHeld.TrySetResult())
            .Returns(new TaskCompletionSource<bool>().Task);
        var plugInManager = new PlugInManager(null, NullLoggerFactory.Instance, null, null);

        context.Services.AddSingleton(contextProvider.Object);
        context.Services.AddSingleton(new SetupService(contextProvider.Object, plugInManager));
        context.Services.AddSingleton(new DataUpdateService(contextProvider.Object, plugInManager));
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddSingleton<IPacketCaptureService>(new TestCaptureService());
        return context;
    }
}
