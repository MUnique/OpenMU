// <copyright file="GlobalSearchTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Persistence.Search;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Components.Layout;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.GlobalSearch;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>
/// Tests of the <see cref="GlobalSearch"/>.
/// </summary>
[TestFixture]
public class GlobalSearchTests
{
    private readonly Mock<INameSearchRepository> _names = new();
    private readonly Mock<IDataSource<GameConfiguration>> _configurations = new();

    /// <summary>
    /// The keyboard selects a result of another kind and opens it.
    /// </summary>
    [Test]
    public async Task KeyboardOpensSelectedResultAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NameMatch(NameMatchKind.Character, Guid.NewGuid(), "M\u00FCller", "acc")]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer, AdminPolicies.Operator, AdminPolicies.Administrator).ConfigureAwait(false);
        var search = context.Render<GlobalSearch>();
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "\u00C9con" }).ConfigureAwait(false);
        await search.WaitForStateAsync(() => search.FindAll("[role=option]").Count > 1).ConfigureAwait(false);

        // The page is found although the text has an accent.
        Assert.That(search.Find("[aria-selected=true]").TextContent, Does.Contain("Economy"));
        await search.Find("input").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" }).ConfigureAwait(false);
        Assert.That(search.Find("[aria-selected=true]").TextContent, Does.Contain("M\u00FCller").And.Contain("acc"));
        await search.Find("input").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" }).ConfigureAwait(false);
        Assert.That(context.Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/characters/M%C3%BCller"));
        Assert.That(search.FindAll("[role=option]"), Is.Empty);
    }

    /// <summary>
    /// The key can be faster than the delayed search, and must not open a result of a previous text.
    /// </summary>
    [Test]
    public async Task EnterDoesNotOpenOutdatedResultAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer).ConfigureAwait(false);
        var search = context.Render<GlobalSearch>();
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "economy" }).ConfigureAwait(false);
        await search.WaitForStateAsync(() => search.FindAll("[role=option]").Count > 0).ConfigureAwait(false);
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "leaderb" }).ConfigureAwait(false);
        await search.Find("input").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" }).ConfigureAwait(false);
        Assert.That(context.Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/leaderboards"));
    }

    /// <summary>
    /// When the text changes during the search of the enter key, no result of another text is opened.
    /// </summary>
    [Test]
    public async Task EnterDoesNotOpenResultOfChangedTextAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer).ConfigureAwait(false);
        var search = context.Render<GlobalSearch>();
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "economy" }).ConfigureAwait(false);
        await search.WaitForStateAsync(() => search.FindAll("[role=option]").Count > 0).ConfigureAwait(false);
        var running = this.SetupSlowSearch();
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "leaderb" }).ConfigureAwait(false);
        var enter = search.Find("input").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "leaderbo" }).ConfigureAwait(false);
        running.SetResult([]);
        await enter.ConfigureAwait(false);
        Assert.That(context.Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("localhost/"));
    }

    /// <summary>
    /// A search which ends after the input lost the focus doesn't open the results again.
    /// </summary>
    [Test]
    public async Task ResultsStayClosedAfterBlurAsync()
    {
        var running = this.SetupSlowSearch();
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer).ConfigureAwait(false);
        var search = context.Render<GlobalSearch>();
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "economy" }).ConfigureAwait(false);
        var focus = search.Find("input").FocusAsync(new FocusEventArgs());
        await search.Find("input").BlurAsync(new FocusEventArgs()).ConfigureAwait(false);
        running.SetResult([]);
        await focus.ConfigureAwait(false);
        Assert.That(search.FindAll("#global-search-results"), Is.Empty);
        await search.Find("input").FocusAsync(new FocusEventArgs()).ConfigureAwait(false);
        Assert.That(search.FindAll("#global-search-results"), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// The end of an older search doesn't end the newer one, which would show that nothing was found.
    /// </summary>
    [Test]
    public async Task OlderSearchDoesNotEndNewerOneAsync()
    {
        var older = this.SetupSlowSearch();
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer).ConfigureAwait(false);
        var search = context.Render<GlobalSearch>();
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "qqq" }).ConfigureAwait(false);
        var focus = search.Find("input").FocusAsync(new FocusEventArgs());
        var newer = this.SetupSlowSearch();
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "qqqq" }).ConfigureAwait(false);
        Assert.That(() => this._names.Invocations.Count(invocation => invocation.Arguments[0] is "qqqq"), Is.EqualTo(1).After(5000, 20));
        this._names.Verify(n => n.SearchAsync("qqq", It.IsAny<int>(), It.Is<CancellationToken>(token => token.IsCancellationRequested)));
        older.SetResult([]);
        await focus.ConfigureAwait(false);
        Assert.That(search.FindAll(".spinner-border"), Has.Count.EqualTo(1));
        Assert.That(search.FindAll("#global-search-results"), Is.Empty);
        newer.SetResult([]);
        await search.WaitForStateAsync(() => search.FindAll("#global-search-results").Count == 1).ConfigureAwait(false);
        Assert.That(search.FindAll(".spinner-border"), Is.Empty);
    }

    /// <summary>
    /// Items which were loading when the database was initialized again are neither shown nor kept.
    /// </summary>
    [Test]
    public async Task ClearedItemsAreLoadedAgainAsync()
    {
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer).ConfigureAwait(false);
        var previous = await this._configurations.Object.GetOwnerAsync(Guid.Empty, default).ConfigureAwait(false);
        var loading = new TaskCompletionSource<GameConfiguration>();
        this._configurations.SetupSequence(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<GameConfiguration>(loading.Task))
            .ReturnsAsync(new Persistence.BasicModel.GameConfiguration());
        var search = context.Services.GetRequiredService<GlobalSearchOperations>().FindItemsAsync("bless", default);
        context.Services.GetRequiredService<ItemNameSnapshot>().Clear();
        loading.SetResult(previous);
        Assert.That(await search.ConfigureAwait(false), Is.Empty);
    }

    /// <summary>
    /// The first search loads the configuration if that wasn't done yet.
    /// </summary>
    [Test]
    public async Task SearchLoadsConfigurationAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer, AdminPolicies.Operator, AdminPolicies.Administrator).ConfigureAwait(false);
        var results = await context.Services.GetRequiredService<GlobalSearchService>().SearchAsync("bless", default).ConfigureAwait(false);
        Assert.That((results.HasFailed, results.HasConfigurationFailed), Is.EqualTo((false, false)));
        Assert.That(results.Items.Any(result => result.Kind == GlobalSearchResultKind.Configuration), Is.True);
    }

    /// <summary>
    /// A search which was cancelled by the next key doesn't cancel the load of the configuration.
    /// </summary>
    [Test]
    public async Task CancelledSearchKeepsLoadingConfigurationAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer, AdminPolicies.Operator, AdminPolicies.Administrator).ConfigureAwait(false);
        var configuration = await this._configurations.Object.GetOwnerAsync(Guid.Empty, default).ConfigureAwait(false);
        var loading = new TaskCompletionSource<GameConfiguration>();
        this._configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, CancellationToken token) => new ValueTask<GameConfiguration>(loading.Task.WaitAsync(token)));
        var service = context.Services.GetRequiredService<GlobalSearchService>();
        using var nextKey = new CancellationTokenSource();
        var cancelled = service.SearchAsync("bles", nextKey.Token);
        await nextKey.CancelAsync().ConfigureAwait(false);
        Assert.That(async () => await cancelled.ConfigureAwait(false), Throws.InstanceOf<OperationCanceledException>());
        var search = service.SearchAsync("bless", default);
        loading.SetResult(configuration);
        var results = await search.ConfigureAwait(false);
        Assert.That((results.HasFailed, results.HasConfigurationFailed), Is.EqualTo((false, false)));
        Assert.That(results.Items.Any(result => result.Kind == GlobalSearchResultKind.Configuration), Is.True);
    }

    /// <summary>
    /// A failed load of the configuration is reported, doesn't hide the pages, and is repeated by the next search.
    /// </summary>
    [Test]
    public async Task FailedLoadIsRepeatedAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer, AdminPolicies.Operator, AdminPolicies.Administrator).ConfigureAwait(false);
        var configuration = await this._configurations.Object.GetOwnerAsync(Guid.Empty, default).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        var time = new Mock<TimeProvider>();
        time.Setup(t => t.GetUtcNow()).Returns(() => now);
        context.Services.AddSingleton(time.Object);
        var isAvailable = false;
        this._configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(() => isAvailable ? new ValueTask<GameConfiguration>(configuration) : ValueTask.FromException<GameConfiguration>(new InvalidOperationException("no database")));
        var service = context.Services.GetRequiredService<GlobalSearchService>();
        var results = await service.SearchAsync("leaderb", default).ConfigureAwait(false);
        Assert.That((results.HasFailed, results.HasConfigurationFailed), Is.EqualTo((true, true)));
        Assert.That(results.Items.Select(result => result.Url), Does.Contain("leaderboards"));

        // The next keys don't try it again and again.
        isAvailable = true;
        results = await service.SearchAsync("bless", default).ConfigureAwait(false);
        Assert.That((results.HasFailed, results.HasConfigurationFailed), Is.EqualTo((false, true)));
        now = now.AddMinutes(1);
        results = await service.SearchAsync("bless", default).ConfigureAwait(false);
        Assert.That(results.Items.Any(result => result.Kind == GlobalSearchResultKind.Configuration), Is.True);
    }

    /// <summary>
    /// The first results are shown while the configuration is still loaded.
    /// </summary>
    [Test]
    public async Task PagesDoNotWaitForConfigurationAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer, AdminPolicies.Operator, AdminPolicies.Administrator).ConfigureAwait(false);
        var configuration = await this._configurations.Object.GetOwnerAsync(Guid.Empty, default).ConfigureAwait(false);
        var loading = new TaskCompletionSource<GameConfiguration>();
        this._configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, CancellationToken token) => new ValueTask<GameConfiguration>(loading.Task.WaitAsync(token)));
        var search = context.Render<GlobalSearch>();
        await search.Find("input").InputAsync(new ChangeEventArgs { Value = "item" }).ConfigureAwait(false);
        await search.WaitForStateAsync(() => search.FindAll("[role=option]").Count > 1).ConfigureAwait(false);
        Assert.That(search.FindAll("[role=status]"), Has.Count.EqualTo(1));
        await search.Find("input").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" }).ConfigureAwait(false);
        var selected = search.Find("[aria-selected=true]").TextContent;
        loading.SetResult(configuration);
        await search.WaitForStateAsync(() => search.FindAll("[role=status]").Count == 0).ConfigureAwait(false);
        Assert.That(search.Find("[aria-selected=true]").TextContent, Is.EqualTo(selected));
        Assert.That(search.FindAll("[role=alert]"), Is.Empty);
    }

    /// <summary>
    /// Until a configuration is installed, only the setup is found. An unavailable database isn't mistaken for that.
    /// </summary>
    /// <param name="canConnect">If set to <c>true</c>, the database server is available.</param>
    /// <param name="isFound">If set to <c>true</c>, other pages are found.</param>
    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task MissingInstallationHidesPagesAsync(bool canConnect, bool isFound)
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer, AdminPolicies.Operator, AdminPolicies.Administrator).ConfigureAwait(false);
        var database = new Mock<IMigratableDatabaseContextProvider>();
        database.Setup(d => d.CanConnectToDatabaseAsync(It.IsAny<CancellationToken>())).ReturnsAsync(canConnect);
        context.Services.AddSingleton(database.Object);
        var results = await context.Services.GetRequiredService<GlobalSearchService>().SearchAsync("leaderb", default).ConfigureAwait(false);
        Assert.That(results.Items.Any(), Is.EqualTo(isFound));
        Assert.That((results.HasFailed, results.HasConfigurationFailed), Is.EqualTo((false, !canConnect)));
    }

    /// <summary>
    /// A viewer only gets results which can be opened.
    /// </summary>
    [Test]
    public async Task ViewerGetsAccessibleResultsAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NameMatch(NameMatchKind.Account, Guid.NewGuid(), "user", null), new NameMatch(NameMatchKind.Character, Guid.NewGuid(), "Us", "zz99")]);
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer).ConfigureAwait(false);
        var service = context.Services.GetRequiredService<GlobalSearchService>();
        var users = await service.SearchAsync("user", default).ConfigureAwait(false);
        Assert.That(users.Items.Select(result => result.Url), Is.EqualTo(new[] { "accounts?search=user", "accounts?search=zz99" }));
        var items = await service.SearchAsync("bless", default).ConfigureAwait(false);
        Assert.That(items.Items.Where(result => result.Kind == GlobalSearchResultKind.Item).Select(result => (result.Caption, result.Url)), Is.EqualTo(new[] { ("Bless of Light", "item-sources?item=14-63"), ("Jewel of Bless", "item-sources?item=14-13") }));
        Assert.That(items.Items.Any(result => result.Kind == GlobalSearchResultKind.Configuration), Is.False);
    }

    /// <summary>
    /// Users without the viewer role, e.g. of the cash shop, only find their pages, and that's no failure.
    /// </summary>
    [Test]
    public async Task OtherRolesOnlyFindPagesAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NameMatch(NameMatchKind.Account, Guid.NewGuid(), "cash", null)]);
        await using var context = await this.CreateContextAsync(AdminPolicies.CashShop).ConfigureAwait(false);
        var results = await context.Services.GetRequiredService<GlobalSearchService>().SearchAsync("cash", default).ConfigureAwait(false);
        Assert.That((results.HasFailed, results.HasConfigurationFailed), Is.EqualTo((false, false)));
        Assert.That(results.Items.Select(result => result.Kind), Is.All.EqualTo(GlobalSearchResultKind.Page).And.Not.Empty);
        results = await context.Services.GetRequiredService<GlobalSearchService>().SearchAsync("account sec", default).ConfigureAwait(false);
        Assert.That(results.Items.Select(result => result.Url), Is.EqualTo(new[] { "account/security" }));
    }

    /// <summary>
    /// Unsaved changes of an administrator aren't found by others.
    /// </summary>
    [Test]
    public async Task UnsavedItemsAreNotFoundAsync()
    {
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        var time = new Mock<TimeProvider>();
        time.Setup(t => t.GetUtcNow()).Returns(() => now);
        context.Services.AddSingleton(time.Object);
        var hasChanges = false;
        var edited = new Mock<IContext>();
        edited.SetupGet(c => c.HasChanges).Returns(() => hasChanges);
        this._configurations.Setup(s => s.GetContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(edited.Object);
        var configuration = await this._configurations.Object.GetOwnerAsync(Guid.Empty, default).ConfigureAwait(false);
        var operations = context.Services.GetRequiredService<GlobalSearchOperations>();
        Assert.That(await operations.FindItemsAsync("bless", default).ConfigureAwait(false), Has.Count.EqualTo(2));

        configuration.Items.First().Name = "Secret";
        (hasChanges, now) = (true, now.AddSeconds(50));
        Assert.That(await operations.FindItemsAsync("secret", default).ConfigureAwait(false), Is.Empty);
        hasChanges = false;
        Assert.That(await operations.FindItemsAsync("secret", default).ConfigureAwait(false), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// When the database fails, the pages are still found.
    /// </summary>
    [Test]
    public async Task FailureKeepsPagesAsync()
    {
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("no database"));
        await using var context = await this.CreateContextAsync(AdminPolicies.Viewer).ConfigureAwait(false);
        var results = await context.Services.GetRequiredService<GlobalSearchService>().SearchAsync("leaderb", default).ConfigureAwait(false);
        Assert.That((results.HasFailed, results.HasConfigurationFailed), Is.EqualTo((true, false)));
        Assert.That(results.Items.Select(result => result.Url), Is.EqualTo(new[] { "leaderboards" }));
    }

    private TaskCompletionSource<IReadOnlyList<NameMatch>> SetupSlowSearch()
    {
        var running = new TaskCompletionSource<IReadOnlyList<NameMatch>>();
        this._names.Setup(n => n.SearchAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).Returns(() => new ValueTask<IReadOnlyList<NameMatch>>(running.Task));
        return running;
    }

    private async Task<BunitContext> CreateContextAsync(params string[] policies)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("admin");
        authorization.SetPolicies(policies);

        var persistence = new InMemoryPersistenceContextProvider();
        using var setup = persistence.CreateNewContext();
        var configuration = setup.CreateNew<GameConfiguration>();
        foreach (var (number, name) in new[] { ((short)13, "Jewel of Bless"), ((short)63, "Bless of Light") })
        {
            var item = setup.CreateNew<ItemDefinition>();
            (item.Group, item.Number, item.Name) = (14, number, name);
            configuration.Items.Add(item);
        }

        await setup.SaveChangesAsync().ConfigureAwait(false);
        this._configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(configuration);
        context.Services.AddSingleton(this._configurations.Object);
        context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        context.Services.AddSingleton<IMigratableDatabaseContextProvider>(persistence);
        context.Services.AddSingleton(new SetupService(persistence, new PlugInManager(null, NullLoggerFactory.Instance, null, null)));
        context.Services.AddSingleton<ConfigurationSearchIndexCache>();
        context.Services.AddSingleton(this._names.Object);
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddScoped<AdminPolicyGuard>();
        context.Services.AddSingleton(AdminOperationTestServices.CreateExecutor());
        context.Services.AddSingleton<IPersistenceContextProvider>(persistence);
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddSingleton<ItemNameSnapshot>();
        context.Services.AddScoped<GlobalSearchOperations>();
        context.Services.AddScoped<GlobalSearchService>();
        return context;
    }
}
