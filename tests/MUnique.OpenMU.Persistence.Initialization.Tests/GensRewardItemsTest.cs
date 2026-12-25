// <copyright file="GensRewardItemsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Gens;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests for the data of the gens feature.
/// </summary>
[TestFixture]
internal class GensRewardItemsTest
{
    private static readonly short[] CaseNumbers = [141, 142, 143, 144];

    /// <summary>
    /// Tests that a new season 6 database has the jewellery cases, which give a jewel or money.
    /// </summary>
    [Test]
    public async Task NewDatabaseHasTheJewelleryCasesAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        AssertCases(gameConfiguration);
    }

    /// <summary>
    /// Tests that the data source adds the jewellery cases to an existing database and keeps an adopted case.
    /// </summary>
    [Test]
    public async Task ExistingDatabaseAdoptsCaseAndRestoresDropGroupsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await InitializeAsync(provider, new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory())).ConfigureAwait(false);
        var plugInId = typeof(GensFeaturePlugIn).GUID;
        Guid itemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var item = configuration.Items.Single(definition => definition.Group == 14 && definition.Number == 141);
            item.Name = "Custom case";
            item.DropItems.Clear();
            itemId = item.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await PlugInDataTestHelper.RemoveInstallationAsync(provider, plugInId).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.InstallAsync(plugInId).ConfigureAwait(false);
        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var adopted = verifyConfiguration.Items.Single(definition => definition.Group == 14 && definition.Number == 141);
        Assert.That(adopted.GetId(), Is.EqualTo(itemId));
        Assert.That(adopted.Name.Value, Is.EqualTo("Custom case"));
        AssertCases(verifyConfiguration);
    }

    /// <summary>
    /// Tests that deleting and reinstalling the gens data restores the same rows.
    /// </summary>
    [Test]
    public async Task DeleteAndReinstallRestoresDataAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await InitializeAsync(provider, new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory())).ConfigureAwait(false);
        var plugInId = typeof(GensFeaturePlugIn).GUID;
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());

        await service.DeleteAsync(plugInId).ConfigureAwait(false);

        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.Items.Any(definition => definition.Group == 14 && CaseNumbers.Contains(definition.Number)), Is.False);
            Assert.That(configuration.Monsters.Any(monster => monster.Number is 543 or 544), Is.False);
        }

        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        AssertCases(verifyConfiguration);
        Assert.That(verifyConfiguration.Monsters.Count(monster => monster.Number is 543 or 544), Is.EqualTo(2));
    }

    /// <summary>
    /// Tests that resetting restores the default values, removes extra drop groups and keeps the identities.
    /// </summary>
    [Test]
    public async Task ResetRestoresDefaultsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await InitializeAsync(provider, new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory())).ConfigureAwait(false);
        var plugInId = typeof(GensFeaturePlugIn).GUID;
        Guid itemId;
        string defaultNpcName;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var item = configuration.Items.Single(definition => definition.Group == 14 && definition.Number == 141);
            itemId = item.GetId();
            item.Name = "Custom case";
            item.Durability = 5;
            item.DropItems.Single(group => group.ItemType == SpecialItemType.Money).MoneyAmount = 1;
            var extraDrop = context.CreateNew<ItemDropItemGroup>();
            extraDrop.ItemType = SpecialItemType.Money;
            extraDrop.MoneyAmount = 10;
            item.DropItems.Add(extraDrop);
            var monster = configuration.Monsters.Single(monster => monster.Number == 543);
            defaultNpcName = monster.Designation.ValueInNeutralLanguage;
            monster.Designation = "Custom npc";
            var modifiedSpawn = configuration.Maps.SelectMany(map => map.MonsterSpawns).Single(spawn => spawn.MonsterDefinition?.Number == 543);
            modifiedSpawn.X1 = 1;
            modifiedSpawn.Y1 = 1;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.ResetAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var reset = verifyConfiguration.Items.Single(definition => definition.Group == 14 && definition.Number == 141);
        Assert.That(reset.GetId(), Is.EqualTo(itemId));
        Assert.That(reset.Name.ValueInNeutralLanguage, Is.Not.EqualTo("Custom case"));
        Assert.That(reset.Durability, Is.EqualTo(1));
        Assert.That(reset.DropItems, Has.Count.EqualTo(2));
        Assert.That(reset.DropItems.Single(group => group.ItemType == SpecialItemType.Money).MoneyAmount, Is.EqualTo(90_000));
        AssertCases(verifyConfiguration);
        Assert.That(verifyConfiguration.Monsters.Single(monster => monster.Number == 543).Designation.ValueInNeutralLanguage, Is.EqualTo(defaultNpcName));
        var resetSpawn = verifyConfiguration.Maps.SelectMany(map => map.MonsterSpawns).Single(spawn => spawn.MonsterDefinition?.Number == 543);
        Assert.That((resetSpawn.X1, resetSpawn.Y1), Is.EqualTo((144, 127)));
    }

    private static void AssertCases(GameConfiguration gameConfiguration)
    {
        foreach (var number in CaseNumbers)
        {
            var item = gameConfiguration.Items.Single(definition => definition.Group == 14 && definition.Number == number);
            Assert.That(item.DropItems.Single(group => group.ItemType == SpecialItemType.RandomItem).PossibleItems, Has.Count.EqualTo(6), item.Name);
            Assert.That(item.DropItems.Single(group => group.ItemType == SpecialItemType.Money).MoneyAmount, Is.GreaterThan(0), item.Name);
            Assert.That(item.DropItems.Select(group => group.Description.SourceKey), Has.All.Not.Null, item.Name);
        }
    }

    private static async Task InitializeAsync(InMemoryPersistenceContextProvider provider, VersionSeasonSix.DataInitialization initialization)
    {
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateSeason6ConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await InitializeAsync(contextProvider, new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory())).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
