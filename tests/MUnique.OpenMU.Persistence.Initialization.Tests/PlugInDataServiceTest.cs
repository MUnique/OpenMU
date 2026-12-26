// <copyright file="PlugInDataServiceTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests <see cref="PlugInDataService"/> with a synthetic data source and the Moss Merchant pilot.
/// </summary>
[TestFixture]
internal class PlugInDataServiceTest
{
    private static readonly Guid TestPlugInId = Guid.Parse("D4F8A2C6-1B73-4E90-8C52-6A0E3F9D7B14");

    /// <summary>
    /// Installing creates the rows and records their ownership; installing again changes nothing.
    /// </summary>
    [Test]
    public async Task InstallIsIdempotentAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);

        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var ownership = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).ToList();
        Assert.That(configuration.Items.Count(item => item.Group == TestDataSource.Group), Is.EqualTo(1));
        Assert.That(ownership, Has.Count.EqualTo(TestDataSource.Keys.Length));
        Assert.That(ownership.Select(entry => entry.LogicalKey), Is.EquivalentTo(TestDataSource.Keys));

        var itemId = configuration.Items.Single(item => item.Group == TestDataSource.Group).GetId();
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);

        using var secondContext = provider.CreateNewContext();
        var secondConfiguration = (await secondContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(secondConfiguration.Items.Count(item => item.Group == TestDataSource.Group), Is.EqualTo(1));
        Assert.That(secondConfiguration.Items.Single(item => item.Group == TestDataSource.Group).GetId(), Is.EqualTo(itemId));
    }

    /// <summary>
    /// An existing row of the same natural key is adopted instead of duplicated.
    /// </summary>
    [Test]
    public async Task ExistingRowIsAdoptedAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        Guid existingId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var item = context.CreateNew<ItemDefinition>();
            item.Group = TestDataSource.Group;
            item.Number = TestDataSource.Number;
            item.Name = "Existing name";
            configuration.Items.Add(item);
            existingId = item.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var adopted = verifyConfiguration.Items.Single(item => item.Group == TestDataSource.Group);
        Assert.That(adopted.GetId(), Is.EqualTo(existingId));
        Assert.That(adopted.Name.Value, Is.EqualTo("Existing name"));
    }

    /// <summary>
    /// Resetting calls the defaults for the owned rows and keeps their identifiers.
    /// </summary>
    [Test]
    public async Task ResetKeepsIdsAndAppliesDefaultsAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        Guid itemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var item = configuration.Items.Single(i => i.Group == TestDataSource.Group);
            item.Name = "Changed";
            itemId = item.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.ResetAsync(TestPlugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var reset = verifyConfiguration.Items.Single(i => i.Group == TestDataSource.Group);
        Assert.That(reset.GetId(), Is.EqualTo(itemId));
        Assert.That(reset.Name.Value, Is.EqualTo("Default name"));
    }

    /// <summary>
    /// Resetting a plug-in also restores its default custom configuration.
    /// </summary>
    [Test]
    public async Task ResetRestoresDefaultPlugInConfigurationAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var plugInId = typeof(MossMerchantPlugIn).GUID;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var plugInConfiguration = configuration.PlugInConfigurations.Single(c => c.TypeId == plugInId);
            var modified = MossMerchantConfiguration.CreateWithDefaults();
            modified.Timetable = [];
            plugInConfiguration.SetConfiguration(modified, new MUnique.OpenMU.Persistence.Json.IdReferenceHandler());
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.ResetAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var verifyPlugInConfiguration = verifyConfiguration.PlugInConfigurations.Single(c => c.TypeId == plugInId);
        var reset = verifyPlugInConfiguration.GetConfiguration<MossMerchantConfiguration>(new MUnique.OpenMU.Persistence.Json.IdReferenceHandler());
        Assert.That(reset, Is.Not.Null);
        Assert.That(reset!.Timetable, Is.EqualTo(MossMerchantConfiguration.DefaultTimetable));
    }

    /// <summary>
    /// Deleting removes the owned rows from the configuration and the registry.
    /// </summary>
    [Test]
    public async Task DeleteRoundTripRemovesOwnedRowsAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);

        await service.DeleteAsync(TestPlugInId).ConfigureAwait(false);

        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(configuration.Items.Any(item => item.Group == TestDataSource.Group), Is.False);
        Assert.That(configuration.Monsters.Any(monster => monster.Number == TestDataSource.Number), Is.False);
        Assert.That(await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false), Is.Empty);
        Assert.That(await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false), Is.Empty);
        Assert.That(await service.GetOrphanedAsync().ConfigureAwait(false), Is.Empty);
    }

    /// <summary>
    /// Deleting is refused when an installed data source depends on the rows.
    /// </summary>
    [Test]
    public async Task DeleteIsRefusedWithInstalledDependentAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dependent = new DependentDataSource(0);
        var service = new PlugInDataService(contextProvider, [new TestDataSource(0), dependent]);
        Setup(contextProvider);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        await service.InstallAsync(DependentDataSource.Id).ConfigureAwait(false);

        Assert.ThrowsAsync<PlugInDataDependencyException>(async () => await service.DeleteAsync(TestPlugInId).ConfigureAwait(false));
    }

    /// <summary>
    /// An installation without a registered data source is listed as orphaned.
    /// </summary>
    [Test]
    public async Task RemovedDataSourceIsListedAsOrphanAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);

        var withoutDataSource = new PlugInDataService(provider, []);
        var orphans = await withoutDataSource.GetOrphanedAsync().ConfigureAwait(false);

        Assert.That(orphans.Select(orphan => orphan.PlugInId), Is.EquivalentTo(new[] { TestPlugInId }));
    }

    /// <summary>
    /// The data of a removed plug-in can be deleted when no data source is registered.
    /// </summary>
    [Test]
    public async Task OrphanDataCanBeDeletedAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        var withoutDataSource = new PlugInDataService(provider, []);

        await withoutDataSource.DeleteAsync(TestPlugInId).ConfigureAwait(false);

        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(configuration.Items.Any(item => item.Group == TestDataSource.Group), Is.False);
        Assert.That(await withoutDataSource.GetOrphanedAsync().ConfigureAwait(false), Is.Empty);
    }

    /// <summary>
    /// An existing Season 6 database adopts its Moss Merchant rows without duplicates and keeps customizations.
    /// </summary>
    [Test]
    public async Task MossMerchantDataIsAdoptedWithoutDuplicatesAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var plugInId = typeof(MossMerchantPlugIn).GUID;
        Guid itemId;
        using (var context = provider.CreateNewContext())
        {
            var item = (await context.GetAsync<ItemDefinition>().ConfigureAwait(false)).Single(i => i.Group == 13 && i.Number == 71);
            item.Name = "My moss item";
            itemId = item.GetId();
            foreach (var entry in (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).Where(e => e.PlugInId == plugInId).ToList())
            {
                await context.DeleteAsync(entry).ConfigureAwait(false);
            }

            var installation = (await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Single(i => i.PlugInId == plugInId);
            await context.DeleteAsync(installation).ConfigureAwait(false);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var adoptedItem = verifyConfiguration.Items.Single(i => i.Group == 13 && i.Number == 71);
        Assert.That(adoptedItem.GetId(), Is.EqualTo(itemId));
        Assert.That(adoptedItem.Name.Value, Is.EqualTo("My moss item"));
        Assert.That(verifyConfiguration.Items.Count(i => i.Group == 13 && i.Number is >= 71 and <= 75), Is.EqualTo(5));
        Assert.That(verifyConfiguration.Monsters.Count(m => m.Number == 492), Is.EqualTo(1));
        Assert.That(verifyConfiguration.Maps.SelectMany(m => m.MonsterSpawns).Count(s => s.MonsterDefinition?.Number == 492), Is.EqualTo(1));
    }

    /// <summary>
    /// Tests the Moss Merchant pilot: install, reset and delete of its items, monster, store and spawn.
    /// </summary>
    [Test]
    public async Task MossMerchantDataCanBeDeletedAndReinstalledAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());

        await service.DeleteAsync(typeof(MossMerchantPlugIn).GUID).ConfigureAwait(false);

        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.Monsters.Any(monster => monster.Number == 492), Is.False);
            Assert.That(configuration.Items.Any(item => item.Group == 13 && item.Number is >= 71 and <= 75), Is.False);
            Assert.That(configuration.Maps.SelectMany(map => map.MonsterSpawns).Any(spawn => spawn.MonsterDefinition?.Number == 492), Is.False);
        }

        await service.InstallAsync(typeof(MossMerchantPlugIn).GUID).ConfigureAwait(false);

        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            Assert.That(merchant.MerchantStore, Is.Not.Null);
            Assert.That(merchant.MerchantStore!.Items, Has.Count.EqualTo(5));
            Assert.That(
                configuration.Items.Where(item => item.Group == 13 && item.Number is >= 71 and <= 75),
                Has.All.Matches<ItemDefinition>(item => item.PriceDefinition?.Name.ValueInNeutralLanguage == "Accessories"));
        }
    }


    /// <summary>
    /// The install report logs which rows were created and which existing rows were adopted.
    /// </summary>
    [Test]
    public async Task AdoptionAndCreationAreLoggedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var item = context.CreateNew<ItemDefinition>();
            item.Group = TestDataSource.Group;
            item.Number = TestDataSource.Number;
            item.Name = "Existing name";
            configuration.Items.Add(item);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var logger = new RecordingLogger<PlugInDataService>();
        var service = new PlugInDataService(provider, [new TestDataSource(0)], logger);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);

        Assert.That(logger.Messages, Has.Some.Contains("1 adopted [item]"));
        Assert.That(logger.Messages, Has.Some.Contains("1 created [monster]"));
    }

    /// <summary>
    /// Installing again removes owned rows whose logical key is no longer defined by the data source.
    /// </summary>
    [Test]
    public async Task InstallRemovesStaleLogicalKeysAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var firstService = new PlugInDataService(provider, [new ShrinkingDataSource(includeMonster: true)]);
        await firstService.InstallAsync(TestPlugInId).ConfigureAwait(false);

        var secondService = new PlugInDataService(provider, [new ShrinkingDataSource(includeMonster: false)]);
        await secondService.InstallAsync(TestPlugInId).ConfigureAwait(false);

        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var ownership = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).ToList();
        Assert.That(configuration.Monsters, Is.Empty);
        Assert.That(configuration.Items, Has.Count.EqualTo(1));
        Assert.That(ownership.Select(entry => entry.LogicalKey), Is.EquivalentTo(new[] { "item" }));
        Assert.That((await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Single().PlugInId, Is.EqualTo(TestPlugInId));
    }

    /// <summary>
    /// Resetting Moss Merchant removes extra rows from its owned store but keeps extra rows in core collections.
    /// </summary>
    [Test]
    public async Task ResetRemovesExtraRowsFromOwnedCollectionButKeepsCoreRowsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var plugInId = typeof(MossMerchantPlugIn).GUID;
        Guid extraItemId;
        Guid extraSpawnId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            var extraItem = context.CreateNew<Item>();
            extraItem.ItemSlot = 63;
            merchant.MerchantStore!.Items.Add(extraItem);
            extraItemId = extraItem.GetId();

            var map = configuration.Maps.Single(map => map.Number == 51 && map.Discriminator == 0);
            var extraSpawn = context.CreateNew<MonsterSpawnArea>();
            extraSpawn.GameMap = map;
            extraSpawn.MonsterDefinition = merchant;
            map.MonsterSpawns.Add(extraSpawn);
            extraSpawnId = extraSpawn.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.ResetAsync(plugInId).ConfigureAwait(false);

        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            Assert.That(merchant.MerchantStore!.Items, Has.Count.EqualTo(5));
            Assert.That(merchant.MerchantStore.Items.Select(item => item.GetId()), Does.Not.Contain(extraItemId));
            Assert.That(configuration.Maps.Single(map => map.Number == 51 && map.Discriminator == 0).MonsterSpawns.Any(spawn => spawn.GetId() == extraSpawnId), Is.True);
        }
    }

    /// <summary>
    /// Orphaned plug-in configurations and configuration updates are listed and deleted in one go.
    /// </summary>
    [Test]
    public async Task OrphanedConfigurationsAndUpdatesAreDeletedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var unknownPlugInId = Guid.NewGuid();
        var unknownUpdateId = Guid.NewGuid();
        using (var context = provider.CreateNewContext())
        {
            var configuration = context.CreateNew<GameConfiguration>();
            configuration.SetGuid(1);
            var knownPlugIn = context.CreateNew<PlugInConfiguration>();
            knownPlugIn.TypeId = typeof(MossMerchantPlugIn).GUID;
            configuration.PlugInConfigurations.Add(knownPlugIn);
            var unknownPlugIn = context.CreateNew<PlugInConfiguration>();
            unknownPlugIn.TypeId = unknownPlugInId;
            configuration.PlugInConfigurations.Add(unknownPlugIn);
            var update = context.CreateNew<ConfigurationUpdate>();
            update.Key = unknownUpdateId;
            update.Name = "Removed update";
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, []);
        Assert.That((await service.GetOrphanedPlugInConfigurationsAsync().ConfigureAwait(false)).Select(row => row.Id), Is.EquivalentTo(new[] { unknownPlugInId }));
        Assert.That((await service.GetOrphanedConfigurationUpdatesAsync().ConfigureAwait(false)).Select(row => row.Id), Is.EquivalentTo(new[] { unknownUpdateId }));

        await service.DeleteOrphanedPlugInConfigurationsAsync().ConfigureAwait(false);
        await service.DeleteOrphanedConfigurationUpdatesAsync().ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(verifyConfiguration.PlugInConfigurations.Select(row => row.TypeId), Is.EquivalentTo(new[] { typeof(MossMerchantPlugIn).GUID }));
        Assert.That(await verifyContext.GetAsync<ConfigurationUpdate>().ConfigureAwait(false), Is.Empty);
    }

    /// <summary>
    /// A row which is already owned by another plug-in cannot be adopted by a second owner.
    /// </summary>
    [Test]
    public async Task AdoptingRowOwnedByAnotherPlugInIsRejectedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        Guid itemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var item = context.CreateNew<ItemDefinition>();
            item.Group = TestDataSource.Group;
            item.Number = TestDataSource.Number;
            item.Name = "Owned by another";
            configuration.Items.Add(item);
            itemId = item.GetId();
            var ownership = context.CreateNew<PlugInDataOwnership>();
            ownership.PlugInId = DependentDataSource.Id;
            ownership.LogicalKey = "other-item";
            ownership.EntityType = typeof(ItemDefinition).FullName!;
            ownership.EntityId = itemId;
            ownership.CreationSequence = 1;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, [new TestDataSource(0)]);
        var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => await service.InstallAsync(TestPlugInId).ConfigureAwait(false));
        Assert.That(exception!.Message, Does.Contain("can only have one owner").Or.Contain("already owned"));
        using (var context = provider.CreateNewContext())
        {
            Assert.That((await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).Single().PlugInId, Is.EqualTo(DependentDataSource.Id));
            Assert.That((await context.GetAsync<ItemDefinition>().ConfigureAwait(false)).Count(item => item.GetId() == itemId), Is.EqualTo(1));
        }
    }

    /// <summary>
    /// Duplicate installation rows do not break the listing.
    /// </summary>
    [Test]
    public async Task DuplicateInstallationsAreListedOnceAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        using (var context = provider.CreateNewContext())
        {
            var duplicate = context.CreateNew<PlugInDataInstallation>();
            duplicate.PlugInId = TestPlugInId;
            duplicate.Name = "Duplicate";
            duplicate.DataVersion = 1;
            duplicate.InstalledAt = DateTime.UtcNow.AddMinutes(-1);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var installed = await service.GetInstalledAsync().ConfigureAwait(false);
        Assert.That(installed, Has.Count.EqualTo(1));
        Assert.That(installed[0].PlugInId, Is.EqualTo(TestPlugInId));
    }

    /// <summary>
    /// A data source which is no longer applicable is neither listed nor reset.
    /// </summary>
    [Test]
    public async Task NonApplicableDataSourceIsNotListedOrResetAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var applicable = new SwitchableApplicableDataSource(0) { Applicable = true };
        var service = new PlugInDataService(provider, [applicable]);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            configuration.Items.Single(item => item.Group == TestDataSource.Group).Name = "Changed";
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var notApplicable = new SwitchableApplicableDataSource(0) { Applicable = false };
        var secondService = new PlugInDataService(provider, [notApplicable]);
        Assert.That(await secondService.GetInstalledAsync().ConfigureAwait(false), Is.Empty);

        await secondService.ResetAsync(TestPlugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(verifyConfiguration.Items.Single(item => item.Group == TestDataSource.Group).Name.Value, Is.EqualTo("Changed"));
    }

    /// <summary>
    /// The ownership sequence records the store before the items created by its defaults, so deletion runs items first.
    /// </summary>
    [Test]
    public async Task MossMerchantStoreIsRecordedBeforeItsItemsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var plugInId = typeof(MossMerchantPlugIn).GUID;
        var ownership = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).Where(entry => entry.PlugInId == plugInId).ToList();
        var store = ownership.Single(entry => entry.LogicalKey == "store");
        var storeItems = ownership.Where(entry => entry.LogicalKey.StartsWith("store-item:", StringComparison.Ordinal)).ToList();
        Assert.That(storeItems, Has.Count.EqualTo(5));
        Assert.That(storeItems.All(entry => entry.CreationSequence > store.CreationSequence), Is.True);
    }

    /// <summary>
    /// Installing and deleting leaves no rows of the data source behind in the configuration.
    /// </summary>
    [Test]
    public async Task InstallThenDeleteRoundTripLeavesConfigurationUnchangedAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        int initialItemCount;
        int initialMonsterCount;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            initialItemCount = configuration.Items.Count;
            initialMonsterCount = configuration.Monsters.Count;
        }

        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        await service.DeleteAsync(TestPlugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(verifyConfiguration.Items, Has.Count.EqualTo(initialItemCount));
        Assert.That(verifyConfiguration.Monsters, Has.Count.EqualTo(initialMonsterCount));
        Assert.That(await verifyContext.GetAsync<PlugInDataOwnership>().ConfigureAwait(false), Is.Empty);
        Assert.That(await verifyContext.GetAsync<PlugInDataInstallation>().ConfigureAwait(false), Is.Empty);
    }

    /// <summary>
    /// Installing Moss Merchant again keeps its store items and their customizations.
    /// </summary>
    [Test]
    public async Task MossMerchantReinstallKeepsStoreItemsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var plugInId = typeof(MossMerchantPlugIn).GUID;
        Guid itemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            var storeItem = merchant.MerchantStore!.Items.OrderBy(item => item.ItemSlot).First();
            storeItem.Level = 3;
            itemId = storeItem.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.InstallAsync(plugInId).ConfigureAwait(false);
        await service.InstallAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var verifyMerchant = verifyConfiguration.Monsters.Single(monster => monster.Number == 492);
        Assert.That(verifyMerchant.MerchantStore!.Items, Has.Count.EqualTo(5));
        var verifyItem = verifyMerchant.MerchantStore.Items.Single(item => item.GetId() == itemId);
        Assert.That(verifyItem.Level, Is.EqualTo(3));
        Assert.That(verifyItem.Definition, Is.Not.Null);
    }

    /// <summary>
    /// A data source cannot ensure child rows inside the applyDefaults callback.
    /// </summary>
    [Test]
    public void EnsuringChildRowInsideApplyDefaultsIsRejected()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var service = new PlugInDataService(provider, [new NestedEnsureDataSource()]);

        var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => await service.InstallAsync(TestPlugInId).ConfigureAwait(false));

        Assert.That(exception!.Message, Does.Contain("applyDefaults"));
    }

    /// <summary>
    /// The reset preview lists extra rows of an owned collection without removing them.
    /// </summary>
    [Test]
    public async Task MossMerchantResetPreviewListsExtraOwnedRowAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var plugInId = typeof(MossMerchantPlugIn).GUID;
        Guid extraItemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            var extraItem = context.CreateNew<Item>();
            extraItem.ItemSlot = 63;
            merchant.MerchantStore!.Items.Add(extraItem);
            extraItemId = extraItem.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var preview = await service.GetResetPreviewAsync(plugInId).ConfigureAwait(false);

        Assert.That(preview.Select(row => row.Id), Is.EquivalentTo(new[] { extraItemId }));
        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var verifyMerchant = verifyConfiguration.Monsters.Single(monster => monster.Number == 492);
        Assert.That(verifyMerchant.MerchantStore!.Items.Select(item => item.GetId()), Does.Contain(extraItemId));
    }

    /// <summary>
    /// Orphan deletion is blocked while an external plug-in assembly failed to load.
    /// </summary>
    [Test]
    public async Task OrphanDeletionIsBlockedAfterExternalAssemblyLoadFailureAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        var withoutDataSource = new PlugInDataService(provider, [], failedExternalAssemblies: ["External.PlugIn.dll"]);

        Assert.ThrowsAsync<PlugInDataOrphanDeletionBlockedException>(async () => await withoutDataSource.DeleteAsync(TestPlugInId).ConfigureAwait(false));
        Assert.ThrowsAsync<PlugInDataOrphanDeletionBlockedException>(async () => await withoutDataSource.DeleteOrphanedPlugInConfigurationsAsync().ConfigureAwait(false));
        Assert.ThrowsAsync<PlugInDataOrphanDeletionBlockedException>(async () => await withoutDataSource.DeleteOrphanedConfigurationUpdatesAsync().ConfigureAwait(false));
    }

    /// <summary>
    /// A failing data source does not stop the startup installation of independent data sources or remove its data.
    /// </summary>
    [Test]
    public async Task FailingActiveDataSourceDoesNotStopIndependentDataSourcesAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var independent = context.CreateNew<PlugInConfiguration>();
            independent.TypeId = IndependentDataSource.Id;
            independent.IsActive = true;
            configuration.PlugInConfigurations.Add(independent);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, [new NestedEnsureDataSource(), new IndependentDataSource()]);

        var installed = await service.InstallActiveAsync().ConfigureAwait(false);

        Assert.That(installed, Is.EquivalentTo(new[] { IndependentDataSource.Id }));
        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(verifyConfiguration.Items.Any(item => item.Group == IndependentDataSource.Group && item.Number == IndependentDataSource.Number), Is.True);
        Assert.That(verifyConfiguration.Monsters, Is.Empty);
        Assert.That((await verifyContext.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Select(entry => entry.PlugInId), Is.EquivalentTo(new[] { IndependentDataSource.Id }));
    }

    /// <summary>
    /// Player items which reference an owned item definition block the deletion.
    /// </summary>
    [Test]
    public async Task DeleteIsBlockedWhenPlayerItemReferencesOwnedDefinitionAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        using (var context = provider.CreateNewContext())
        {
            var definition = (await context.GetAsync<ItemDefinition>().ConfigureAwait(false)).Single(item => item.Group == TestDataSource.Group && item.Number == TestDataSource.Number);
            var playerItem = context.CreateNew<Item>();
            playerItem.Definition = definition;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        Assert.ThrowsAsync<PlugInDataInUseException>(async () => await service.DeleteAsync(TestPlugInId).ConfigureAwait(false));
    }

    /// <summary>
    /// Character stat attributes which reference an owned attribute definition block the deletion.
    /// </summary>
    [Test]
    public async Task DeleteIsBlockedWhenPlayerStatAttributeReferencesOwnedDefinitionAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var service = new PlugInDataService(provider, [new AttributeDataSource(0)]);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        using (var context = provider.CreateNewContext())
        {
            var definition = (await context.GetAsync<AttributeDefinition>().ConfigureAwait(false))
                .Single(attribute => attribute.Id == AttributeDataSource.AttributeId);
            context.CreateNew<StatAttribute>(definition, 1f);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        Assert.ThrowsAsync<PlugInDataInUseException>(async () => await service.DeleteAsync(TestPlugInId).ConfigureAwait(false));
    }

    /// <summary>
    /// Account attribute grants which reference an owned attribute definition block the deletion.
    /// </summary>
    [Test]
    public async Task DeleteIsBlockedWhenPlayerAccountAttributeGrantReferencesOwnedDefinitionAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var service = new PlugInDataService(provider, [new AttributeDataSource(0)]);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        using (var context = provider.CreateNewContext())
        {
            var definition = (await context.GetAsync<AttributeDefinition>().ConfigureAwait(false))
                .Single(attribute => attribute.Id == AttributeDataSource.AttributeId);
            var account = context.CreateNew<Account>();
            var grant = context.CreateNew<AccountAttributeGrant>();
            grant.Attribute = definition;
            grant.Value = 1f;
            account.AttributeGrants.Add(grant);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        Assert.ThrowsAsync<PlugInDataInUseException>(async () => await service.DeleteAsync(TestPlugInId).ConfigureAwait(false));
    }

    /// <summary>
    /// Rows which were adopted from an existing database are kept when the plug-in data is deleted.
    /// </summary>
    [Test]
    public async Task AdoptedRowsAreKeptWhenDataIsDeletedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var plugInId = typeof(MossMerchantPlugIn).GUID;
        using (var context = provider.CreateNewContext())
        {
            foreach (var entry in (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).Where(e => e.PlugInId == plugInId).ToList())
            {
                await context.DeleteAsync(entry).ConfigureAwait(false);
            }

            var installation = (await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Single(i => i.PlugInId == plugInId);
            await context.DeleteAsync(installation).ConfigureAwait(false);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.InstallAsync(plugInId).ConfigureAwait(false);
        Assert.That((await service.GetOwnedRowsAsync(plugInId).ConfigureAwait(false)).All(row => row.IsAdopted), Is.True);

        await service.DeleteAsync(plugInId).ConfigureAwait(false);

        using (var verifyContext = provider.CreateNewContext())
        {
            var configuration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.Items.Count(i => i.Group == 13 && i.Number is >= 71 and <= 75), Is.EqualTo(5));
            Assert.That(configuration.Monsters.Any(monster => monster.Number == 492), Is.True);
            Assert.That((await verifyContext.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).Any(entry => entry.PlugInId == plugInId), Is.False);
            Assert.That((await verifyContext.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Any(entry => entry.PlugInId == plugInId), Is.False);
        }
    }

    /// <summary>
    /// A reset keeps a row in an owned collection when another plug-in owns that row.
    /// </summary>
    [Test]
    public async Task ResetKeepsRowsOwnedByAnotherPlugInAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await initialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());
        var plugInId = typeof(MossMerchantPlugIn).GUID;
        Guid extraItemId;
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            var extraItem = context.CreateNew<Item>();
            extraItem.ItemSlot = 63;
            merchant.MerchantStore!.Items.Add(extraItem);
            extraItemId = extraItem.GetId();
            var ownership = context.CreateNew<PlugInDataOwnership>();
            ownership.PlugInId = DependentDataSource.Id;
            ownership.LogicalKey = "other-store-item";
            ownership.EntityType = extraItem.GetType().FullName!;
            ownership.EntityId = extraItemId;
            ownership.CreationSequence = 1;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.ResetAsync(plugInId).ConfigureAwait(false);

        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var verifyMerchant = verifyConfiguration.Monsters.Single(monster => monster.Number == 492);
        Assert.That(verifyMerchant.MerchantStore!.Items.Select(item => item.GetId()), Does.Contain(extraItemId));
    }

    /// <summary>
    /// Deleting an owned item definition is refused while a row of another plug-in references it.
    /// </summary>
    [Test]
    public async Task DeleteIsRefusedWhenOtherPlugInRowReferencesOwnedDefinitionAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var definition = configuration.Items.Single(item => item.Group == TestDataSource.Group && item.Number == TestDataSource.Number);
            var otherMonster = context.CreateNew<MonsterDefinition>();
            otherMonster.Number = 777;
            var otherStore = context.CreateNew<ItemStorage>();
            otherMonster.MerchantStore = otherStore;
            var otherItem = context.CreateNew<Item>();
            otherItem.Definition = definition;
            otherStore.Items.Add(otherItem);
            configuration.Monsters.Add(otherMonster);
            var ownership = context.CreateNew<PlugInDataOwnership>();
            ownership.PlugInId = DependentDataSource.Id;
            ownership.LogicalKey = "other-plugin-item";
            ownership.EntityType = otherItem.GetType().FullName!;
            ownership.EntityId = otherItem.GetId();
            ownership.CreationSequence = 1;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var exception = Assert.ThrowsAsync<PlugInDataInUseException>(async () => await service.DeleteAsync(TestPlugInId).ConfigureAwait(false));
        Assert.That(exception!.Message, Does.Contain(DependentDataSource.Id.ToString()));
    }

    /// <summary>
    /// A logical key which is used more than once in one data source run is rejected.
    /// </summary>
    [Test]
    public void DuplicateLogicalKeyIsRejected()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var service = new PlugInDataService(provider, [new DuplicateKeyDataSource(0)]);

        var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => await service.InstallAsync(TestPlugInId).ConfigureAwait(false));

        Assert.That(exception!.Message, Does.Contain("more than once"));
    }

    /// <summary>
    /// An adopt predicate which matches more than one row is rejected.
    /// </summary>
    [Test]
    public async Task AmbiguousAdoptionIsRejectedAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            for (var i = 0; i < 2; i++)
            {
                var item = context.CreateNew<ItemDefinition>();
                item.Group = TestDataSource.Group;
                item.Number = TestDataSource.Number;
                item.Name = "Duplicate natural key";
                configuration.Items.Add(item);
            }

            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, [new TestDataSource(0)]);
        var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => await service.InstallAsync(TestPlugInId).ConfigureAwait(false));

        Assert.That(exception!.Message, Does.Contain("More than one row matches"));
    }

    /// <summary>
    /// Installing a data source with a dependency which is not registered fails with a clear error.
    /// </summary>
    [Test]
    public void InstallWithMissingDependencyFails()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var service = new PlugInDataService(provider, [new MissingDependencyDataSource(0)]);

        var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => await service.InstallAsync(TestPlugInId).ConfigureAwait(false));

        Assert.That(exception!.Message, Does.Contain("no data source is registered"));
    }

    /// <summary>
    /// The reset preview refuses stale item definitions which are still referenced by player data.
    /// </summary>
    [Test]
    public async Task ResetPreviewRejectsStaleItemReferencedByPlayerDataAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var firstService = new PlugInDataService(provider, [new ShrinkingDataSource(includeMonster: true)]);
        await firstService.InstallAsync(TestPlugInId).ConfigureAwait(false);
        using (var context = provider.CreateNewContext())
        {
            var definition = (await context.GetAsync<ItemDefinition>().ConfigureAwait(false)).Single(item => item.Group == TestDataSource.Group && item.Number == TestDataSource.Number);
            var playerItem = context.CreateNew<Item>();
            playerItem.Definition = definition;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var secondService = new PlugInDataService(provider, [new MonsterOnlyDataSource(0)]);
        Assert.ThrowsAsync<PlugInDataInUseException>(async () => await secondService.GetResetPreviewAsync(TestPlugInId).ConfigureAwait(false));
    }

    /// <summary>
    /// A startup installation with a broken dependency still installs an independent active data source.
    /// </summary>
    [Test]
    public async Task StartupInstallWithBrokenDependencyStillInstallsIndependentSourceAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var independent = context.CreateNew<PlugInConfiguration>();
            independent.TypeId = IndependentDataSource.Id;
            independent.IsActive = true;
            configuration.PlugInConfigurations.Add(independent);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(provider, [new MissingDependencyDataSource(0), new IndependentDataSource()]);

        var installed = await service.InstallActiveAsync().ConfigureAwait(false);

        Assert.That(installed, Is.EquivalentTo(new[] { IndependentDataSource.Id }));
        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(verifyConfiguration.Items.Any(item => item.Group == IndependentDataSource.Group && item.Number == IndependentDataSource.Number), Is.True);
    }

    /// <summary>
    /// Startup installation changes nothing when all owned rows of the installed version exist.
    /// </summary>
    [Test]
    public async Task StartupInstallDoesNothingWhenAllOwnedRowsExistAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        var service = new PlugInDataService(provider, PlugInDataSourceDiscovery.Discover());

        var installed = await service.InstallActiveAsync().ConfigureAwait(false);

        Assert.That(installed, Is.Empty);
    }

    /// <summary>
    /// Startup installation repairs an owned row which is missing although the installed data version is current.
    /// </summary>
    [Test]
    public async Task StartupInstallRepairsMissingOwnedRowAsync()
    {
        var (provider, service) = await CreateAsync().ConfigureAwait(false);
        await service.InstallAsync(TestPlugInId).ConfigureAwait(false);
        using (var context = provider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var item = configuration.Items.Single(candidate => candidate.Group == TestDataSource.Group && candidate.Number == TestDataSource.Number);
            configuration.Items.Remove(item);
            await context.DeleteAsync(item).ConfigureAwait(false);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var installed = await service.InstallActiveAsync().ConfigureAwait(false);

        Assert.That(installed, Does.Contain(TestPlugInId));
        using var verifyContext = provider.CreateNewContext();
        var verifyConfiguration = (await verifyContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(verifyConfiguration.Items.Any(item => item.Group == TestDataSource.Group && item.Number == TestDataSource.Number), Is.True);
    }

    private static void Setup(InMemoryPersistenceContextProvider provider)
    {
        using var context = provider.CreateNewContext();
        var configuration = context.CreateNew<GameConfiguration>();
        configuration.SetGuid(1);
        var plugInConfiguration = context.CreateNew<PlugInConfiguration>();
        plugInConfiguration.TypeId = TestPlugInId;
        plugInConfiguration.IsActive = true;
        configuration.PlugInConfigurations.Add(plugInConfiguration);
        var dependentPlugInConfiguration = context.CreateNew<PlugInConfiguration>();
        dependentPlugInConfiguration.TypeId = DependentDataSource.Id;
        dependentPlugInConfiguration.IsActive = true;
        configuration.PlugInConfigurations.Add(dependentPlugInConfiguration);
    }

    private static async Task<(InMemoryPersistenceContextProvider Provider, PlugInDataService Service)> CreateAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        Setup(provider);
        var service = new PlugInDataService(provider, [new TestDataSource(0)]);
        await Task.CompletedTask.ConfigureAwait(false);
        return (provider, service);
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            _ = state;
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            _ = logLevel;
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            _ = logLevel;
            _ = eventId;
            this.Messages.Add(formatter(state, exception));
        }
    }

    private sealed class ShrinkingDataSource(bool includeMonster) : IPlugInDataSource
    {
        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            scope.EnsureIn(
                scope.Configuration.Items,
                "item",
                existing => existing.Group == TestDataSource.Group && existing.Number == TestDataSource.Number,
                created =>
                {
                    created.Group = TestDataSource.Group;
                    created.Number = TestDataSource.Number;
                    created.Name = "Default name";
                });
            if (includeMonster)
            {
                scope.EnsureIn(
                    scope.Configuration.Monsters,
                    "monster",
                    existing => existing.Number == TestDataSource.Number,
                    created =>
                    {
                        created.Number = TestDataSource.Number;
                        created.Designation = "Test monster";
                    });
            }

            return default;
        }
    }

    private sealed class SwitchableApplicableDataSource : IPlugInDataSource
    {
        public SwitchableApplicableDataSource(int discoveryGuard)
        {
        }

        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public bool Applicable { get; set; }

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return this.Applicable;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            scope.EnsureIn(
                scope.Configuration.Items,
                "item",
                existing => existing.Group == TestDataSource.Group && existing.Number == TestDataSource.Number,
                created =>
                {
                    created.Group = TestDataSource.Group;
                    created.Number = TestDataSource.Number;
                    created.Name = "Default name";
                });
            return default;
        }
    }

    private sealed class TestDataSource : IPlugInDataSource
    {
        public TestDataSource(int discoveryGuard)
        {
        }

        public const byte Group = 15;

        public const short Number = 501;

        public static readonly string[] Keys = ["item", "monster"];

        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            scope.EnsureIn(
                scope.Configuration.Items,
                "item",
                existing => existing.Group == Group && existing.Number == Number,
                created =>
                {
                    created.Group = Group;
                    created.Number = Number;
                    created.Name = "Default name";
                });
            scope.EnsureIn(
                scope.Configuration.Monsters,
                "monster",
                existing => existing.Number == Number,
                created =>
                {
                    created.Number = Number;
                    created.Designation = "Test monster";
                });
            return default;
        }
    }

    private sealed class AttributeDataSource : IPlugInDataSource
    {
        public AttributeDataSource(int discoveryGuard)
        {
        }

        public static readonly Guid AttributeId = Guid.Parse("A7C3E1D5-2B48-4F69-8D13-5E9A7C2B6F04");

        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            scope.EnsureIn(
                scope.Configuration.Attributes,
                "attribute",
                AttributeId,
                existing => existing.Id == AttributeId,
                created =>
                {
                    created.Designation = "Test attribute";
                    created.Description = "Test attribute";
                });
            return default;
        }
    }

    private sealed class IndependentDataSource : IPlugInDataSource
    {
        public const byte Group = 15;

        public const short Number = 502;

        public static readonly Guid Id = Guid.Parse("B8E4C6D2-5F37-4A91-8C26-9D3E7F1A4B58");

        public Guid PlugInId => Id;

        public int DataVersion => 1;

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            scope.EnsureIn(
                scope.Configuration.Items,
                "independent-item",
                existing => existing.Group == Group && existing.Number == Number,
                created =>
                {
                    created.Group = Group;
                    created.Number = Number;
                    created.Name = "Independent item";
                });
            return default;
        }
    }

    private sealed class NestedEnsureDataSource : IPlugInDataSource
    {
        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            scope.EnsureIn(
                scope.Configuration.Items,
                "item",
                null,
                created =>
                {
                    created.Name = "Default name";
                    scope.EnsureIn(
                        scope.Configuration.Monsters,
                        "child",
                        null,
                        child => child.Number = TestDataSource.Number);
                });
            return default;
        }
    }

    private sealed class DuplicateKeyDataSource : IPlugInDataSource
    {
        public DuplicateKeyDataSource(int discoveryGuard)
        {
        }

        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            scope.EnsureIn(
                scope.Configuration.Items,
                "same-key",
                null,
                created =>
                {
                    created.Group = TestDataSource.Group;
                    created.Number = TestDataSource.Number;
                    created.Name = "First";
                });
            scope.EnsureIn(
                scope.Configuration.Monsters,
                "same-key",
                null,
                created => created.Number = TestDataSource.Number);
            return default;
        }
    }

    private sealed class MissingDependencyDataSource : IPlugInDataSource
    {
        public MissingDependencyDataSource(int discoveryGuard)
        {
        }

        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public IEnumerable<Guid> DependsOn => [Guid.Parse("6E1B9E4A-3E42-4D5D-9A42-3F1F7A8B9C11")];

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            _ = scope;
            return default;
        }
    }

    private sealed class MonsterOnlyDataSource : IPlugInDataSource
    {
        public MonsterOnlyDataSource(int discoveryGuard)
        {
        }

        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            scope.EnsureIn(
                scope.Configuration.Monsters,
                "monster",
                existing => existing.Number == TestDataSource.Number,
                created => created.Number = TestDataSource.Number);
            return default;
        }
    }

    private sealed class DependentDataSource : IPlugInDataSource
    {
        public DependentDataSource(int discoveryGuard)
        {
        }

        public static readonly Guid Id = Guid.Parse("E1A7C3B9-4D26-4F80-9B35-7C2E6A8D5F01");

        public Guid PlugInId => Id;

        public int DataVersion => 1;

        public IEnumerable<Guid> DependsOn => [TestPlugInId];

        public bool IsApplicable(PlugInDataContext context)
        {
            _ = context;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            _ = scope;
            return default;
        }
    }
}
