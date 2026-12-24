// <copyright file="EconomyPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Threading;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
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
        context.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("economy?view=items");
        var page = context.Render<Economy>();
        await page.InvokeAsync(() => page.FindComponent<MUnique.OpenMU.Web.Shared.Components.SearchInput>().Instance.ValueChanged.InvokeAsync("bless")).ConfigureAwait(false);
        toasts.Verify(service => service.ShowError(It.IsAny<string>()), Times.Once);
    }

    private static BunitContext CreateContext(IEconomyRepository repository, IToastService toasts)
    {
        var context = new BunitContext();
        var persistence = new InMemoryPersistenceContextProvider();
        var source = new Mock<IDataSource<GameConfiguration>>();
        using (var setup = persistence.CreateNewContext())
        {
            source.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(setup.CreateNew<GameConfiguration>());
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
        context.Services.AddSingleton<EconomyCounter>();
        context.Services.AddSingleton<EconomyOperations>();
        context.Services.AddSingleton(Mock.Of<ILoginServer>());
        context.Services.AddSingleton(Mock.Of<IServerProvider>());
        context.Services.AddSingleton<OfflineAccountGuard>();
        context.Services.AddSingleton<CharacterReadOperations>();
        return context;
    }
}
