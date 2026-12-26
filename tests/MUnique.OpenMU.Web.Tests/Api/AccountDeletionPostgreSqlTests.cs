// <copyright file="AccountDeletionPostgreSqlTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Api;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>Checks that the deletion of an account leaves no rows behind, which depends on the foreign keys of the database.</summary>
/// <remarks>Run alone with OPENMU_TEST_MCP_POSTGRES pointing to an empty disposable PostgreSQL database.</remarks>
[TestFixture]
[Explicit("Requires an empty disposable PostgreSQL database and a separate test process.")]
[NonParallelizable]
public sealed class AccountDeletionPostgreSqlTests
{
    private static readonly string[] Tables = ["Account", "Character", "ItemStorage", "Item", "WaitingItem", "LetterHeader", "LetterBody", "AppearanceData", "InboxEntry"];

    /// <summary>The vault, the inventories, the waiting items and the received letters are deleted with the account.</summary>
    [Test]
    public async Task DeletionLeavesNoRowsBehindAsync()
    {
        var connection = Environment.GetEnvironmentVariable("OPENMU_TEST_MCP_POSTGRES");
        Assert.That(connection, Is.Not.Null.And.Not.Empty, "Set OPENMU_TEST_MCP_POSTGRES to an empty disposable database.");
        ConnectionConfigurator.Initialize(new PostgreSqlTestDatabaseSettings(connection!));
        var provider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        await provider.ApplyAllPendingUpdatesAsync().ConfigureAwait(false);
        await using var database = new EntityDataContext();
        using (var setup = provider.CreateNewContext())
        {
            var configuration = setup.CreateNew<GameConfiguration>();
            var definition = setup.CreateNew<ItemDefinition>();
            definition.Width = 1;
            definition.Height = 1;
            configuration.Items.Add(definition);
            configuration.CharacterClasses.Add(setup.CreateNew<CharacterClass>());
            await setup.SaveChangesAsync().ConfigureAwait(false);
        }

        using IDataSource<GameConfiguration> source = new GameConfigurationDataSource(NullLogger<GameConfigurationDataSource>.Instance, provider);
        var gameConfiguration = await source.GetOwnerAsync().ConfigureAwait(false);
        using (var context = provider.CreateNewPlayerContext(gameConfiguration))
        {
            CreateAccount(context, gameConfiguration.Items.Single(), gameConfiguration.CharacterClasses.Single());
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        foreach (var table in Tables)
        {
            Assert.That(await CountRowsAsync(database, table).ConfigureAwait(false), Is.GreaterThan(0), table);
        }

        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns([]);
        var guard = new OfflineAccountGuard(new MUnique.OpenMU.LoginServer.LoginServer(), servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        var operations = new AccountWriteOperations(provider, source, guard, AdminOperationTestServices.CreateExecutor());
        await operations.DeleteAsync("leaver", CancellationToken.None).ConfigureAwait(false);

        foreach (var table in Tables)
        {
            Assert.That(await CountRowsAsync(database, table).ConfigureAwait(false), Is.Zero, table);
        }
    }

    private static void CreateAccount(IContext context, ItemDefinition definition, CharacterClass characterClass)
    {
        var account = context.CreateNew<Account>();
        account.LoginName = "leaver";
        account.PasswordHash = string.Empty;
        account.Vault = context.CreateNew<ItemStorage>();
        account.Vault.Items.Add(CreateItem(context, definition));

        var character = context.CreateNew<Character>();
        character.Name = "Leaver1";
        character.CharacterClass = characterClass;
        character.Inventory = context.CreateNew<ItemStorage>();
        character.Inventory.Items.Add(CreateItem(context, definition));
        account.Characters.Add(character);

        var waitingItem = context.CreateNew<WaitingItem>();
        waitingItem.Item = CreateItem(context, definition);
        waitingItem.AddedAt = DateTime.UtcNow;
        character.WaitingItems.Add(waitingItem);

        var inboxEntry = context.CreateNew<InboxEntry>();
        inboxEntry.CharacterId = character.Id;
        inboxEntry.Number = 1;
        inboxEntry.Attachments = context.CreateNew<ItemStorage>();
        inboxEntry.Attachments.Items.Add(CreateItem(context, definition));

        var letter = context.CreateNew<LetterHeader>();
        letter.SenderName = "Friend";
        letter.ReceiverName = character.Name;
        letter.Subject = "Hello";
        letter.LetterDate = DateTime.UtcNow;
        character.Letters.Add(letter);
        var body = context.CreateNew<LetterBody>();
        body.Header = letter;
        body.Message = "Hello";
        body.SenderAppearance = context.CreateNew<AppearanceData>();
    }

    private static Item CreateItem(IContext context, ItemDefinition definition)
    {
        var item = context.CreateNew<Item>();
        item.Definition = definition;
        item.Durability = 1;
        return item;
    }

    private static Task<int> CountRowsAsync(DbContext database, string table)
    {
        var sql = "SELECT count(*)::int AS \"Value\" FROM data.\"" + table + "\"";
        return database.Database.SqlQueryRaw<int>(sql).SingleAsync();
    }
}
