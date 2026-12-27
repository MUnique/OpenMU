// <copyright file="PlugInDataApplicabilityTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Gens;
using MUnique.OpenMU.GameLogic.LuckyCoins;
using MUnique.OpenMU.GameLogic.PlugIns.ItemRegistration;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.GameLogic.PlugIns.WanderingMerchants;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests which plug-in data sources apply to each supported data initialization.
/// </summary>
[TestFixture]
internal class PlugInDataApplicabilityTest
{
    private static readonly Guid[] SeasonSixPlugIns =
    [
        typeof(LuckyCoinFeaturePlugIn).GUID,
        typeof(ItemRegistrationFeaturePlugIn).GUID,
        typeof(WanderingMerchantsPlugIn).GUID,
        typeof(GensFeaturePlugIn).GUID,
        typeof(MossMerchantPlugIn).GUID,
    ];

    /// <summary>
    /// Tests that a new season 6 database installs all season 6 data sources.
    /// </summary>
    [Test]
    public async Task SeasonSixInstallsAllDataSourcesAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);

        await AssertInstalledAsync(provider, SeasonSixPlugIns).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that a new 0.75 database installs only the wandering merchants data.
    /// </summary>
    [Test]
    public async Task Version075InstallsOnlyWanderingMerchantsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new Version075.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);

        await AssertInstalledAsync(provider, typeof(WanderingMerchantsPlugIn).GUID).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that a new 0.95d database installs wandering merchants and item registration data.
    /// </summary>
    [Test]
    public async Task Version095dInstallsWanderingMerchantsAndItemRegistrationAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new Version095d.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);

        await AssertInstalledAsync(
            provider,
            typeof(WanderingMerchantsPlugIn).GUID,
            typeof(ItemRegistrationFeaturePlugIn).GUID).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that a new 0.97k database installs wandering merchants and item registration data.
    /// </summary>
    [Test]
    public async Task Version097kInstallsWanderingMerchantsAndItemRegistrationAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new Version097k.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);

        await AssertInstalledAsync(
            provider,
            typeof(WanderingMerchantsPlugIn).GUID,
            typeof(ItemRegistrationFeaturePlugIn).GUID).ConfigureAwait(false);
    }

    private static async Task AssertInstalledAsync(IPersistenceContextProvider provider, params Guid[] expectedPlugInIds)
    {
        using var context = provider.CreateNewContext();
        var installations = await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false);
        Assert.That(installations.Select(installation => installation.PlugInId), Is.EquivalentTo(expectedPlugInIds));
    }
}
