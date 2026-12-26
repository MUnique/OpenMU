// <copyright file="EditItemDropsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Globalization;
using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Components.ItemDrops;
using MUnique.OpenMU.Web.AdminPanel.Operations.Drops;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the <see cref="EditItemDrops"/> page.
/// </summary>
[TestFixture]
[NonParallelizable]
public class EditItemDropsTests
{
    private BunitContext _context = null!;

    private CultureInfo _previousUiCulture = null!;

    private BasicModel.GameConfiguration _configuration = null!;

    private BasicModel.GameMapDefinition _map = null!;

    private Mock<IContext> _persistenceContext = null!;

    private Mock<IModalService> _modalService = null!;

    /// <summary>
    /// Sets up the page with one map.
    /// </summary>
    [SetUp]
    public void Setup()
    {
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");

        this._configuration = new BasicModel.GameConfiguration();
        this._map = new BasicModel.GameMapDefinition { Id = Guid.NewGuid(), Number = 0, Name = "Lorencia" };
        this._configuration.Maps.Add(this._map);

        this._modalService = new Mock<IModalService>();
        this._persistenceContext = new Mock<IContext>();
        this._persistenceContext.Setup(c => c.CreateNew<DropItemGroup>(It.IsAny<object?[]>()))
            .Returns(() => new BasicModel.DropItemGroup());
        var dataSource = new Mock<IDataSource<GameConfiguration>>();
        dataSource.Setup(s => s.GetContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(this._persistenceContext.Object);
        dataSource.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);

        this._context = new BunitContext();
        this._context.JSInterop.Mode = JSRuntimeMode.Loose;
        this._context.Services.Configure<RequestLocalizationOptions>(options => options.AddSupportedUICultures("en"));
        this._context.Services.AddSingleton(dataSource.Object);
        this._context.Services.AddSingleton(Mock.Of<IPersistenceContextProvider>());
        this._context.Services.AddSingleton(this._modalService.Object);
        this._context.Services.AddSingleton(Mock.Of<IToastService>());
        this._context.Services.AddSingleton(Mock.Of<ILogger<EditItemDrops>>());
        this._context.Services.AddSingleton(new LoadingOverlayService());
        this._context.Services.AddSingleton(Mock.Of<ILookupController>());
        this._context.AddAdministratorAuthorization();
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
    /// A new map drop group is assigned to all maps, so that it drops without further configuration.
    /// </summary>
    [Test]
    public void AddedMapGroupIsAssignedToAllMaps()
    {
        var cut = this._context.Render<EditItemDrops>();

        cut.WaitForState(
            () => cut.FindAll("button").Any(button => button.TextContent.Contains("Add drop item group")),
            TimeSpan.FromSeconds(10));

        var addButton = cut.FindAll("button").First(button => button.TextContent.Contains("Add drop item group"));
        addButton.Click();

        // The click starts an asynchronous event handler; wait for its state change instead of
        // asserting immediately after the click.
        cut.WaitForAssertion(
            () => Assert.That(this._map.DropItemGroups, Has.Count.EqualTo(1)),
            TimeSpan.FromSeconds(10));
    }

    /// <summary>
    /// Before a changed drop group is saved, the page shows what it affects. Nothing is saved without the confirmation.
    /// </summary>
    /// <param name="isConfirmed">Whether the user confirms it.</param>
    [TestCase(true)]
    [TestCase(false)]
    public void ShowsImpactBeforeSaving(bool isConfirmed)
    {
        var reference = new Mock<IModalReference>();
        reference.SetupGet(r => r.Result).Returns(Task.FromResult(ModalResult.Ok(isConfirmed)));
        this._modalService.Setup(m => m.Show<DropChangeReview>(It.IsAny<string>(), It.IsAny<ModalParameters>())).Returns(reference.Object);
        var cut = this._context.Render<EditItemDrops>();
        cut.WaitForState(() => cut.Markup.Contains("Add drop item group"), TimeSpan.FromSeconds(10));

        cut.FindAll("button").First(button => button.TextContent.Contains("Save")).Click();
        cut.WaitForAssertion(() => this._persistenceContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once), TimeSpan.FromSeconds(10));
        this._modalService.Verify(m => m.Show<DropChangeReview>(It.IsAny<string>(), It.IsAny<ModalParameters>()), Times.Never);

        cut.FindAll("button").First(button => button.TextContent.Contains("Add drop item group")).Click();
        cut.FindAll("button").First(button => button.TextContent.Contains("Save")).Click();
        cut.WaitForAssertion(() => this._modalService.Verify(m => m.Show<DropChangeReview>(It.IsAny<string>(), It.IsAny<ModalParameters>()), Times.Once), TimeSpan.FromSeconds(10));
        cut.WaitForAssertion(() => this._persistenceContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(isConfirmed ? 2 : 1)), TimeSpan.FromSeconds(10));
    }

    /// <summary>
    /// A deleted drop group is part of the review, with the maps from which it was removed.
    /// </summary>
    [Test]
    public void ShowsImpactOfDeletedGroup()
    {
        var group = new BasicModel.DropItemGroup { Id = Guid.NewGuid(), Description = "Jewels", Chance = 0.1 };
        this._configuration.DropItemGroups.Add(group);
        this._map.DropItemGroups.Add(group);
        ModalParameters? parameters = null;
        var reference = new Mock<IModalReference>();
        reference.SetupGet(r => r.Result).Returns(Task.FromResult(ModalResult.Ok(true)));
        this._modalService.Setup(m => m.Show<DropChangeReview>(It.IsAny<string>(), It.IsAny<ModalParameters>()))
            .Returns((string _, ModalParameters shown, ModalOptions? _) =>
            {
                parameters = shown;
                return reference.Object;
            });
        var cut = this._context.Render<EditItemDrops>();
        cut.WaitForState(() => cut.Markup.Contains("Add drop item group"), TimeSpan.FromSeconds(10));

        this._configuration.DropItemGroups.Remove(group);
        this._map.DropItemGroups.Remove(group);
        cut.FindAll("button").First(button => button.TextContent.Contains("Save")).Click();
        cut.WaitForState(() => parameters is not null, TimeSpan.FromSeconds(10));

        var changes = (IReadOnlyList<(DropItemGroup Group, DropGroupUsage Usage, bool IsDeleted)>)parameters!.Single(parameter => parameter.Key == nameof(DropChangeReview.Changes)).Value!;
        Assert.That(changes, Has.Count.EqualTo(1));
        Assert.That(changes[0].IsDeleted, Is.True);
        Assert.That(changes[0].Usage.Maps, Is.EqualTo(new[] { "Lorencia" }));
    }
}
