// <copyright file="NewDatabaseInitializationTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that a new database marks the configuration updates as installed and installs the data of active plug-ins.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class NewDatabaseInitializationTest
{
    /// <summary>
    /// OpenMU's own Rena update is marked as installed without adding the item a second time, and the data of the
    /// active Moss Merchant plug-in is installed and registered.
    /// </summary>
    [Test]
    public async Task UpdatesAreMarkedAndPlugInDataIsInstalledAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        using var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var updates = (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).ToList();
        var installations = (await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).ToList();
        var ownership = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).ToList();

        Assert.That(gameConfiguration.Items.Count(item => item.Group == 14 && item.Number == 21), Is.EqualTo(1), "the Rena item, once");
        Assert.That(updates.Single(update => update.Key == typeof(AddRenaItemUpdatePlugIn).GUID).InstalledAt, Is.Not.Null);

        Assert.That(installations.Single(installation => installation.PlugInId == typeof(MossMerchantPlugIn).GUID).DataVersion, Is.EqualTo(1));
        Assert.That(ownership.Where(entry => entry.PlugInId == typeof(MossMerchantPlugIn).GUID), Is.Not.Empty);
        Assert.That(gameConfiguration.Monsters.Single(monster => monster.Number == 492).MerchantStore, Is.Not.Null);
    }
}
