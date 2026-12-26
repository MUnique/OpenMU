// <copyright file="EditCharacterPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// Tests for the <see cref="EditCharacter"/> page.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class EditCharacterPageTests
{
    private InMemoryPersistenceContextProvider _persistence = null!;
    private GameConfiguration _configuration = null!;
    private MUnique.OpenMU.LoginServer.LoginServer _login = null!;
    private BunitContext _context = null!;

    /// <summary>
    /// Creates the data of the server once.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDataAsync()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(this._persistence, NullLoggerFactory.Instance).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = this._persistence.CreateNewContext();
        this._configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
    }

    /// <summary>
    /// Creates the login server.
    /// </summary>
    [SetUp]
    public void SetUp() => this._login = new MUnique.OpenMU.LoginServer.LoginServer();

    /// <summary>
    /// Disposes the rendered page.
    /// </summary>
    [TearDown]
    public async Task TearDownAsync() => await this._context.DisposeAsync().ConfigureAwait(false);

    /// <summary>
    /// Tests that every tab shows its panel, and that the live actions are only offered for online players.
    /// </summary>
    [Test]
    public async Task ShowsTabsOfOfflineCharacterAsync()
    {
        var page = this.Render("test400Dk", true);
        Assert.That(page.FindAll("#tab-Live"), Is.Empty);
        Assert.That(page.Find("fieldset").HasAttribute("disabled"), Is.False);
        foreach (var (tab, element) in new[] { ("Place", "#rescue"), ("Stats", "#reset-stats"), ("Skills", "#character-panel table"), ("Quests", "#character-panel table"), ("Items", "#item-filter"), ("AncientSets", "#character-panel input") })
        {
            await page.Find($"#tab-{tab}").ClickAsync(new()).ConfigureAwait(false);
            page.WaitForState(() => page.FindAll(element).Count > 0);
        }
    }

    /// <summary>
    /// Tests that the saved data of an online player can't be changed.
    /// </summary>
    [Test]
    public async Task DisablesTasksOfOnlinePlayerAsync()
    {
        await this._login.TryLoginAsync("test300", 0).ConfigureAwait(false);
        var page = this.Render("test300Dk", true);
        Assert.That(page.Find("#tab-Live").ClassList, Does.Contain("active"));
        await page.Find("#tab-Stats").ClickAsync(new()).ConfigureAwait(false);
        Assert.That(page.Find("fieldset").HasAttribute("disabled"), Is.True);
    }

    /// <summary>
    /// Tests that a declined review changes nothing.
    /// </summary>
    [Test]
    public async Task DeclinedReviewChangesNothingAsync()
    {
        var page = this.Render("test1Dk", false);
        await page.Find("#tab-Stats").ClickAsync(new()).ConfigureAwait(false);
        await page.Find("#character-name").InputAsync(new ChangeEventArgs { Value = "Renamed" }).ConfigureAwait(false);
        await page.Find("#rename").ClickAsync(new()).ConfigureAwait(false);
        Assert.That(this._context.Services.GetRequiredService<NavigationManager>().Uri, Does.Not.Contain("Renamed"));
        Assert.That(await this.ExistsAsync("test1Dk").ConfigureAwait(false), Is.True);
    }

    /// <summary>
    /// Tests that the page follows the new name of a character.
    /// </summary>
    [Test]
    public async Task RenameLeadsToTheNewAddressAsync()
    {
        var page = this.Render("test2Dk", true);
        await page.Find("#tab-Stats").ClickAsync(new()).ConfigureAwait(false);
        await page.Find("#character-name").InputAsync(new ChangeEventArgs { Value = "Renamed2" }).ConfigureAwait(false);
        await page.Find("#rename").ClickAsync(new()).ConfigureAwait(false);
        page.WaitForAssertion(() => Assert.That(this._context.Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("characters/Renamed2")));
        Assert.That(await this.ExistsAsync("test2Dk").ConfigureAwait(false), Is.False);
        Assert.That(await this.ExistsAsync("Renamed2").ConfigureAwait(false), Is.True);
    }

    /// <summary>
    /// Tests that an unknown name shows a message instead of failing.
    /// </summary>
    [Test]
    public void UnknownCharacterShowsMessage()
    {
        var page = this.Render("nobody", true);
        Assert.That(page.FindAll(".alert-warning"), Has.Count.EqualTo(1));
        Assert.That(page.FindAll("#character-panel"), Is.Empty);
    }

    private IRenderedComponent<EditCharacter> Render(string name, bool confirm)
    {
        var context = this._context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("operator");
        authorization.SetRoles(AdminRoles.Viewer, AdminRoles.Operator);
        authorization.SetPolicies(AdminPolicies.Viewer, AdminPolicies.Operator);

        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer>());
        var guard = new OfflineAccountGuard(this._login, servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        var executor = AdminOperationTestServices.CreateExecutor();
        var settings = new AdminWriteSettings { ReadOnly = false };
        var confirmations = new AdminChangeConfirmation(TimeProvider.System);
        var editor = new OfflineCharacterEditor(this._persistence, configurations.Object, guard, executor, confirmations, settings);
        context.Services.AddSingleton<IPersistenceContextProvider>(this._persistence);
        context.Services.AddSingleton(configurations.Object);
        context.Services.AddSingleton(servers.Object);
        context.Services.AddSingleton(guard);
        context.Services.AddSingleton(executor);
        context.Services.AddSingleton(settings);
        context.Services.AddSingleton(confirmations);
        context.Services.AddSingleton(new CharacterReadOperations(this._persistence, configurations.Object, guard, executor));
        context.Services.AddSingleton(new CharacterTaskOperations(editor));
        context.Services.AddSingleton(new CharacterItemOperations(editor));
        context.Services.AddSingleton(new CharacterWriteOperations(editor));
        context.Services.AddSingleton(new PlayerWriteOperations(servers.Object, guard, new AccountWriteOperations(this._persistence, configurations.Object, guard, executor), executor));
        context.Services.AddSingleton<ILoginServer>(this._login);
        context.Services.AddSingleton<LiveGameOperations>();
        context.Services.AddSingleton(Mock.Of<IToastService>());
        context.Services.AddSingleton<IModalService>(new TestModalService(confirm));
        context.Services.AddSingleton<ReviewedChangeRunner>();
        context.Services.AddSingleton<NavigationHistory>();
        context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

        var page = context.Render<EditCharacter>(parameters => parameters.Add(p => p.CharacterName, name));
        page.WaitForState(() => page.FindAll("#character-panel, .alert").Count > 0);
        return page;
    }

    private async Task<bool> ExistsAsync(string name)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        return await context.GetAccountByCharacterNameAsync(name).ConfigureAwait(false) is not null;
    }
}
