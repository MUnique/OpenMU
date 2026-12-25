// <copyright file="EconomyPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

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
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Operations.Economy;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>
/// Tests for the <see cref="Economy"/> page.
/// </summary>
[TestFixture]
public class EconomyPageTests
{
    /// <summary>
    /// The current count replaces the sample of today, and a report with unreadable items is marked as incomplete.
    /// </summary>
    [Test]
    public async Task CurrentCountReplacesSampleOfTodayAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var repository = new Mock<IEconomyRepository>();
        repository.Setup(r => r.CountAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync(new EconomyCount(300, 40, 1, 2, [], new UnreadableItems(3, 0, 0)));
        repository.Setup(r => r.GetSamplesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new EconomySample { Date = today.AddDays(-1), InventoryZen = 111 }, new EconomySample { Date = today, InventoryZen = 222 }]);
        await using var context = CreateContext(repository.Object, Mock.Of<IToastService>());
        var page = context.Render<Economy>();
        await page.WaitForStateAsync(() => page.FindAll("#census").Count == 1).ConfigureAwait(false);
        Assert.That(page.FindAll("#trend-table td.text-end").Select(cell => cell.TextContent), Is.EqualTo(new[] { "340", "111" }));
        Assert.That(page.FindAll(".trend-hit"), Has.Count.EqualTo(2));
        Assert.That(page.Find("#partial").TextContent, Does.Contain("3"));
    }

    /// <summary>
    /// A failed count is reported once, instead of being repeated with every rendering.
    /// </summary>
    [Test]
    public async Task FailureIsReportedOnceAsync()
    {
        var toasts = new Mock<IToastService>();
        var repository = new Mock<IEconomyRepository>();
        repository.Setup(r => r.CountAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("no database"));
        await using var context = CreateContext(repository.Object, toasts.Object);
        var page = context.Render<Economy>();
        await page.WaitForStateAsync(() => toasts.Invocations.Count > 0 && page.FindAll(".spinner-border").Count == 0).ConfigureAwait(false);
        page.Render();
        toasts.Verify(service => service.ShowError(It.IsAny<string>()), Times.Once);
    }

    /// <summary>
    /// The count is shown, although the trend can't be loaded.
    /// </summary>
    [Test]
    public async Task CountIsShownWithoutTrendAsync()
    {
        var toasts = new Mock<IToastService>();
        var repository = new Mock<IEconomyRepository>();
        repository.Setup(r => r.CountAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync(new EconomyCount(300, 40, 1, 2, [], new UnreadableItems(0, 0, 0)));
        repository.Setup(r => r.GetSamplesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("no storage"));
        await using var context = CreateContext(repository.Object, toasts.Object);
        var page = context.Render<Economy>();
        await page.WaitForStateAsync(() => toasts.Invocations.Count > 0 && page.FindAll(".spinner-border").Count == 0).ConfigureAwait(false);
        Assert.That(page.FindAll("#trend-table td.text-end").Select(cell => cell.TextContent), Is.EqualTo(new[] { "340" }));
    }

    /// <summary>
    /// A failed search of an item is reported.
    /// </summary>
    [Test]
    public async Task FailedItemSearchIsReportedAsync()
    {
        var toasts = new Mock<IToastService>();
        await using var context = CreateContext(Mock.Of<IEconomyRepository>(), toasts.Object);
        var source = new Mock<IDataSource<GameConfiguration>>();
        source.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("no configuration"));
        context.Services.AddSingleton(source.Object);
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("economy?view=items");
        var page = context.Render<Economy>();
        await page.InvokeAsync(() => page.FindComponent<MUnique.OpenMU.Web.Shared.Components.SearchInput>().Instance.ValueChanged.InvokeAsync("bless")).ConfigureAwait(false);
        toasts.Verify(service => service.ShowError(It.IsAny<string>()), Times.Once);
    }

    /// <summary>
    /// A failed count can be repeated without loading the page again.
    /// </summary>
    [Test]
    public async Task FailedCountCanBeRepeatedAsync()
    {
        var repository = new Mock<IEconomyRepository>();
        repository.SetupSequence(r => r.CountAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("no database"))
            .ReturnsAsync(new EconomyCount(300, 40, 1, 2, [], new UnreadableItems(0, 0, 0)));
        repository.Setup(r => r.GetSamplesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = CreateContext(repository.Object, Mock.Of<IToastService>());
        var page = context.Render<Economy>();
        await page.WaitForStateAsync(() => page.FindAll("#retry").Count == 1).ConfigureAwait(false);
        await page.Find("#retry").ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        Assert.That(page.FindAll("#census"), Has.Count.EqualTo(1));
        Assert.That(page.FindAll("#retry"), Is.Empty);
    }

    /// <summary>
    /// The total money is shown when the selected jewel was removed from the configuration.
    /// </summary>
    [Test]
    public async Task RemovedJewelIsNotSelectedAnymoreAsync()
    {
        var repository = new Mock<IEconomyRepository>();
        repository.Setup(r => r.CountAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync(new EconomyCount(300, 40, 1, 2, [], new UnreadableItems(0, 0, 0)));
        repository.Setup(r => r.GetSamplesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await using var context = CreateContext(repository.Object, Mock.Of<IToastService>(), "Jewel of Bless");
        var now = DateTimeOffset.UtcNow;
        var time = new Mock<TimeProvider>();
        time.Setup(t => t.GetUtcNow()).Returns(() => now);
        context.Services.AddSingleton(time.Object);
        var page = context.Render<Economy>();
        await page.WaitForStateAsync(() => page.FindAll("#census").Count == 1).ConfigureAwait(false);
        await page.Find("#measure").ChangeAsync(new ChangeEventArgs { Value = "14-13" }).ConfigureAwait(false);
        Assert.That(page.Find("#trend-table td.text-end").TextContent, Is.EqualTo("0"));
        (await context.Services.GetRequiredService<IDataSource<GameConfiguration>>().GetOwnerAsync(Guid.Empty, default).ConfigureAwait(false)).Items.Clear();
        now = now.AddMinutes(6);
        await page.Find("#refresh").ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        Assert.That(page.FindAll("#measure option"), Has.Count.EqualTo(1));
        Assert.That(page.Find("#trend-table td.text-end").TextContent, Is.EqualTo("340"));
    }

    /// <summary>
    /// When another item is selected while the holders of the first one are loaded, only the ones of the last one are shown.
    /// </summary>
    [Test]
    public async Task LastSelectedItemIsShownAsync()
    {
        var first = new TaskCompletionSource<StoredItemPage>();
        var repository = new Mock<IEconomyRepository>();
        repository.SetupSequence(r => r.FindItemsAsync(It.IsAny<Guid>(), It.IsAny<byte>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<StoredItemPage>(first.Task))
            .ReturnsAsync(new StoredItemPage([], 0, 0));
        await using var context = CreateContext(repository.Object, Mock.Of<IToastService>(), "Jewel of Bless", "Jewel of Soul");
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("economy?view=items");
        var page = context.Render<Economy>();
        var bless = await SelectItemAsync(page, "bless").ConfigureAwait(false);
        await (await SelectItemAsync(page, "soul").ConfigureAwait(false)).ConfigureAwait(false);
        Assert.That(page.Find("h2").TextContent, Is.EqualTo("Jewel of Soul"));
        first.SetResult(new StoredItemPage([], 0, 0));
        await bless.ConfigureAwait(false);
        Assert.That(page.Find("h2").TextContent, Is.EqualTo("Jewel of Soul"));
        Assert.That(page.FindAll(".spinner-border"), Is.Empty);
    }

    /// <summary>
    /// The page tells if not all items in more than one place are shown.
    /// </summary>
    [Test]
    public async Task IncompleteListOfPlacesIsMarkedAsync()
    {
        var id = Guid.NewGuid();
        var places = new[] { ItemPlace.Inventory, ItemPlace.Waiting }.Select(place => new StoredItem(id, Guid.Empty, "test1", "test1Dk", place, 0, 0, 1, false, 0, [], [])).ToList();
        var repository = new Mock<IEconomyRepository>();
        repository.Setup(r => r.FindDuplicatesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DuplicateScan(places, 150, [], 0, new UnreadableItems(0, 0, 0)));
        await using var context = CreateContext(repository.Object, Mock.Of<IToastService>());
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("economy?view=duplicates");
        var page = context.Render<Economy>();
        await page.Find("#scan").ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        Assert.That(page.FindAll("#several-places tr"), Has.Count.EqualTo(2));
        Assert.That(page.Find("#several-places-limit").TextContent, Does.Contain(" 1 ").And.Contain("150"));
    }

    private static async Task<Task> SelectItemAsync(IRenderedComponent<Economy> page, string text)
    {
        await page.InvokeAsync(() => page.FindComponent<MUnique.OpenMU.Web.Shared.Components.SearchInput>().Instance.ValueChanged.InvokeAsync(text)).ConfigureAwait(false);
        return page.Find("#matches button").ClickAsync(new MouseEventArgs());
    }

    private static BunitContext CreateContext(IEconomyRepository repository, IToastService toasts, params string[] jewels)
    {
        var context = new BunitContext();
        var persistence = new InMemoryPersistenceContextProvider();
        var source = new Mock<IDataSource<GameConfiguration>>();
        using (var setup = persistence.CreateNewContext())
        {
            var configuration = setup.CreateNew<GameConfiguration>();
            foreach (var name in jewels)
            {
                var item = setup.CreateNew<ItemDefinition>();
                (item.Group, item.Number, item.Name, item.DropsFromMonsters) = (14, (short)(13 + configuration.Items.Count), name, true);
                configuration.Items.Add(item);
            }

            source.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(configuration);
        }

        context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        context.Services.AddSingleton(toasts);
        context.Services.AddScoped<NavigationHistory>();
        context.Services.AddSingleton<IPersistenceContextProvider>(persistence);
        context.Services.AddSingleton(source.Object);
        context.Services.AddSingleton(repository);
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddSingleton(AdminOperationTestServices.CreateExecutor());
        context.Services.AddSingleton<EconomyCensusCache>();
        context.Services.AddSingleton<DuplicateScanCache>();
        context.Services.AddSingleton<EconomyCounter>();
        context.Services.AddSingleton<EconomyOperations>();
        context.Services.AddSingleton(Mock.Of<ILoginServer>());
        context.Services.AddSingleton(Mock.Of<IServerProvider>());
        context.Services.AddSingleton<OfflineAccountGuard>();
        context.Services.AddSingleton<CharacterReadOperations>();
        return context;
    }
}
