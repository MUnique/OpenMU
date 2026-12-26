// <copyright file="EconomyPostgreSqlTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework.Economy;
using MUnique.OpenMU.Persistence.EntityFramework.Json;
using MUnique.OpenMU.Persistence.EntityFramework.Search;
using MUnique.OpenMU.Persistence.Search;
using MUnique.OpenMU.PlugIns;

/// <summary>Verifies the queries of the economy reports with a real database and the test accounts.</summary>
/// <remarks>Run alone with OPENMU_TEST_MCP_POSTGRES pointing to an empty disposable PostgreSQL database.</remarks>
[TestFixture]
[Explicit("Requires an empty disposable PostgreSQL database and a separate test process.")]
[NonParallelizable]
public sealed class EconomyPostgreSqlTests
{
    private const string InventoryOf = """(SELECT "InventoryId" FROM data."Character" WHERE "Name" = '{0}')""";

    private static readonly Guid[] RareTypes = [ItemOptionTypes.Excellent.Id, ItemOptionTypes.AncientOption.Id, ItemOptionTypes.AncientBonus.Id, ItemOptionTypes.HarmonyOption.Id, ItemOptionTypes.SocketOption.Id];

    private EconomyRepository _repository = null!;

    /// <summary>Creates the data of the game with its test accounts.</summary>
    [OneTimeSetUp]
    public async Task CreateDataAsync()
    {
        var connection = Environment.GetEnvironmentVariable("OPENMU_TEST_MCP_POSTGRES");
        Assert.That(connection, Is.Not.Null.And.Not.Empty, "Set OPENMU_TEST_MCP_POSTGRES to an empty disposable database.");
        JsonConverterRegistry.RegisterConverter(new BinaryAsHexJsonConverter());
        ConnectionConfigurator.Initialize(new PostgreSqlTestDatabaseSettings(connection!));
        await using (var game = new EntityDataContext())
        {
            await game.Database.MigrateAsync().ConfigureAwait(false);
        }

        await using (var admin = new AdminPanelContext())
        {
            await admin.Database.MigrateAsync().ConfigureAwait(false);
        }

        var persistence = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(persistence, NullLoggerFactory.Instance).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var users = new Mock<IAdminUserRepository>();
        users.Setup(u => u.EnsureStorageAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        this._repository = new EconomyRepository(users.Object);
    }

    /// <summary>Releases the repository.</summary>
    [OneTimeTearDown]
    public void TearDown() => this._repository.Dispose();

    /// <summary>The money and items of the players are counted once, without the ones of bots.</summary>
    [Test]
    [Order(1)]
    public async Task CountsPlayersWithoutBotsAsync()
    {
        await ExecuteAsync("""UPDATE data."ItemStorage" SET "Money" = 0""").ConfigureAwait(false);
        await ExecuteAsync($"""UPDATE data."ItemStorage" SET "Money" = 2000000000 WHERE "Id" IN ({string.Format(InventoryOf, "test1Dk")}, {string.Format(InventoryOf, "test2Dk")}, {string.Format(InventoryOf, "test3Dk")})""").ConfigureAwait(false);
        await ExecuteAsync("""UPDATE data."ItemStorage" SET "Money" = 7 WHERE "Id" = (SELECT "VaultId" FROM data."Account" WHERE "LoginName" = 'test1')""").ConfigureAwait(false);
        await ExecuteAsync("""UPDATE data."Account" SET "IsBot" = true WHERE "LoginName" = 'test3'""").ConfigureAwait(false);

        var bless = await QueryAsync<Guid>("""SELECT "Id" AS "Value" FROM config."ItemDefinition" WHERE "Group" = 14 AND "Number" = 13""").ConfigureAwait(false);
        await InsertItemAsync(bless, "test1Dk", 60).ConfigureAwait(false);
        await InsertItemAsync(bless, "test3Dk", 60).ConfigureAwait(false);
        var expected = await QueryAsync<int>($"""
            SELECT count(*)::int AS "Value" FROM data."Item" i WHERE i."DefinitionId" = '{bless}' AND (
                i."ItemStorageId" IN (SELECT "InventoryId" FROM data."Character" c JOIN data."Account" a ON a."Id" = c."AccountId" WHERE a."LoginName" <> 'test3')
                OR i."ItemStorageId" IN (SELECT "VaultId" FROM data."Account" WHERE "LoginName" <> 'test3'))
            """).ConfigureAwait(false);

        var count = await this._repository.CountAsync([bless]).ConfigureAwait(false);
        Assert.That((count.InventoryZen, count.VaultZen), Is.EqualTo((4_000_000_000L, 7L)));
        Assert.That(count.Items.Sum(item => item.Items), Is.EqualTo(expected).And.Positive);
        Assert.That(count.Unreadable.WithoutDefinition, Is.Zero);

        var page = await this._repository.FindItemsAsync(bless, 0, 0, 10000).ConfigureAwait(false);
        Assert.That(page.Total, Is.EqualTo(expected));
        Assert.That(page.Items.Any(item => item is { CharacterName: "test1Dk", LoginName: "test1", Place: ItemPlace.Inventory, Slot: 60 }), Is.True);
        Assert.That(page.Items.Any(item => item.LoginName == "test3"), Is.False);
        Assert.That((await this._repository.FindItemsAsync(bless, 1, 0, 100).ConfigureAwait(false)).Total, Is.Zero);
        Assert.That((await this._repository.FindItemsAsync(bless, 0, expected - 1, 100).ConfigureAwait(false)).Items, Has.Count.EqualTo(1));
    }

    /// <summary>What waits in the inbox of a character belongs to its account, and claimed entries have no storage anymore.</summary>
    [Test]
    [Order(2)]
    public async Task CountsInboxesAsync()
    {
        var bless = await QueryAsync<Guid>("""SELECT "Id" AS "Value" FROM config."ItemDefinition" WHERE "Group" = 14 AND "Number" = 13""").ConfigureAwait(false);
        var before = await this._repository.CountAsync([bless]).ConfigureAwait(false);
        var storage = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO data."ItemStorage" ("Id", "Money") VALUES ('{storage}', 50);
            INSERT INTO data."InboxEntry" ("Id", "CharacterId", "Number", "SenderName", "Subject", "CreatedAt", "AttachmentsId")
                SELECT gen_random_uuid(), "Id", 1, 'Admin', 'Test', now(), '{storage}' FROM data."Character" WHERE "Name" = 'test1Dk';
            INSERT INTO data."InboxEntry" ("Id", "CharacterId", "Number", "SenderName", "Subject", "CreatedAt", "ClaimedAt")
                SELECT gen_random_uuid(), "Id", 2, 'Admin', 'Test', now(), now() FROM data."Character" WHERE "Name" = 'test1Dk';
            """).ConfigureAwait(false);
        var item = await InsertItemAsync(bless, "test1Dk", 0).ConfigureAwait(false);
        await ExecuteAsync($"""UPDATE data."Item" SET "ItemStorageId" = '{storage}' WHERE "Id" = '{item}'""").ConfigureAwait(false);

        var count = await this._repository.CountAsync([bless]).ConfigureAwait(false);
        Assert.That((count.InventoryZen, count.VaultZen), Is.EqualTo((before.InventoryZen + 50, before.VaultZen)));
        Assert.That(count.Items.Sum(i => i.Items), Is.EqualTo(before.Items.Sum(i => i.Items) + 1));
        Assert.That(count.Unreadable, Is.EqualTo(before.Unreadable));
        var page = await this._repository.FindItemsAsync(bless, 0, 0, 10000).ConfigureAwait(false);
        Assert.That(page.Items.Count(i => i is { Place: ItemPlace.Inbox, CharacterName: "test1Dk", LoginName: "test1" }), Is.EqualTo(1));
    }

    /// <summary>A copied rare item is found, even if it was upgraded. An item without the same options is not.</summary>
    [Test]
    [Order(2)]
    public async Task FindsCopiesOfRareItemsAsync()
    {
        var before = await this._repository.FindDuplicatesAsync(RareTypes, ItemOptionTypes.SocketOption.Id, 3, 0, 100).ConfigureAwait(false);
        var definition = await QueryAsync<Guid>("""SELECT "Id" AS "Value" FROM config."ItemDefinition" WHERE "Group" = 0 AND "Number" = 3""").ConfigureAwait(false);
        var options = $"""
            SELECT o."Id" FROM config."IncreasableItemOption" o WHERE o."OptionTypeId" = '{ItemOptionTypes.Excellent.Id}' ORDER BY o."Id"
            """;
        var original = await InsertItemAsync(definition, "test1Dk", 61).ConfigureAwait(false);
        var copy = await InsertItemAsync(definition, "test2Dk", 61, 5).ConfigureAwait(false);
        var other = await InsertItemAsync(definition, "test4Dk", 61).ConfigureAwait(false);
        foreach (var item in new[] { original, copy })
        {
            await AddOptionsAsync(item, $"{options} LIMIT 3").ConfigureAwait(false);
        }

        await AddOptionsAsync(other, $"{options} OFFSET 1 LIMIT 3").ConfigureAwait(false);
        var scan = await this._repository.FindDuplicatesAsync(RareTypes, ItemOptionTypes.SocketOption.Id, 3, 0, 100).ConfigureAwait(false);
        Assert.That(scan.IdenticalTotal, Is.EqualTo(before.IdenticalTotal + 1));
        var group = scan.Identical.Single(items => items.Items.Any(item => item.Id == original));
        Assert.That(group.Items.Select(item => (item.Id, item.CharacterName, item.Level)), Is.EqualTo(new[] { (original, "test1Dk", (byte)0), (copy, "test2Dk", (byte)5) }));
        Assert.That(group.Items[0].Options, Has.Count.EqualTo(3));
        Assert.That((await this._repository.FindDuplicatesAsync(RareTypes, ItemOptionTypes.SocketOption.Id, 4, 0, 100).ConfigureAwait(false)).Identical.SelectMany(items => items.Items).Any(item => item.Id == original), Is.False);

        // A copy is found as well when both belong to the same character.
        await ExecuteAsync($"""UPDATE data."Item" SET "ItemStorageId" = {string.Format(InventoryOf, "test1Dk")}, "ItemSlot" = 63 WHERE "Id" = '{copy}'""").ConfigureAwait(false);
        var sameOwner = await this._repository.FindDuplicatesAsync(RareTypes, ItemOptionTypes.SocketOption.Id, 3, 0, 100).ConfigureAwait(false);
        Assert.That(sameOwner.Identical.Single(items => items.Items.Any(item => item.Id == original)).Items.Select(item => item.CharacterName), Is.EqualTo(new[] { "test1Dk", "test1Dk" }));

        // Each group is on one page, and the total is known after the last one, too.
        var pages = new List<DuplicateScan>();
        for (var offset = 0; offset <= scan.IdenticalTotal; offset++)
        {
            pages.Add(await this._repository.FindDuplicatesAsync(RareTypes, ItemOptionTypes.SocketOption.Id, 3, offset, 1).ConfigureAwait(false));
        }

        Assert.That(pages.Select(page => page.IdenticalTotal), Is.All.EqualTo(scan.IdenticalTotal));
        Assert.That(pages.SelectMany(page => page.Identical).Select(items => items.Items[0].Id), Is.EqualTo(sameOwner.Identical.Select(items => items.Items[0].Id)));
        Assert.That(pages[^1].Identical, Is.Empty);

        // An option which doesn't exist anymore makes the item unreadable instead of equal to others.
        await ExecuteAsync($"""INSERT INTO data."ItemOptionLink" ("Id", "ItemId", "Level", "Index") VALUES (gen_random_uuid(), '{copy}', 0, 0)""").ConfigureAwait(false);
        scan = await this._repository.FindDuplicatesAsync(RareTypes, ItemOptionTypes.SocketOption.Id, 3, 0, 100).ConfigureAwait(false);
        Assert.That(scan.IdenticalTotal, Is.EqualTo(before.IdenticalTotal));
        Assert.That(scan.Unreadable.WithIncompleteOptions, Is.EqualTo(before.Unreadable.WithIncompleteOptions + 1));
    }

    /// <summary>An item which is stored in an inventory and waits for another character is found in both places.</summary>
    [Test]
    [Order(3)]
    public async Task FindsItemInTwoPlacesAsync()
    {
        var definition = await QueryAsync<Guid>("""SELECT "Id" AS "Value" FROM config."ItemDefinition" WHERE "Group" = 0 AND "Number" = 3""").ConfigureAwait(false);
        var item = await InsertItemAsync(definition, "test1Dk", 62).ConfigureAwait(false);
        Assert.That((await this._repository.FindDuplicatesAsync(RareTypes, ItemOptionTypes.SocketOption.Id, 3, 0, 1).ConfigureAwait(false)).InSeveralPlaces, Is.Empty);
        await ExecuteAsync($"""INSERT INTO data."WaitingItem" ("Id", "ItemId", "CharacterId", "Reason", "AddedAt") SELECT gen_random_uuid(), '{item}', "Id", 0, now() FROM data."Character" WHERE "Name" = 'test2Dk'""").ConfigureAwait(false);
        var scan = await this._repository.FindDuplicatesAsync(RareTypes, ItemOptionTypes.SocketOption.Id, 3, 0, 1).ConfigureAwait(false);
        Assert.That(scan.InSeveralPlaces.Select(place => (place.Id, place.CharacterName, place.Place)), Is.EqualTo(new[] { (item, "test1Dk", ItemPlace.Inventory), (item, "test2Dk", ItemPlace.Waiting) }));
        Assert.That(scan.InSeveralPlacesTotal, Is.EqualTo(1));
    }

    /// <summary>Names are found regardless of accents, and the ones which start with the text come first.</summary>
    [Test]
    [Order(4)]
    public async Task FindsNamesAsync()
    {
        await ExecuteAsync("""UPDATE data."Character" SET "Name" = U&'\00C9lan%' WHERE "Name" = 'test4Dk'""").ConfigureAwait(false);
        await ExecuteAsync("""INSERT INTO guild."Guild" ("Id", "Name", "Score") VALUES (gen_random_uuid(), 'MyElan', 0)""").ConfigureAwait(false);
        var search = new NameSearchRepository();
        var matches = await search.SearchAsync(" elAn", 5).ConfigureAwait(false);
        Assert.That(matches.Select(match => (match.Kind, match.Name, match.AccountName)), Is.EqualTo(new[] { (NameMatchKind.Character, "\u00C9lan%", "test4"), (NameMatchKind.Guild, "MyElan", (string?)null) }));
        Assert.That((await search.SearchAsync("n%", 5).ConfigureAwait(false)).Count, Is.EqualTo(1));

        // The case of other letters doesn't depend on the locale of the database.
        await ExecuteAsync("""UPDATE data."Character" SET "Name" = U&'\0414\0420\0410\041A' WHERE "Name" = 'test5Dk'""").ConfigureAwait(false);
        Assert.That((await search.SearchAsync("\u0434\u0440\u0430", 5).ConfigureAwait(false)).Single().AccountName, Is.EqualTo("test5"));

        // Without ICU, the names are still found, but the case of these letters could matter.
        await ExecuteAsync("""ALTER COLLATION pg_catalog."und-x-icu" RENAME TO "hidden-icu" """).ConfigureAwait(false);
        try
        {
            Assert.That((await new NameSearchRepository().SearchAsync("elan", 5).ConfigureAwait(false)).Count, Is.EqualTo(2));
            Assert.That((await new NameSearchRepository().SearchAsync("\u0414\u0420\u0410", 5).ConfigureAwait(false)).Single().AccountName, Is.EqualTo("test5"));
        }
        finally
        {
            await ExecuteAsync("""ALTER COLLATION pg_catalog."hidden-icu" RENAME TO "und-x-icu" """).ConfigureAwait(false);
        }

        await ExecuteAsync("""UPDATE data."Account" SET "LoginName" = 'atest1' WHERE "LoginName" = 'test5'""").ConfigureAwait(false);
        matches = await search.SearchAsync("test1", 5).ConfigureAwait(false);
        Assert.That(matches.Where(match => match.Kind == NameMatchKind.Account).Select(match => match.Name), Is.EqualTo(new[] { "test1", "atest1" }));
        Assert.That(matches.Count(match => match.Kind == NameMatchKind.Character), Is.InRange(1, 5));
    }

    /// <summary>A second sample of a day replaces the first one.</summary>
    [Test]
    public async Task KeepsOneSampleOfADayAsync()
    {
        var date = new DateOnly(2026, 5, 20);
        foreach (var zen in new[] { 1L, 3_000_000_000L })
        {
            await this._repository.SaveSampleAsync(new EconomySample { Date = date, CountedAt = DateTime.UtcNow, InventoryZen = zen, JewelsJson = """{"14-13":5}""" }).ConfigureAwait(false);
        }

        var samples = await this._repository.GetSamplesAsync(date).ConfigureAwait(false);
        Assert.That(samples.Select(sample => (sample.Date, sample.InventoryZen, sample.JewelsJson)), Is.EqualTo(new[] { (date, 3_000_000_000L, """{"14-13":5}""") }));
        Assert.That(await this._repository.GetSamplesAsync(date.AddDays(1)).ConfigureAwait(false), Is.Empty);
    }

    private static async Task<Guid> InsertItemAsync(Guid definition, string character, int slot, int level = 0)
    {
        var id = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO data."Item" ("Id", "ItemStorageId", "DefinitionId", "ItemSlot", "Durability", "Level", "HasSkill", "SocketCount")
            VALUES ('{id}', {string.Format(InventoryOf, character)}, '{definition}', {slot}, 1, {level}, false, 0)
            """).ConfigureAwait(false);
        return id;
    }

    private static Task AddOptionsAsync(Guid item, string options)
        => ExecuteAsync($"""INSERT INTO data."ItemOptionLink" ("Id", "ItemOptionId", "ItemId", "Level", "Index") SELECT gen_random_uuid(), o."Id", '{item}', 0, 0 FROM ({options}) o""");

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = new EntityDataContext();
        await context.Database.ExecuteSqlRawAsync(sql).ConfigureAwait(false);
    }

    private static async Task<T> QueryAsync<T>(string sql)
    {
        await using var context = new EntityDataContext();
        return (await context.Database.SqlQueryRaw<T>(sql).ToListAsync().ConfigureAwait(false)).Single();
    }
}
