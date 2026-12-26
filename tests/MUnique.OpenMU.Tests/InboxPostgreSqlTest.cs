// <copyright file="InboxPostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Globalization;
using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Inbox;
using MUnique.OpenMU.GameLogic.PlayerActions.Character;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.Json;
using MUnique.OpenMU.PlugIns;
using Npgsql;

/// <summary>
/// Tests the inbox with a PostgreSQL database: the sender and the player who claims an entry use different contexts,
/// and the items have to survive the deletion of the storage in which they were sent.
/// Set <c>OPENMU_TEST_POSTGRES</c> to the connection string of a disposable PostgreSQL server, with a user which
/// may create databases, to run it. It creates a database with a unique name and drops it afterwards.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class InboxPostgreSqlTest
{
    private const string LoginName = "test1";

    private const string CharacterName = "test1Dk";

    private readonly string _databaseName = "openmu_inbox_" + Guid.NewGuid().ToString("N");
    private IDisposable? _connectionSettings;
    private PersistenceContextProvider _contextProvider = null!;
    private GameConfiguration _configuration = null!;
    private Guid _characterId;

    /// <summary>
    /// Creates the database with the test accounts.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("OPENMU_TEST_POSTGRES");
        if (string.IsNullOrEmpty(connectionString))
        {
            Assert.Ignore("Set OPENMU_TEST_POSTGRES to run the PostgreSQL tests of the inbox.");
        }

        // The migrations read the role names from 'User Id=...;' and their passwords from 'Password=...;'.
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
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(this._contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, true).ConfigureAwait(false);

        using var context = this._contextProvider.CreateNewConfigurationContext();
        this._configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        this._characterId = await QueryAsync<Guid>($"""SELECT "Id" AS "Value" FROM data."Character" WHERE "Name" = '{CharacterName}'""").ConfigureAwait(false);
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
    /// Tests that a player who is already in the game gets the sent item and money, that they survive, and that the claimed entry keeps its number.
    /// </summary>
    [Test]
    [Order(1)]
    public async Task ClaimedItemMovesToInventoryAsync()
    {
        await using var player = await this.CreatePlayerAsync().ConfigureAwait(false);
        var money = player.Money;

        var delivery = await InboxSender.SendAsync(this._contextProvider, this._configuration, this.CreateParcel("test:claim", 1000)).ConfigureAwait(false);
        Assert.That((delivery!.Number, delivery.Letter!.ReceiverName), Is.EqualTo((1, CharacterName)));
        Assert.That(await QueryAsync<int>($"""SELECT count(*)::int AS "Value" FROM data."LetterHeader" WHERE "Id" = '{delivery.Letter!.Id}' AND "ReceiverId" = '{this._characterId}'""").ConfigureAwait(false), Is.EqualTo(1));
        var sentItem = await QueryAsync<Guid>("""SELECT i."Id" AS "Value" FROM data."Item" i JOIN data."InboxEntry" e ON e."AttachmentsId" = i."ItemStorageId" """).ConfigureAwait(false);
        var sentStorage = await QueryAsync<Guid>("""SELECT "AttachmentsId" AS "Value" FROM data."InboxEntry" """).ConfigureAwait(false);

        var itemCount = player.Inventory!.Items.Count();

        await player.ClaimInboxAsync(1).ConfigureAwait(false);
        await player.ClaimInboxAsync(1).ConfigureAwait(false);

        Assert.That(player.Inventory.Items.Count(), Is.EqualTo(itemCount + 1));
        Assert.That(player.Money, Is.EqualTo(money + 1000));
        Assert.That(
            await QueryAsync<int>($"""
                SELECT count(*)::int AS "Value" FROM data."Item" i
                JOIN data."Character" c ON c."InventoryId" = i."ItemStorageId" AND c."Id" = '{this._characterId}'
                JOIN data."ItemStorage" s ON s."Id" = c."InventoryId" AND s."Money" = {money + 1000}
                WHERE i."Id" = '{sentItem}' AND i."Level" = 7 AND EXISTS (SELECT 1 FROM data."ItemOptionLink" l WHERE l."ItemId" = i."Id")
                """).ConfigureAwait(false),
            Is.EqualTo(1));
        Assert.That(await QueryAsync<int>($"""SELECT count(*)::int AS "Value" FROM data."ItemStorage" WHERE "Id" = '{sentStorage}'""").ConfigureAwait(false), Is.Zero);
        Assert.That(await QueryAsync<int>("""SELECT count(*)::int AS "Value" FROM data."InboxEntry" WHERE "Number" = 1 AND "ClaimedAt" IS NOT NULL AND "AttachmentsId" IS NULL""").ConfigureAwait(false), Is.EqualTo(1));

        var repeated = await InboxSender.SendAsync(this._contextProvider, this._configuration, this.CreateParcel("test:claim", 1000)).ConfigureAwait(false);
        Assert.That((repeated!.Number, repeated.Letter is null), Is.EqualTo((1, true)));
        var next = await InboxSender.SendAsync(this._contextProvider, this._configuration, this.CreateParcel("test:next", 5)).ConfigureAwait(false);
        Assert.That(next!.Number, Is.EqualTo(2));
    }

    /// <summary>
    /// Tests that a character which is loaded later finds its entries, and that what doesn't fit stays in the database.
    /// </summary>
    [Test]
    [Order(2)]
    public async Task MoneyWhichDoesNotFitStaysAsync()
    {
        await InboxSender.SendAsync(this._contextProvider, this._configuration, this.CreateParcel("test:money", this._configuration.MaximumInventoryMoney)).ConfigureAwait(false);
        var number = await QueryAsync<int>("""SELECT "Number" AS "Value" FROM data."InboxEntry" WHERE "Reference" = 'test:money'""").ConfigureAwait(false);
        await using (var player = await this.CreatePlayerAsync().ConfigureAwait(false))
        {
            await player.ClaimInboxAsync(number).ConfigureAwait(false);
        }

        Assert.That(
            await QueryAsync<int>($"""
                SELECT s."Money" AS "Value" FROM data."InboxEntry" e JOIN data."ItemStorage" s ON s."Id" = e."AttachmentsId"
                WHERE e."Number" = {number} AND e."ClaimedAt" IS NULL AND NOT EXISTS (SELECT 1 FROM data."Item" i WHERE i."ItemStorageId" = s."Id")
                """).ConfigureAwait(false),
            Is.EqualTo(this._configuration.MaximumInventoryMoney));
    }

    /// <summary>
    /// Tests that parcels which are sent at the same time get different numbers, and the same reference is only added once.
    /// </summary>
    [Test]
    [Order(3)]
    public async Task ConcurrentParcelsGetDifferentNumbersAsync()
    {
        var parcels = new[] { "a", "a", "b", "c" }.Select(name => this.CreateParcel($"concurrent:{name}", 1)).ToList();
        var results = await Task.WhenAll(parcels.Select(parcel => Task.Run(async () => (await InboxSender.SendAsync(this._contextProvider, this._configuration, parcel).ConfigureAwait(false))!))).ConfigureAwait(false);
        Assert.That(results[0].Number, Is.EqualTo(results[1].Number));
        Assert.That(results.Select(result => result.Number).Distinct().Count(), Is.EqualTo(3));
        Assert.That(results.Count(result => result.Letter is not null), Is.EqualTo(3));
        Assert.That(await QueryAsync<int>("""SELECT count(*)::int AS "Value" FROM data."InboxEntry" WHERE "Reference" LIKE 'concurrent:%'""").ConfigureAwait(false), Is.EqualTo(3));
    }

    /// <summary>
    /// Tests that nothing is added for a character which doesn't exist.
    /// </summary>
    [Test]
    public async Task UnknownCharacterGetsNothingAsync()
    {
        var parcel = this.CreateParcel("test:nobody", 1) with { CharacterId = Guid.NewGuid() };
        Assert.That(await InboxSender.SendAsync(this._contextProvider, this._configuration, parcel).ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Tests that the deletion of a character waits for a parcel which is being added at the same time and then refuses,
    /// and that a character with letters is deleted completely when nothing waits in its inbox.
    /// </summary>
    [Test]
    public async Task CharacterIsOnlyDeletedWithoutWaitingParcelsAsync()
    {
        const string name = "test2Dk";
        var characterId = await QueryAsync<Guid>($"""SELECT "Id" AS "Value" FROM data."Character" WHERE "Name" = '{name}'""").ConfigureAwait(false);
        var parcel = this.CreateParcel("test:deleted", 1) with { CharacterId = characterId };
        await InboxSender.SendAsync(this._contextProvider, this._configuration, parcel).ConfigureAwait(false);
        await using var sender = new EntityDataContext();
        await sender.Database.ExecuteSqlRawAsync("""UPDATE data."InboxEntry" SET "ClaimedAt" = now() WHERE "Reference" = 'test:deleted'""").ConfigureAwait(false);

        await using var player = await this.CreatePlayerInCharacterSelectionAsync("test2").ConfigureAwait(false);
        var character = player.Account!.Characters.Single(c => c.Name == name);
        Assert.That(character.Letters, Has.Count.EqualTo(1));

        // Another process adds an entry, but didn't commit it yet.
        await using (var transaction = await sender.Database.BeginTransactionAsync().ConfigureAwait(false))
        {
            await sender.Database.ExecuteSqlAsync($"""
                INSERT INTO data."InboxEntry" ("Id", "CharacterId", "Number", "SenderName", "Subject", "Reference", "CreatedAt")
                VALUES ({Guid.NewGuid()}, {characterId}, 2, 'Admin', 'Test', 'test:concurrent-delete', now())
                """).ConfigureAwait(false);
            var deletion = Task.Run(async () => await DeleteAsync(player, name).ConfigureAwait(false));
            await Task.Delay(500).ConfigureAwait(false);
            Assert.That(deletion.IsCompleted, Is.False);
            await transaction.CommitAsync().ConfigureAwait(false);
            await deletion.ConfigureAwait(false);
        }

        VerifyResult(player, CharacterDeleteResult.Unsuccessful, 1);
        Assert.That(player.Account.Characters, Does.Contain(character));
        await sender.Database.ExecuteSqlRawAsync("""UPDATE data."InboxEntry" SET "ClaimedAt" = now() WHERE "Reference" = 'test:concurrent-delete'""").ConfigureAwait(false);

        // After a failure of the database, the next save of the player doesn't delete it.
        await sender.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION data.fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'test'; END $$;
            CREATE TRIGGER fail BEFORE DELETE ON data."Character" FOR EACH ROW EXECUTE FUNCTION data.fail();
            """).ConfigureAwait(false);
        await DeleteAsync(player, name).ConfigureAwait(false);
        await sender.Database.ExecuteSqlRawAsync("DROP FUNCTION data.fail() CASCADE").ConfigureAwait(false);
        VerifyResult(player, CharacterDeleteResult.Unsuccessful, 2);
        Assert.That(player.Account.Characters, Does.Contain(character));
        Assert.That(await player.SaveProgressAsync().ConfigureAwait(false), Is.True);
        Assert.That(await CountAsync("Character", "Id", characterId).ConfigureAwait(false), Is.EqualTo(1));

        await DeleteAsync(player, name).ConfigureAwait(false);

        VerifyResult(player, CharacterDeleteResult.Successful, 1);
        Assert.That(player.Account.Characters, Does.Not.Contain(character));
        Assert.That(await CountAsync("Character", "Id", characterId).ConfigureAwait(false), Is.Zero);
        Assert.That(await CountAsync("LetterHeader", "ReceiverId", characterId).ConfigureAwait(false), Is.Zero);
        Assert.That(await CountAsync("InboxEntry", "CharacterId", characterId).ConfigureAwait(false), Is.Zero);
        Assert.That(await CountAsync("Item", "ItemStorageId", character.Inventory!.GetId()).ConfigureAwait(false), Is.Zero);

        // The context of the player doesn't know the character anymore, so other changes are still saved.
        player.Account.EMail = "changed";
        Assert.That(await player.SaveProgressAsync().ConfigureAwait(false), Is.True);
        Assert.That(await QueryAsync<int>("""SELECT count(*)::int AS "Value" FROM data."Account" WHERE "LoginName" = 'test2' AND "EMail" = 'changed'""").ConfigureAwait(false), Is.EqualTo(1));
        Assert.That(await InboxSender.SendAsync(this._contextProvider, this._configuration, parcel).ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Tests that the items of an entry are deleted with it, no matter how the character is deleted.
    /// </summary>
    [Test]
    public async Task AttachmentsAreDeletedWithTheEntryAsync()
    {
        var characterId = await QueryAsync<Guid>("""SELECT "Id" AS "Value" FROM data."Character" WHERE "Name" = 'test3Dk'""").ConfigureAwait(false);
        await InboxSender.SendAsync(this._contextProvider, this._configuration, this.CreateParcel("test:cascade", 1) with { CharacterId = characterId }).ConfigureAwait(false);
        var storageId = await QueryAsync<Guid>("""SELECT "AttachmentsId" AS "Value" FROM data."InboxEntry" WHERE "Reference" = 'test:cascade'""").ConfigureAwait(false);
        Assert.That(await CountAsync("Item", "ItemStorageId", storageId).ConfigureAwait(false), Is.EqualTo(1));

        await using var context = new EntityDataContext();
        await context.Database.ExecuteSqlAsync($"""DELETE FROM data."LetterBody" WHERE "HeaderId" IN (SELECT "Id" FROM data."LetterHeader" WHERE "ReceiverId" = {characterId})""").ConfigureAwait(false);
        await context.Database.ExecuteSqlAsync($"""DELETE FROM data."Character" WHERE "Id" = {characterId}""").ConfigureAwait(false);

        Assert.That(await CountAsync("ItemStorage", "Id", storageId).ConfigureAwait(false), Is.Zero);
        Assert.That(await CountAsync("Item", "ItemStorageId", storageId).ConfigureAwait(false), Is.Zero);
    }

    private static ValueTask DeleteAsync(Player player, string characterName)
        => new DeleteCharacterAction().DeleteCharacterAsync(player, characterName, player.Account!.LoginName);

    private static void VerifyResult(Player player, CharacterDeleteResult result, int count)
        => Mock.Get(player.ViewPlugIns.GetPlugIn<IShowCharacterDeleteResponsePlugIn>()!).Verify(p => p.ShowCharacterDeleteResponseAsync(result), Times.Exactly(count));

    private static Task<int> CountAsync(string table, string column, Guid id)
        => QueryAsync<int>($"""SELECT count(*)::int AS "Value" FROM data."{table}" WHERE "{column}" = '{id}'""");

    private static async Task<T> QueryAsync<T>(string sql)
    {
        await using var context = new EntityDataContext();
        return (await context.Database.SqlQueryRaw<T>(sql).ToListAsync().ConfigureAwait(false)).Single();
    }

    private InboxParcel CreateParcel(string reference, int money)
    {
        var definition = this._configuration.Items.First(item => item is { Group: 0, Number: 3 });
        var item = new TemporaryItem { Definition = definition, Level = 7, Durability = definition.Durability };
        var luck = definition.PossibleItemOptions.SelectMany(options => options.PossibleOptions).First(option => option.OptionType == ItemOptionTypes.Luck);
        item.ItemOptions.Add(new ItemOptionLink { ItemOption = luck });
        return new InboxParcel(this._characterId, null, "Test", reference, [item], money, CultureInfo.InvariantCulture);
    }

    private async Task<Player> CreatePlayerInCharacterSelectionAsync(string loginName)
    {
        var mapInitializer = new MapInitializer(this._configuration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var gameContext = new GameContext(this._configuration, this._contextProvider, mapInitializer, new NullLoggerFactory(), new PlugInManager(null, new NullLoggerFactory(), null, null), NullDropGenerator.Instance, new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;
        var player = new DatabasePlayer(gameContext);
        player.Account = await player.PersistenceContext.GetAccountByLoginNameAsync(loginName).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.Authenticated).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.CharacterSelection).ConfigureAwait(false);
        return player;
    }

    private async Task<Player> CreatePlayerAsync()
    {
        var player = await this.CreatePlayerInCharacterSelectionAsync(LoginName).ConfigureAwait(false);
        await player.SetSelectedCharacterAsync(player.Account!.Characters.Single(character => character.Name == CharacterName)).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);

        // The test characters have a full inventory.
        foreach (var item in player.Inventory!.Items.Where(item => item.ItemSlot >= InventoryConstants.EquippableSlotsCount).ToList())
        {
            await player.Inventory.RemoveItemAsync(item).ConfigureAwait(false);
        }

        return player;
    }

    private sealed class DatabasePlayer(IGameContext gameContext) : Player(gameContext)
    {
        /// <inheritdoc />
        protected override ICustomPlugInContainer<IViewPlugIn> CreateViewPlugInContainer() => new MockViewPlugInContainer();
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
