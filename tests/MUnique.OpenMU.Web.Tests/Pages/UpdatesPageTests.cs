// <copyright file="UpdatesPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Globalization;
using System.Threading;
using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Tests for the dependencies between the updates on the <see cref="Updates"/> page.
/// </summary>
[TestFixture]
[NonParallelizable]
public class UpdatesPageTests
{
    private const string InitializationKey = "test";

    private BunitContext _context = null!;

    private CultureInfo _previousUiCulture = null!;

    /// <summary>
    /// Sets up the test context.
    /// </summary>
    [SetUp]
    public void Setup()
    {
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        this._context = new BunitContext();
        this._context.ComponentFactories.AddStub<MUnique.OpenMU.Web.Shared.Components.Breadcrumb>();
    }

    /// <summary>
    /// Restores the culture and disposes the test context.
    /// </summary>
    [TearDown]
    public void Teardown()
    {
        this._context.Dispose();
        CultureInfo.CurrentUICulture = this._previousUiCulture;
    }

    /// <summary>
    /// Clearing an update clears the ones which need it, directly or not, and selecting one of them again selects
    /// everything it needs. The others keep their selection.
    /// </summary>
    [Test]
    public void SelectionFollowsDependencies()
    {
        var rules = Update("rules", 1);
        var items = Update("items", 2, dependsOn: rules.Key);
        var moreItems = Update("more items", 3, dependsOn: items.Key);
        var other = Update("other", 4);
        var cut = this.RenderPage(null, rules, items, moreItems, other);

        CheckBox(cut, rules).Change(false);
        Assert.That(new[] { rules, items, moreItems, other }.Select(update => IsChecked(cut, update)), Is.EqualTo(new[] { false, false, false, true }));

        CheckBox(cut, items).Change(true);
        Assert.That(new[] { rules, items, moreItems, other }.Select(update => IsChecked(cut, update)), Is.EqualTo(new[] { true, true, false, true }));
    }

    /// <summary>
    /// A needed update tells by which ones it's needed, and can't be skipped before them.
    /// </summary>
    [Test]
    public void NeededUpdateCannotBeSkipped()
    {
        var rules = Update("rules", 1);
        var items = Update("items", 2, dependsOn: rules.Key);
        var cut = this.RenderPage(null, rules, items);

        Assert.That(Card(cut, rules).TextContent, Does.Contain(string.Format(Resources.UpdateNeededBy, "items")));
        Assert.That(SkipButton(cut, rules).HasAttribute("disabled"), Is.True);
        Assert.That(SkipButton(cut, items).HasAttribute("disabled"), Is.False);

        SkipButton(cut, items).Click();
        cut.WaitForAssertion(() => Assert.That(SkipButton(cut, rules).HasAttribute("disabled"), Is.False));
    }

    /// <summary>
    /// An optional update which a required one needs can't be deselected, because the required one is always applied.
    /// </summary>
    [Test]
    public void UpdateNeededByRequiredOneCannotBeDeselected()
    {
        var optional = Update("optional", 1);
        var required = Update("required", 2, isMandatory: true, dependsOn: optional.Key);
        var cut = this.RenderPage(null, optional, required);

        Assert.That(CheckBox(cut, optional).HasAttribute("disabled"), Is.True);
        Assert.That(IsChecked(cut, optional), Is.True);
    }

    /// <summary>
    /// A new version of an installed update isn't needed by the ones which work with the installed version.
    /// </summary>
    [Test]
    public void InstalledVersionIsSufficient()
    {
        var rules = Update("rules", 1, version: 2);
        var items = Update("items", 2, dependsOn: rules.Key);
        var cut = this.RenderPage(rules, rules, items);

        CheckBox(cut, rules).Change(false);

        Assert.That(IsChecked(cut, items), Is.True);
        Assert.That(SkipButton(cut, rules).HasAttribute("disabled"), Is.False);
    }

    private static IConfigurationUpdatePlugIn Update(string name, int day, int version = 1, bool isMandatory = false, Guid? dependsOn = null)
    {
        var date = new DateTime(2026, 4, day, 0, 0, 0, DateTimeKind.Utc);
        var update = new Mock<IConfigurationUpdatePlugIn>();
        update.Setup(u => u.Key).Returns(Guid.NewGuid());
        update.Setup(u => u.Name).Returns(name);
        update.Setup(u => u.Description).Returns(string.Empty);
        update.Setup(u => u.DataInitializationKey).Returns(InitializationKey);
        update.Setup(u => u.IsMandatory).Returns(isMandatory);
        update.Setup(u => u.Version).Returns(version);
        update.Setup(u => u.CreatedAt).Returns(date);
        update.Setup(u => u.UpdatedAt).Returns(date);
        update.Setup(u => u.DependsOn).Returns(dependsOn is { } key ? [new UpdateDependency(key)] : []);
        return update.Object;
    }

    private static IElement CheckBox(IRenderedComponent<Updates> cut, IConfigurationUpdatePlugIn update) => cut.Find($"#update-{update.Key}");

    private static bool IsChecked(IRenderedComponent<Updates> cut, IConfigurationUpdatePlugIn update) => CheckBox(cut, update).HasAttribute("checked");

    private static IElement Card(IRenderedComponent<Updates> cut, IConfigurationUpdatePlugIn update) => CheckBox(cut, update).Closest(".alert")!;

    private static IElement SkipButton(IRenderedComponent<Updates> cut, IConfigurationUpdatePlugIn update)
        => Card(cut, update).QuerySelectorAll("button").Single(button => button.TextContent.Trim() == Resources.SkipUpdate);

    private IRenderedComponent<Updates> RenderPage(IConfigurationUpdatePlugIn? installedInVersionOne, params IConfigurationUpdatePlugIn[] updates)
    {
        var provider = new InMemoryPersistenceContextProvider();
        using (var context = provider.CreateNewContext())
        {
            _ = context.CreateNew<GameConfiguration>();
            context.CreateNew<ConfigurationUpdateState>().InitializationKey = InitializationKey;
            if (installedInVersionOne is not null)
            {
                var entry = context.CreateNew<ConfigurationUpdate>();
                entry.Key = installedInVersionOne.Key;
                entry.Version = 1;
                entry.InstalledAt = DateTime.UtcNow;
            }
        }

        var plugInManager = new PlugInManager(null, NullLoggerFactory.Instance, null, null);
        foreach (var update in updates)
        {
            plugInManager.RegisterPlugInAtPlugInPoint(update);
        }

        var database = new Mock<IMigratableDatabaseContextProvider>();
        database.Setup(p => p.CanConnectToDatabaseAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        database.Setup(p => p.DatabaseExistsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        database.Setup(p => p.IsDatabaseUpToDateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        database.Setup(p => p.CreateNewContext()).Returns(provider.CreateNewContext);
        database.Setup(p => p.CreateNewConfigurationContext()).Returns(provider.CreateNewConfigurationContext);
        this._context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        this._context.Services.AddSingleton(new SetupService(database.Object, plugInManager));
        this._context.Services.AddSingleton(new DataUpdateService(provider, plugInManager));

        var cut = this._context.Render<Updates>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("input[type=checkbox]"), Has.Count.EqualTo(updates.Length)));
        return cut;
    }
}
