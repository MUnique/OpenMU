// <copyright file="PlugInDataPostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.Json;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the plug-in data service with PostgreSQL: install, reset with extra rows, deletion in nested order and the
/// registry unique indexes. Set <c>OPENMU_TEST_POSTGRES</c> to the connection string of a disposable PostgreSQL server,
/// with a user which may create databases, to run it. It creates a database with a unique name and drops it afterwards.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class PlugInDataPostgreSqlTest
{
    private readonly string _databaseName = "openmu_plugin_data_" + Guid.NewGuid().ToString("N");
    private IDisposable? _connectionSettings;
    private PersistenceContextProvider _contextProvider = null!;

    private static Guid MossMerchantPlugInId => typeof(MossMerchantPlugIn).GUID;

    /// <summary>
    /// Creates the database with all migrations and the Season 6 data, which installs the Moss Merchant data.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("OPENMU_TEST_POSTGRES");
        if (string.IsNullOrEmpty(connectionString))
        {
            Assert.Ignore("Set OPENMU_TEST_POSTGRES to run the PostgreSQL tests of the plug-in data service.");
        }

        var server = new NpgsqlConnectionStringBuilder(connectionString);
        var databaseConnection = $"Server={server.Host};Port={server.Port};User Id={server.Username};Password={server.Password};Database={this._databaseName};Command Timeout=120;";
        this._connectionSettings = ConnectionConfigurator.UseTemporarily(new OneDatabaseSettingProvider(databaseConnection));

        if (!JsonConverterRegistry.Converters.OfType<LocalizedStringJsonConverter>().Any())
        {
            JsonConverterRegistry.RegisterConverter(new LocalizedStringJsonConverter());
        }

        if (!JsonConverterRegistry.Converters.OfType<BinaryAsHexJsonConverter>().Any())
        {
            JsonConverterRegistry.RegisterConverter(new BinaryAsHexJsonConverter());
        }

        this._contextProvider = new PersistenceContextProvider(new NullLoggerFactory(), null);
        await this._contextProvider.ApplyAllPendingUpdatesAsync().ConfigureAwait(false);
        await new VersionSeasonSix.DataInitialization(this._contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the database and brings back the previous connection settings.
    /// </summary>
    [OneTimeTearDown]
    public async Task DropDatabaseAsync()
    {
        if (this._connectionSettings is null)
        {
            return;
        }

        try
        {
            await using var context = new EntityDataContext();
            await context.Database.EnsureDeletedAsync().ConfigureAwait(false);
        }
        finally
        {
            this._connectionSettings.Dispose();
        }
    }

    /// <summary>
    /// Resetting removes extra rows of an owned store but keeps extra rows of a core map, which prevent the deletion as
    /// long as they reference the data; deleting and reinstalling removes and restores the nested store items in the
    /// right order.
    /// </summary>
    [Test]
    public async Task InstallResetAndDeleteKeepNestedRowsConsistentAsync()
    {
        var service = new PlugInDataService(this._contextProvider, PlugInDataSourceDiscovery.Discover());
        Guid extraItemId;
        Guid extraSpawnId;
        using (var context = this._contextProvider.CreateNewContext())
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

        await service.ResetAsync(MossMerchantPlugInId).ConfigureAwait(false);

        using (var context = this._contextProvider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            Assert.That(merchant.MerchantStore!.Items, Has.Count.EqualTo(5));
            Assert.That(merchant.MerchantStore.Items.Select(item => item.GetId()), Does.Not.Contain(extraItemId));
            Assert.That(configuration.Maps.Single(map => map.Number == 51 && map.Discriminator == 0).MonsterSpawns.Any(spawn => spawn.GetId() == extraSpawnId), Is.True);
        }

        // The extra spawn isn't part of the plug-in data, but still references its merchant.
        Assert.ThrowsAsync<PlugInDataInUseException>(async () => await service.DeleteAsync(MossMerchantPlugInId).ConfigureAwait(false));

        using (var context = this._contextProvider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.Monsters.Single(monster => monster.Number == 492).MerchantStore!.Items, Has.Count.EqualTo(5));
            var map = configuration.Maps.Single(map => map.Number == 51 && map.Discriminator == 0);
            var extraSpawn = map.MonsterSpawns.Single(spawn => spawn.GetId() == extraSpawnId);
            map.MonsterSpawns.Remove(extraSpawn);
            await context.DeleteAsync(extraSpawn).ConfigureAwait(false);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await service.DeleteAsync(MossMerchantPlugInId).ConfigureAwait(false);

        using (var context = this._contextProvider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.Items.Any(item => item.Group == 13 && item.Number is >= 71 and <= 75), Is.False);
            Assert.That(configuration.Monsters.Any(monster => monster.Number == 492), Is.False);
            Assert.That(configuration.Maps.SelectMany(map => map.MonsterSpawns).Any(spawn => spawn.MonsterDefinition?.Number == 492), Is.False);
            Assert.That((await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).Any(entry => entry.PlugInId == MossMerchantPlugInId), Is.False);
            Assert.That((await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Any(entry => entry.PlugInId == MossMerchantPlugInId), Is.False);
        }

        await service.InstallAsync(MossMerchantPlugInId).ConfigureAwait(false);

        using (var context = this._contextProvider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            Assert.That(merchant.MerchantStore!.Items, Has.Count.EqualTo(5));
            Assert.That(configuration.Items.Count(item => item.Group == 13 && item.Number is >= 71 and <= 75), Is.EqualTo(5));
            Assert.That(configuration.Maps.SelectMany(map => map.MonsterSpawns).Count(spawn => spawn.MonsterDefinition?.Number == 492), Is.EqualTo(1));
        }

        var withoutDataSource = new PlugInDataService(this._contextProvider, []);
        await withoutDataSource.DeleteAsync(MossMerchantPlugInId).ConfigureAwait(false);
        var remainingOrphans = await withoutDataSource.GetOrphanedAsync().ConfigureAwait(false);
        Assert.That(remainingOrphans.Select(orphan => orphan.PlugInId), Does.Not.Contain(MossMerchantPlugInId));

        await service.InstallAsync(MossMerchantPlugInId).ConfigureAwait(false);
    }

    /// <summary>
    /// The unique indexes reject a second installation of a plug-in, a second logical key of a plug-in and a second
    /// owner of the same row.
    /// </summary>
    [Test]
    public async Task RegistryUniqueIndexesRejectDuplicatesAsync()
    {
        using (var context = this._contextProvider.CreateNewContext())
        {
            var duplicate = context.CreateNew<PlugInDataInstallation>();
            duplicate.PlugInId = MossMerchantPlugInId;
            duplicate.Name = "Duplicate";
            duplicate.DataVersion = 1;
            duplicate.InstalledAt = DateTime.UtcNow;
            await AssertUniqueViolationAsync(context).ConfigureAwait(false);
        }

        Guid entityId;
        using (var context = this._contextProvider.CreateNewContext())
        {
            var existing = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).First(entry => entry.PlugInId == MossMerchantPlugInId);
            entityId = existing.EntityId;
            var duplicate = context.CreateNew<PlugInDataOwnership>();
            duplicate.PlugInId = existing.PlugInId;
            duplicate.LogicalKey = existing.LogicalKey;
            duplicate.EntityType = existing.EntityType;
            duplicate.EntityId = Guid.NewGuid();
            duplicate.CreationSequence = existing.CreationSequence + 1;
            await AssertUniqueViolationAsync(context).ConfigureAwait(false);
        }

        using (var context = this._contextProvider.CreateNewContext())
        {
            var duplicate = context.CreateNew<PlugInDataOwnership>();
            duplicate.PlugInId = Guid.NewGuid();
            duplicate.LogicalKey = "duplicate-entity-id";
            duplicate.EntityType = typeof(ItemDefinition).FullName!;
            duplicate.EntityId = entityId;
            duplicate.CreationSequence = 1;
            await AssertUniqueViolationAsync(context).ConfigureAwait(false);
        }
    }


    /// <summary>
    /// An activation edit which installs rows and then fails is rolled back as one unit by the edit transaction.
    /// </summary>
    [Test]
    public async Task FailedInstallInEditTransactionIsRolledBackAsync()
    {
        var plugInId = Guid.Parse("0E5D6C4B-2A91-4F73-9B18-3C7A8D1E5F26");
        using (var context = this._contextProvider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var plugInConfiguration = context.CreateNew<PlugInConfiguration>();
            plugInConfiguration.TypeId = plugInId;
            plugInConfiguration.IsActive = false;
            configuration.PlugInConfigurations.Add(plugInConfiguration);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var service = new PlugInDataService(this._contextProvider, [new FailingDataSource(plugInId)]);
        using (var context = this._contextProvider.CreateNewContext())
        {
            await ((IConfigurationEditContext)context).BeginConfigurationEditAsync(default).ConfigureAwait(false);
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            configuration.PlugInConfigurations.Single(entry => entry.TypeId == plugInId).IsActive = true;
            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await service.InstallInContextAsync(context, configuration, plugInId).ConfigureAwait(false));
        }

        using (var context = this._contextProvider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(configuration.PlugInConfigurations.Single(entry => entry.TypeId == plugInId).IsActive, Is.False);
            Assert.That(configuration.Items.Any(item => item.Group == FailingDataSource.Group && item.Number == FailingDataSource.Number), Is.False);
            Assert.That((await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).Any(entry => entry.PlugInId == plugInId), Is.False);
            Assert.That((await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Any(entry => entry.PlugInId == plugInId), Is.False);
        }
    }

    /// <summary>
    /// A PostgreSQL test does not bypass the shared cleanup checks: a reset preview reports an extra row without
    /// removing it.
    /// </summary>
    [Test]
    public async Task ResetPreviewDoesNotRemoveRowsAsync()
    {
        var service = new PlugInDataService(this._contextProvider, PlugInDataSourceDiscovery.Discover());
        Guid extraItemId;
        using (var context = this._contextProvider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var merchant = configuration.Monsters.Single(monster => monster.Number == 492);
            var extraItem = context.CreateNew<Item>();
            extraItem.ItemSlot = 63;
            merchant.MerchantStore!.Items.Add(extraItem);
            extraItemId = extraItem.GetId();
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var preview = await service.GetResetPreviewAsync(MossMerchantPlugInId).ConfigureAwait(false);

        Assert.That(preview.Select(row => row.Id), Does.Contain(extraItemId));
        using (var context = this._contextProvider.CreateNewContext())
        {
            Assert.That(await context.GetByIdAsync<Item>(extraItemId).ConfigureAwait(false), Is.Not.Null);
        }

        await service.ResetAsync(MossMerchantPlugInId).ConfigureAwait(false);
        await service.InstallAsync(MossMerchantPlugInId).ConfigureAwait(false);
    }

    private static async Task AssertUniqueViolationAsync(IContext context)
    {
        var exception = Assert.ThrowsAsync<PersistenceConflictException>(async () => await context.SaveChangesAsync().ConfigureAwait(false));
        Assert.That(exception!.InnerException?.InnerException, Is.InstanceOf<PostgresException>().With.Property(nameof(PostgresException.SqlState)).EqualTo(PostgresErrorCodes.UniqueViolation));
    }

    private sealed class FailingDataSource(Guid plugInId) : IPlugInDataSource
    {
        public const byte Group = 18;

        public const short Number = 901;

        public Guid PlugInId => plugInId;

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
                "failing-item",
                existing => existing.Group == Group && existing.Number == Number,
                created =>
                {
                    created.Group = Group;
                    created.Number = Number;
                    created.Name = "Failing item";
                });
            throw new InvalidOperationException("Synthetic install failure.");
        }
    }

    /// <summary>
    /// Gives every context the connection to the test database.
    /// </summary>
    private sealed class OneDatabaseSettingProvider : IDatabaseConnectionSettingProvider
    {
        private readonly string _connectionString;

        public OneDatabaseSettingProvider(string connectionString)
        {
            this._connectionString = connectionString;
        }

        public Task? Initialization => null;

        public Task InitializeAsync(CancellationToken cancellationToken)
            => cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;

        public ConnectionSetting GetConnectionSetting<TContextType>()
            where TContextType : DbContext
            => this.GetConnectionSetting(typeof(TContextType));

        public ConnectionSetting GetConnectionSetting(Type contextType)
            => new() { ContextTypeName = contextType.FullName, ConnectionString = this._connectionString, DatabaseEngine = DatabaseEngine.Npgsql };
    }
}
