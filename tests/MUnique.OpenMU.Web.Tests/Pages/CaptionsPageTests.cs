// <copyright file="CaptionsPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Initialization;
using MUnique.OpenMU.Persistence.Initialization.Captions;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Tests for the <see cref="Captions"/> page, which guides through linking and applying caption changes.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CaptionsPageTests
{
    private const string SourceName = "CaptionsPageTestResources";

    private BunitContext _context = null!;

    private InMemoryPersistenceContextProvider _persistenceContextProvider = null!;

    private ServiceProvider _plugInServices = null!;

    private CultureInfo _previousUiCulture = null!;

    private string _initializationKey = CaptionsPageTestInitialization.Id;

    private static string SourceKey => LocalizedStringResources.CreateSourceKey(SourceName, nameof(Resources.Captions));

    /// <summary>
    /// Sets up the test context with services which are backed by an in-memory persistence.
    /// </summary>
    [SetUp]
    public void Setup()
    {
        // NUnit uses one instance of the fixture for all tests, so a test which changes the key doesn't affect the others.
        this._initializationKey = CaptionsPageTestInitialization.Id;
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        if (!LocalizedStringResources.TryGetName(Resources.ResourceManager, out _))
        {
            LocalizedStringResources.Register(SourceName, Resources.ResourceManager);
        }

        this._persistenceContextProvider = new InMemoryPersistenceContextProvider();
        this._context = new BunitContext();
        this._context.Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        this._context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        this._plugInServices = new ServiceCollection().AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider();
        var plugInManager = new PlugInManager(null, NullLoggerFactory.Instance, this._plugInServices, null);
        plugInManager.RegisterPlugInAtPlugInPoint<IDataInitializationPlugIn>(new CaptionsPageTestInitialization(this._persistenceContextProvider, NullLoggerFactory.Instance));
        this._context.Services.AddSingleton(new SetupService(this._persistenceContextProvider, plugInManager));
        this._context.Services.AddSingleton(new ConfigurationCaptionService(this._persistenceContextProvider, plugInManager, NullLoggerFactory.Instance));
        this._context.Services.AddScoped<NavigationHistory>();
    }

    /// <summary>
    /// Restores the culture and disposes the test context.
    /// </summary>
    [TearDown]
    public void Teardown()
    {
        this._context.Dispose();
        this._plugInServices.Dispose();
        CultureInfo.CurrentUICulture = this._previousUiCulture;
    }

    /// <summary>
    /// If no caption is linked yet, the page only offers to link them.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task NotLinked_OnlyOffersLinkingAsync()
    {
        await this.CreateConfigurationAsync(new LocalizedString("Captions")).ConfigureAwait(false);

        var cut = this._context.Render<Captions>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(Resources.CaptionsNotLinkedTitle)));
        Assert.That(cut.FindAll("button").Select(b => b.TextContent.Trim()), Is.EqualTo(new[] { Resources.LinkBuiltInCaptions }));
        Assert.That(cut.FindAll("table"), Is.Empty);
        Assert.That(cut.Markup, Does.Not.Contain(Resources.AllLocalizationsInPlace));
    }

    /// <summary>
    /// If all linked captions equal their sources, the page says so.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task LinkedAndEqual_AllLocalizationsInPlaceAsync()
    {
        await this.CreateConfigurationAsync(Resources.ResourceManager.GetLocalizedString(nameof(Resources.Captions))).ConfigureAwait(false);

        var cut = this._context.Render<Captions>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(Resources.AllLocalizationsInPlace)));
        Assert.That(cut.Markup, Does.Contain(string.Format(Resources.CaptionsLinkedCount, 1)));
        Assert.That(cut.FindAll("table"), Is.Empty);
        Assert.That(cut.Markup, Does.Not.Contain(Resources.CaptionsNotLinkedTitle));
    }

    /// <summary>
    /// Linked captions with differences are listed with the recommended changes selected, and can be applied.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task LinkedWithChanges_ReviewAndApplyAsync()
    {
        var monster = await this.CreateConfigurationAsync(new LocalizedString("Captions").WithSourceKey(SourceKey)).ConfigureAwait(false);

        var cut = this._context.Render<Captions>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(Resources.CaptionsReviewTitle)));
        var rows = cut.FindAll("tbody tr");
        var row = rows.Single(r => r.TextContent.Contains("zh-CN", StringComparison.Ordinal));
        Assert.That(row.TextContent, Does.Contain(Resources.CaptionChangeKind_Missing));
        Assert.That(row.QuerySelector("input[type=checkbox]")!.HasAttribute("checked"), Is.True);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == Resources.ApplySelectedChanges).Click();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(Resources.AllLocalizationsInPlace)));
        Assert.That(cut.Markup, Does.Contain(string.Format(Resources.AppliedCaptionChanges, rows.Count)));
        using var context = this._persistenceContextProvider.CreateNewContext();
        var storedMonster = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single().Monsters.Single();
        Assert.That(storedMonster.Designation.GetOwnTranslation(CultureInfo.GetCultureInfo("zh-CN")), Is.EqualTo("配置名称"));
        Assert.That(storedMonster.Designation.IsUnchangedSinceSourceStamp, Is.True);
    }

    /// <summary>
    /// If built-in captions of an already linked configuration are not linked yet, e.g. because an update added their sources,
    /// the page offers to link them, and shows their changes afterwards.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task LinkedWithUnlinkedBuiltInCaptions_OffersLinkingAsync()
    {
        await this.CreateConfigurationAsync(
            Resources.ResourceManager.GetLocalizedString(nameof(Resources.Captions)),
            (CaptionsPageTestInitialization.MonsterId, new LocalizedString("Captions"))).ConfigureAwait(false);

        var cut = this._context.Render<Captions>();

        // The page is shown first, while the check for linkable captions is running in the background.
        cut.WaitForState(() => cut.Markup.Contains(Resources.CaptionsLinkableTitle, StringComparison.Ordinal), TimeSpan.FromSeconds(30));
        Assert.That(cut.Markup, Does.Contain($"{nameof(MonsterDefinition)} (1)"));
        Assert.That(cut.Markup, Does.Not.Contain(Resources.AllLocalizationsInPlace));

        cut.FindAll("button").First(b => b.TextContent.Trim() == Resources.LinkBuiltInCaptions).Click();

        cut.WaitForState(() => cut.Markup.Contains(Resources.CaptionsReviewTitle, StringComparison.Ordinal), TimeSpan.FromSeconds(30));
        Assert.That(cut.Markup, Does.Not.Contain(Resources.CaptionsLinkableTitle));
        Assert.That(cut.Markup, Does.Contain(string.Format(Resources.LinkedBuiltInCaptions, 1, 0)));
    }

    /// <summary>
    /// Selecting all includes customized text, respects both filters, and does not save until applied.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task SelectAll_RespectsFiltersAndRequiresApplyAsync()
    {
        var designation = new LocalizedString("Captions||zh-CN=Custom Chinese").WithSourceKey(SourceKey);
        await this.CreateConfigurationAsync(designation).ConfigureAwait(false);
        var cut = this._context.Render<Captions>();
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(Resources.CaptionsReviewTitle)));
        await cut.FindAll("button").Single(b => b.TextContent.Trim() == Resources.SelectNone)
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs())
            .ConfigureAwait(false);

        await cut.FindAll("select")[0].ChangeAsync("zh-CN").ConfigureAwait(false);
        await cut.FindAll("select")[1].ChangeAsync(nameof(CaptionChangeKind.Customized)).ConfigureAwait(false);
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1));
        await cut.FindAll("button").Single(b => b.TextContent.Trim() == Resources.SelectAll)
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs())
            .ConfigureAwait(false);
        Assert.That(cut.Find("tbody input").HasAttribute("checked"), Is.True);

        await cut.FindAll("select")[0].ChangeAsync(string.Empty).ConfigureAwait(false);
        await cut.FindAll("select")[1].ChangeAsync(string.Empty).ConfigureAwait(false);
        Assert.That(cut.FindAll("tbody input[checked]"), Has.Count.EqualTo(1));
        using (var context = this._persistenceContextProvider.CreateNewContext())
        {
            var monster = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single().Monsters.Single();
            Assert.That(monster.Designation.GetOwnTranslation(CultureInfo.GetCultureInfo("zh-CN")), Is.EqualTo("Custom Chinese"));
        }

        await cut.FindAll("button").Single(b => b.TextContent.Trim() == Resources.ApplySelectedChanges)
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs())
            .ConfigureAwait(false);
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(string.Format(Resources.AppliedCaptionChanges, 1))));
        using var savedContext = this._persistenceContextProvider.CreateNewContext();
        var savedMonster = (await savedContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single().Monsters.Single();
        Assert.That(savedMonster.Designation.GetOwnTranslation(CultureInfo.GetCultureInfo("zh-CN")), Is.EqualTo("配置名称"));
    }

    /// <summary>
    /// If the reference configuration failed in a way which it remembers, e.g. because the data initialization isn't available,
    /// the check for linkable captions only logs it as debug information, as the reference configuration logged it once.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task RememberedReferenceFailure_IsNotLoggedAsWarningAsync()
    {
        var logger = new Mock<ILogger<Captions>>();
        this._context.Services.AddSingleton(logger.Object);
        this._initializationKey = "captions-page-test-unavailable";
        await this.CreateConfigurationAsync(Resources.ResourceManager.GetLocalizedString(nameof(Resources.Captions))).ConfigureAwait(false);

        var cut = this._context.Render<Captions>();

        cut.WaitForAssertion(
            () => logger.Verify(l => l.Log(LogLevel.Debug, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.Is<Exception?>(e => e is ReferenceConfigurationFailedException), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once),
            TimeSpan.FromSeconds(30));
        logger.Verify(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
    }

    private async Task<MonsterDefinition> CreateConfigurationAsync(LocalizedString designation, params (Guid Id, LocalizedString Designation)[] additionalMonsters)
    {
        using var context = this._persistenceContextProvider.CreateNewContext();
        var configuration = context.CreateNew<GameConfiguration>();
        var monster = context.CreateNew<MonsterDefinition>();
        monster.Designation = designation;
        configuration.Monsters.Add(monster);
        foreach (var (id, additionalDesignation) in additionalMonsters)
        {
            var additionalMonster = context.CreateNew<MonsterDefinition>();
            ((IIdentifiable)additionalMonster).Id = id;
            additionalMonster.Designation = additionalDesignation;
            configuration.Monsters.Add(additionalMonster);
        }

        var updateState = context.CreateNew<ConfigurationUpdateState>();
        updateState.InitializationKey = this._initializationKey;
        await context.SaveChangesAsync().ConfigureAwait(false);
        return monster;
    }
}
