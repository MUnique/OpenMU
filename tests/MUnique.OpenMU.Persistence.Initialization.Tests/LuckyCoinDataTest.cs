// <copyright file="LuckyCoinDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.LuckyCoins;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the data of the lucky coin and the NPC Delgado.
/// </summary>
[TestFixture]
internal class LuckyCoinDataTest
{
    private const short DelgadoNumber = 478;

    /// <summary>
    /// Tests that a new season 6 database contains the lucky coin, the attribute of the registered coins,
    /// and that Delgado opens the lucky coin dialog.
    /// </summary>
    [Test]
    public async Task NewDatabaseContainsLuckyCoinAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        AssertLuckyCoinData(gameConfiguration);
    }

    /// <summary>
    /// Tests that the data source adds the lucky coin data to a database which was created before it existed.
    /// Installing it twice doesn't add anything twice.
    /// </summary>
    [Test]
    public async Task DataSourceAddsLuckyCoinToExistingDatabaseAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await InitializeAsync(provider).ConfigureAwait(false);
        var plugInId = typeof(LuckyCoinFeaturePlugIn).GUID;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            configuration.Items.Where(IsLuckyCoin).ToList().ForEach(item => configuration.Items.Remove(item));
            configuration.Attributes.Where(a => a.Id == Stats.RegisteredLuckyCoins.Id).ToList().ForEach(a => configuration.Attributes.Remove(a));
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await PlugInDataTestHelper.RemoveInstallationAsync(provider, plugInId).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.InstallAsync(plugInId).ConfigureAwait(false);
        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        AssertLuckyCoinData(verifyConfiguration);
    }

    /// <summary>
    /// Tests that installing the data source keeps customized existing rows and their fixed identity.
    /// </summary>
    [Test]
    public async Task DataSourceAdoptsExistingRowsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await InitializeAsync(provider).ConfigureAwait(false);
        var plugInId = typeof(LuckyCoinFeaturePlugIn).GUID;
        Guid itemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var coin = configuration.Items.Single(IsLuckyCoin);
            coin.Name = "My lucky coin";
            coin.Durability = 123;
            itemId = coin.GetId();
            configuration.Attributes.Single(a => a.Id == Stats.RegisteredLuckyCoins.Id).Description = "Custom description";
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await PlugInDataTestHelper.RemoveInstallationAsync(provider, plugInId).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var adoptedCoin = verifyConfiguration.Items.Single(IsLuckyCoin);
        Assert.That(adoptedCoin.GetId(), Is.EqualTo(itemId));
        Assert.That(adoptedCoin.Name.Value, Is.EqualTo("My lucky coin"));
        Assert.That(adoptedCoin.Durability, Is.EqualTo(123));
        Assert.That(verifyConfiguration.Attributes.Count(a => a.Id == Stats.RegisteredLuckyCoins.Id), Is.EqualTo(1));
        Assert.That(verifyConfiguration.Attributes.Single(a => a.Id == Stats.RegisteredLuckyCoins.Id).Description, Is.EqualTo("Custom description"));
    }

    /// <summary>
    /// Tests that the update fixes a missing Delgado window.
    /// </summary>
    [Test]
    public async Task UpdateFixesUndefinedNpcWindowAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        gameConfiguration.Monsters.Single(m => m.Number == DelgadoNumber).NpcWindow = NpcWindow.Undefined;

        await new AddLuckyCoinUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(gameConfiguration.Monsters.Single(m => m.Number == DelgadoNumber).NpcWindow, Is.EqualTo(NpcWindow.DelgadoLuckyCoinRegistration));
    }

    /// <summary>
    /// Tests that the update keeps another window which a server owner configured for Delgado.
    /// </summary>
    [Test]
    public async Task UpdateKeepsCustomizedNpcWindowAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var delgado = gameConfiguration.Monsters.Single(m => m.Number == DelgadoNumber);
        delgado.NpcWindow = NpcWindow.Merchant;

        await new AddLuckyCoinUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(delgado.NpcWindow, Is.EqualTo(NpcWindow.Merchant));
    }

    /// <summary>
    /// Tests that resetting restores the default values and keeps the identity of the owned rows.
    /// </summary>
    [Test]
    public async Task ResetRestoresDefaultsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await InitializeAsync(provider).ConfigureAwait(false);
        var plugInId = typeof(LuckyCoinFeaturePlugIn).GUID;
        Guid itemId;
        string? defaultDescription;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var coin = configuration.Items.Single(IsLuckyCoin);
            var registration = configuration.Attributes.Single(a => a.Id == Stats.RegisteredLuckyCoins.Id);
            defaultDescription = registration.Description;
            coin.Name = "My lucky coin";
            coin.Durability = 123;
            itemId = coin.GetId();
            registration.Description = "Custom description";
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.ResetAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var resetCoin = verifyConfiguration.Items.Single(IsLuckyCoin);
        Assert.That(resetCoin.GetId(), Is.EqualTo(itemId));
        Assert.That(resetCoin.Name.ValueInNeutralLanguage, Is.EqualTo("Lucky Coin"));
        Assert.That(resetCoin.Durability, Is.EqualTo(255));
        Assert.That(verifyConfiguration.Attributes.Single(a => a.Id == Stats.RegisteredLuckyCoins.Id).Description, Is.EqualTo(defaultDescription));
        AssertLuckyCoinData(verifyConfiguration);
    }

    private static bool IsLuckyCoin(ItemDefinition item) => item is { Group: 14, Number: 100 };

    private static void AssertLuckyCoinData(GameConfiguration gameConfiguration)
    {
        var coin = gameConfiguration.Items.Single(IsLuckyCoin);
        Assert.That(coin.Durability, Is.EqualTo(255));
        Assert.That(coin.Name.ValueInNeutralLanguage, Is.EqualTo("Lucky Coin"));
        Assert.That(gameConfiguration.Attributes.Count(a => a.Id == Stats.RegisteredLuckyCoins.Id), Is.EqualTo(1));
        Assert.That(gameConfiguration.Monsters.Single(m => m.Number == DelgadoNumber).NpcWindow, Is.EqualTo(NpcWindow.DelgadoLuckyCoinRegistration));
    }

    private static async Task InitializeAsync(InMemoryPersistenceContextProvider provider)
    {
        var dataInitialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateSeason6ConfigurationAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await InitializeAsync(provider).ConfigureAwait(false);

        var context = provider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
