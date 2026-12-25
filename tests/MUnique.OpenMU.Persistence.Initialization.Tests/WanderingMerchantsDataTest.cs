// <copyright file="WanderingMerchantsDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlugIns.WanderingMerchants;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the data of the wandering merchants.
/// </summary>
[TestFixture]
internal class WanderingMerchantsDataTest
{
    private static readonly short[] AllMerchantNumbers = [229, 248, 250, 568];

    private static readonly (byte MapNumber, short NpcNumber, byte X, byte Y, Direction Direction)[] SeasonSixSpawns =
    [
        (0, 248, 6, 145, Direction.SouthEast),
        (0, 250, 183, 137, Direction.South),
        (0, 229, 136, 88, Direction.SouthWest),
        (0, 568, 131, 139, Direction.South),
        (2, 229, 197, 48, Direction.SouthEast),
        (2, 568, 225, 52, Direction.South),
        (3, 229, 169, 88, Direction.SouthEast),
        (7, 229, 17, 25, Direction.South),
        (34, 248, 99, 40, Direction.SouthEast),
        (51, 568, 55, 199, Direction.South),
    ];

    /// <summary>
    /// Tests that a new season 6 database contains the merchants, their stores and their spawns.
    /// </summary>
    [Test]
    public async Task SeasonSixDataIsCompleteAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var configuration = await CreateConfigurationAsync(provider, new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory())).ConfigureAwait(false);

        Assert.That(configuration.Monsters.Count(monster => AllMerchantNumbers.Contains(monster.Number)), Is.EqualTo(4));
        AssertStores(configuration);
        AssertSpawns(configuration, SeasonSixSpawns);
    }

    /// <summary>
    /// Tests that a new 0.75 database contains only the merchants and spawns of that version.
    /// </summary>
    [Test]
    public async Task Version075DataIsCompleteAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var configuration = await CreateConfigurationAsync(provider, new Version075.DataInitialization(provider, new NullLoggerFactory())).ConfigureAwait(false);

        AssertOldVersionData(configuration);
    }

    /// <summary>
    /// Tests that a new 0.95d database contains only the merchants and spawns of that version.
    /// </summary>
    [Test]
    public async Task Version095dDataIsCompleteAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var configuration = await CreateConfigurationAsync(provider, new Version095d.DataInitialization(provider, new NullLoggerFactory())).ConfigureAwait(false);

        AssertOldVersionData(configuration);
    }

    /// <summary>
    /// Tests that installing the data source keeps customized store items and does not duplicate rows.
    /// </summary>
    [Test]
    public async Task ExistingStoreCustomizationIsKeptOnInstallAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var plugInId = typeof(WanderingMerchantsPlugIn).GUID;
        Guid itemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var storeItem = configuration.Monsters.Single(monster => monster.Number == 248).MerchantStore!.Items.OrderBy(item => item.ItemSlot).First();
            storeItem.Level = 7;
            itemId = storeItem.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await PlugInDataTestHelper.RemoveInstallationAsync(provider, plugInId).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.InstallAsync(plugInId).ConfigureAwait(false);
        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var adopted = verifyConfiguration.Monsters.Single(monster => monster.Number == 248).MerchantStore!.Items.OrderBy(item => item.ItemSlot).First();
        Assert.That(adopted.GetId(), Is.EqualTo(itemId));
        Assert.That(adopted.Level, Is.EqualTo(7));
        Assert.That(verifyConfiguration.Monsters.Count(monster => AllMerchantNumbers.Contains(monster.Number)), Is.EqualTo(4));
        AssertStores(verifyConfiguration);
        AssertSpawns(verifyConfiguration, SeasonSixSpawns);
    }

    /// <summary>
    /// Tests that deleting and reinstalling the data restores the merchants, stores and spawns.
    /// </summary>
    [Test]
    public async Task DeleteAndReinstallRestoresDataAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var plugInId = typeof(WanderingMerchantsPlugIn).GUID;
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());

        await service.DeleteAsync(plugInId).ConfigureAwait(false);

        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.Monsters.Any(monster => monster.Number is 248 or 250 or 568), Is.False);
            Assert.That(configuration.Monsters.Any(monster => monster.Number == 229), Is.True);
            Assert.That(
                configuration.Maps.SelectMany(map => map.MonsterSpawns).Any(spawn => spawn.MonsterDefinition is { } monster && AllMerchantNumbers.Contains(monster.Number)),
                Is.False);
        }

        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(verifyConfiguration.Monsters.Count(monster => AllMerchantNumbers.Contains(monster.Number)), Is.EqualTo(4));
        AssertStores(verifyConfiguration);
        AssertSpawns(verifyConfiguration, SeasonSixSpawns);
    }

    /// <summary>
    /// Tests that resetting restores the defaults and removes extra store items.
    /// </summary>
    [Test]
    public async Task ResetRestoresDefaultsAndRemovesExtraStoreItemsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var plugInId = typeof(WanderingMerchantsPlugIn).GUID;
        Guid storeItemId;
        string defaultName;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 248);
            defaultName = merchant.Designation.ValueInNeutralLanguage;
            merchant.Designation = "Custom merchant";
            var storeItem = merchant.MerchantStore!.Items.OrderBy(item => item.ItemSlot).First();
            storeItemId = storeItem.GetId();
            storeItem.Level = 7;
            storeItem.ItemOptions.Single(link => link.ItemOption?.OptionType == ItemOptionTypes.Option).Level = 5;
            var extraItem = context.CreateNew<Item>();
            extraItem.ItemSlot = 63;
            merchant.MerchantStore.Items.Add(extraItem);
            var modifiedSpawn = configuration.Maps.SelectMany(map => map.MonsterSpawns).Single(spawn => spawn.MonsterDefinition?.Number == 248 && spawn.GameMap?.Number == 0);
            modifiedSpawn.X1 = 1;
            modifiedSpawn.Y1 = 1;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        await service.ResetAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var resetMerchant = verifyConfiguration.Monsters.Single(monster => monster.Number == 248);
        Assert.That(resetMerchant.Designation.ValueInNeutralLanguage, Is.EqualTo(defaultName));
        Assert.That(resetMerchant.MerchantStore, Is.Not.Null);
        Assert.That(resetMerchant.MerchantStore!.Items, Has.Count.EqualTo(25));
        var resetItem = resetMerchant.MerchantStore.Items.Single(item => item.GetId() == storeItemId);
        Assert.That(resetItem.Level, Is.EqualTo(0));
        Assert.That(resetItem.ItemOptions.Single(link => link.ItemOption?.OptionType == ItemOptionTypes.Option).Level, Is.EqualTo(1));
        var resetSpawn = verifyConfiguration.Maps.SelectMany(map => map.MonsterSpawns).Single(spawn => spawn.MonsterDefinition?.Number == 248 && spawn.GameMap?.Number == 0);
        Assert.That((resetSpawn.X1, resetSpawn.Y1), Is.EqualTo((6, 145)));
        AssertStores(verifyConfiguration);
        AssertSpawns(verifyConfiguration, SeasonSixSpawns);
    }

    /// <summary>
    /// Tests that the reset preview handles a missing store item without changing the data.
    /// </summary>
    [Test]
    public async Task ResetPreviewHandlesMissingStoreItemAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var plugInId = typeof(WanderingMerchantsPlugIn).GUID;
        const short merchantNumber = 248;
        byte itemSlot;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var store = configuration.Monsters.Single(monster => monster.Number == merchantNumber).MerchantStore!;
            var missingItem = store.Items.OrderBy(item => item.ItemSlot).First();
            itemSlot = missingItem.ItemSlot;
            store.Items.Remove(missingItem);

            var logicalKeyPrefix = $"store:{merchantNumber}:item:{itemSlot}";
            var ownership = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false))
                .Where(entry => entry.PlugInId == plugInId && entry.LogicalKey.StartsWith(logicalKeyPrefix, StringComparison.Ordinal))
                .ToList();
            foreach (var entry in ownership)
            {
                await context.DeleteAsync(entry).ConfigureAwait(false);
            }

            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var preview = await service.GetResetPreviewAsync(plugInId).ConfigureAwait(false);

        Assert.That(preview, Is.Empty);
        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var verifyStore = verifyConfiguration.Monsters.Single(monster => monster.Number == merchantNumber).MerchantStore!;
        Assert.That(verifyStore.Items.Any(item => item.ItemSlot == itemSlot), Is.False);
    }

    /// <summary>
    /// Tests that the reset preview lists extra store items without changing the data.
    /// </summary>
    [Test]
    public async Task ResetPreviewListsExtraStoreItemWithoutChangingDataAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var plugInId = typeof(WanderingMerchantsPlugIn).GUID;
        Guid extraItemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 248);
            merchant.MerchantStore!.Items.OrderBy(item => item.ItemSlot).First().Level = 7;
            var extraItem = context.CreateNew<Item>();
            extraItem.ItemSlot = 63;
            merchant.MerchantStore.Items.Add(extraItem);
            extraItemId = extraItem.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var preview = await service.GetResetPreviewAsync(plugInId).ConfigureAwait(false);

        Assert.That(preview.Select(row => row.Id), Is.EquivalentTo(new[] { extraItemId }));
        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var unchangedMerchant = verifyConfiguration.Monsters.Single(monster => monster.Number == 248);
        Assert.That(unchangedMerchant.MerchantStore!.Items, Has.Count.EqualTo(26));
        Assert.That(unchangedMerchant.MerchantStore.Items.OrderBy(item => item.ItemSlot).First().Level, Is.EqualTo(7));
    }

    private static async Task<GameConfiguration> CreateConfigurationAsync(InMemoryPersistenceContextProvider provider, DataInitializationBase dataInitialization)
    {
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        return (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    private static void AssertOldVersionData(GameConfiguration configuration)
    {
        Assert.That(configuration.Monsters.Any(monster => monster.Number == 248), Is.True);
        Assert.That(configuration.Monsters.Any(monster => monster.Number == 250), Is.True);
        Assert.That(configuration.Monsters.Any(monster => monster.Number is 229 or 568), Is.False);
        AssertStores(configuration);
        AssertSpawns(configuration, [(0, 248, 6, 145, Direction.SouthEast), (0, 250, 183, 137, Direction.South)]);
    }

    private static void AssertStores(GameConfiguration configuration)
    {
        foreach (var number in new short[] { 248, 250 })
        {
            var store = configuration.Monsters.Single(monster => monster.Number == number).MerchantStore;
            Assert.That(store, Is.Not.Null, $"Store of {number}");
            Assert.That(store!.Items, Has.Count.EqualTo(25), $"Items of store {number}");
            foreach (var item in store.Items)
            {
                Assert.That(item.ItemOptions.Any(link => link.ItemOption?.OptionType == ItemOptionTypes.Luck), Is.True, $"Luck of item {item.ItemSlot}");
                var option = item.ItemOptions.Single(link => link.ItemOption?.OptionType == ItemOptionTypes.Option);
                Assert.That(option.Level, Is.EqualTo(1), $"Option level of item {item.ItemSlot}");
            }
        }
    }

    private static void AssertSpawns(
        GameConfiguration configuration,
        IReadOnlyCollection<(byte MapNumber, short NpcNumber, byte X, byte Y, Direction Direction)> expected)
    {
        var spawns = configuration.Maps
            .SelectMany(map => map.MonsterSpawns.Select(spawn => (map.Number, spawn)))
            .Where(entry => entry.spawn.MonsterDefinition is { } monster && AllMerchantNumbers.Contains(monster.Number))
            .ToList();
        Assert.That(spawns, Has.Count.EqualTo(expected.Count));
        Assert.That(spawns.Select(entry => entry.spawn.SpawnTrigger), Has.All.EqualTo(SpawnTrigger.Wandering));
        foreach (var (mapNumber, npcNumber, x, y, direction) in expected)
        {
            var matches = spawns.Where(entry => entry.Number == mapNumber && entry.spawn.MonsterDefinition!.Number == npcNumber).ToList();
            Assert.That(matches, Has.Count.EqualTo(1), $"Spawn of {npcNumber} on map {mapNumber}");
            var spawn = matches[0].spawn;
            Assert.That((spawn.X1, spawn.Y1, spawn.Direction), Is.EqualTo((x, y, direction)), $"Position of {npcNumber} on map {mapNumber}");
        }
    }
}
