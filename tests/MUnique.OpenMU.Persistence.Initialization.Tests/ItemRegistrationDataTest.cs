// <copyright file="ItemRegistrationDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns.ItemRegistration;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the attribute data of the item registration feature.
/// </summary>
[TestFixture]
internal class ItemRegistrationDataTest
{
    /// <summary>
    /// Tests that a new season 6 database contains both attributes with their fixed IDs.
    /// </summary>
    [Test]
    public async Task NewDatabaseContainsAttributesAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();

        AssertAttributes(configuration);
    }

    /// <summary>
    /// Tests that the data source adds missing attributes to an existing database and does not duplicate them.
    /// </summary>
    [Test]
    public async Task DataSourceAddsAttributesToExistingDatabaseAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var plugInId = typeof(ItemRegistrationFeaturePlugIn).GUID;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var ids = new[] { Stats.RegisteredRenas.Id, Stats.TotalRegisteredRenas.Id };
            configuration.Attributes.Where(attribute => ids.Contains(attribute.Id)).ToList().ForEach(attribute => configuration.Attributes.Remove(attribute));
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await PlugInDataTestHelper.RemoveInstallationAsync(provider, plugInId).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.InstallAsync(plugInId).ConfigureAwait(false);
        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        AssertAttributes(verifyConfiguration);
    }

    /// <summary>
    /// Tests that the data source applies to 0.95d, because the Golden Archer NPC was introduced in version 0.94.
    /// The attributes exist as core rows in that version and are adopted by the data source.
    /// </summary>
    [Test]
    public async Task Version095dInstallsAndOwnsAttributesAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new Version095d.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var plugInId = typeof(ItemRegistrationFeaturePlugIn).GUID;

        Assert.That(configuration.Monsters.Any(monster => monster.Number == 236), Is.True);
        AssertAttributes(configuration);
        Assert.That(
            (await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Any(installation => installation.PlugInId == plugInId),
            Is.True);
        var ownedRows = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false))
            .Where(entry => entry.PlugInId == plugInId)
            .ToList();
        Assert.That(ownedRows, Has.Count.EqualTo(2));
        Assert.That(ownedRows.All(entry => entry.IsAdopted), Is.True);
    }

    /// <summary>
    /// Tests that resetting restores the default texts and keeps the fixed IDs.
    /// </summary>
    [Test]
    public async Task ResetRestoresDefaultTextsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var plugInId = typeof(ItemRegistrationFeaturePlugIn).GUID;
        string? defaultDesignation;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var attribute = configuration.Attributes.Single(a => a.Id == Stats.RegisteredRenas.Id);
            defaultDesignation = attribute.Designation;
            attribute.Designation = "Custom";
            attribute.Description = "Custom description";
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.ResetAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var reset = verifyConfiguration.Attributes.Single(a => a.Id == Stats.RegisteredRenas.Id);
        Assert.That(reset.Designation, Is.EqualTo(defaultDesignation));
        Assert.That(reset.Description, Is.EqualTo(Stats.RegisteredRenas.Description));
        AssertAttributes(verifyConfiguration);
    }

    private static void AssertAttributes(GameConfiguration configuration)
    {
        Assert.That(configuration.Attributes.Count(attribute => attribute.Id == Stats.RegisteredRenas.Id), Is.EqualTo(1));
        Assert.That(configuration.Attributes.Count(attribute => attribute.Id == Stats.TotalRegisteredRenas.Id), Is.EqualTo(1));
        Assert.That(configuration.Attributes.Single(attribute => attribute.Id == Stats.RegisteredRenas.Id).Designation, Is.Not.Null);
        Assert.That(configuration.Attributes.Single(attribute => attribute.Id == Stats.TotalRegisteredRenas.Id).Designation, Is.Not.Null);
    }
}
