// <copyright file="MossMerchantRewardsSectionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using System.Threading;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.GameLogic.Properties;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Tests for the <see cref="MossMerchantRewardsSection"/> of the moss merchant plug-in configuration.
/// </summary>
[TestFixture]
public class MossMerchantRewardsSectionTests
{
    private BunitContext _context = null!;

    /// <summary>
    /// Creates the test context with the services which the section and its reward table need.
    /// </summary>
    [SetUp]
    public void Setup()
    {
        this._context = new BunitContext();
        this._context.JSInterop.Mode = JSRuntimeMode.Loose;
        this._context.Services.AddLogging();
        this._context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();

        var dataSource = new Mock<IDataSource<GameConfiguration>>();
        dataSource.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new GameConfiguration());
        dataSource.Setup(s => s.GetAll<ItemDefinition>()).Returns([]);
        this._context.Services.AddSingleton(dataSource.Object);
    }

    /// <summary>
    /// Releases the renderer.
    /// </summary>
    [TearDown]
    public void Teardown() => this._context.Dispose();

    /// <summary>
    /// Tests that the section is collapsed by default and still renders the price and the reward editor.
    /// </summary>
    [Test]
    public void IsCollapsedByDefault()
    {
        var configuration = new MossMerchantConfiguration { RewardGroups = [] };

        var cut = this._context.Render<MossMerchantRewardsSection>(parameters => parameters
            .Add(p => p.Configuration, configuration)
            .AddCascadingValue<IContext>(Mock.Of<IContext>()));

        var details = cut.Find("details");
        Assert.That(details.HasAttribute("open"), Is.False);
        Assert.That(details.TextContent, Does.Contain(PlugInResources.MossMerchantConfiguration_Editor_Caption));
        Assert.That(cut.FindAll("#moss-merchant-price"), Has.Count.EqualTo(1));
        Assert.That(cut.Markup, Does.Contain(PlugInResources.MossMerchantConfiguration_RewardGroups_Caption));
    }
}
