// <copyright file="PlayerDataPostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Tests.PostgreSql;

/// <summary>
/// Tests that the data of players is saved to a PostgreSQL database and loaded again without losing a value.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class PlayerDataPostgreSqlTest
{
    private PostgreSqlTestDatabase? _database;
    private PersistenceContextProvider _contextProvider = null!;
    private GameConfiguration _configuration = null!;
    private PlayerDataFiller _filler = null!;

    /// <summary>
    /// Creates the database with the configuration of Season 6.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        this._database = await PostgreSqlTestDatabase.CreateAsync().ConfigureAwait(false);
        this._contextProvider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        await new VersionSeasonSix.DataInitialization(this._contextProvider, NullLoggerFactory.Instance).CreateInitialDataAsync(1, false).ConfigureAwait(false);

        using var context = this._contextProvider.CreateNewConfigurationContext();
        this._configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        this._filler = new PlayerDataFiller(this._configuration);
    }

    /// <summary>
    /// Drops the database.
    /// </summary>
    [OneTimeTearDown]
    public async Task DropDatabaseAsync()
    {
        if (this._database is { } database)
        {
            await database.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that a new account is loaded with all of its values.
    /// </summary>
    [Test]
    public async Task NewAccountIsLoadedAsSavedAsync()
    {
        using var context = this.CreateContext();
        var account = await this.CreateAccountAsync(context).ConfigureAwait(false);

        await this.AssertIsSavedAsync(account).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that all changed values of a loaded account are saved.
    /// </summary>
    [Test]
    public async Task ChangedAccountIsLoadedAsSavedAsync()
    {
        using var context = this.CreateContext();
        var account = await this.LoadAsync(context, await this.CreateLoginNameOfNewAccountAsync().ConfigureAwait(false)).ConfigureAwait(false);

        this._filler.Fill(account, context);
        await SaveAsync(context).ConfigureAwait(false);

        await this.AssertIsSavedAsync(account).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that objects which are removed from a loaded account don't come back, and that the others stay.
    /// </summary>
    [Test]
    public async Task RemovedObjectsStayRemovedAsync()
    {
        using var context = this.CreateContext();
        var account = await this.LoadAsync(context, await this.CreateLoginNameOfNewAccountAsync().ConfigureAwait(false)).ConfigureAwait(false);

        Assert.That(await this._filler.RemoveFirstObjectsAsync(account, context).ConfigureAwait(false), Is.GreaterThan(0));
        await SaveAsync(context).ConfigureAwait(false);

        await this.AssertIsSavedAsync(account).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that an item changes its owner like in a trade, together with changes which weren't saved before, and that
    /// the new owner can change it afterwards.
    /// </summary>
    [Test]
    public async Task ItemIsHandedOverToOtherPlayerAsync()
    {
        using var giverContext = this.CreateContext();
        using var receiverContext = this.CreateContext();
        var giver = await this.LoadAsync(giverContext, await this.CreateLoginNameOfNewAccountAsync().ConfigureAwait(false)).ConfigureAwait(false);
        var receiver = await this.LoadAsync(receiverContext, await this.CreateLoginNameOfNewAccountAsync().ConfigureAwait(false)).ConfigureAwait(false);
        var giverItems = giver.Characters.First().Inventory!.Items;
        var receiverItems = receiver.Characters.First().Inventory!.Items;
        var savedItem = giverItems.First();
        savedItem.Level++;
        var newItem = giverContext.CreateNew<Item>();
        this._filler.Fill(newItem, giverContext);
        giverItems.Add(newItem);

        using (var tradeContext = this._contextProvider.CreateNewTradeContext())
        {
            foreach (var item in new[] { savedItem, newItem })
            {
                tradeContext.TakeOver(item, giverContext);
                giverItems.Remove(item);
                receiverItems.Add(item);
            }

            await SaveAsync(tradeContext).ConfigureAwait(false);
            receiverContext.AttachWithoutParent(savedItem);
            receiverContext.AttachWithoutParent(newItem);
        }

        savedItem.Durability++;
        newItem.Durability++;
        await SaveAsync(receiverContext).ConfigureAwait(false);
        await giverContext.SaveChangesAsync().ConfigureAwait(false);

        await this.AssertIsSavedAsync(giver).ConfigureAwait(false);
        await this.AssertIsSavedAsync(receiver).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that many players can load and save at the same time, without mixing up their data.
    /// </summary>
    [Test]
    public async Task ManyPlayersAreSavedAtTheSameTimeAsync()
    {
        const int playerCount = 20;
        var loginNames = new List<string>();
        for (var i = 0; i < playerCount; i++)
        {
            loginNames.Add(await this.CreateLoginNameOfNewAccountAsync().ConfigureAwait(false));
        }

        using var start = new SemaphoreSlim(0);
        var players = loginNames.Select((loginName, index) => Task.Run(async () =>
        {
            await start.WaitAsync().ConfigureAwait(false);
            using var context = this.CreateContext();
            var account = await this.LoadAsync(context, loginName).ConfigureAwait(false);
            for (var save = 1; save <= 3; save++)
            {
                foreach (var character in account.Characters)
                {
                    character.Experience = (1000 * index) + save;
                    character.Inventory!.Items.First().Durability = character.Experience;
                }

                await SaveAsync(context).ConfigureAwait(false);
            }

            await this.AssertIsSavedAsync(account).ConfigureAwait(false);
        })).ToList();
        start.Release(playerCount);
        await Task.WhenAll(players).ConfigureAwait(false);
    }

    private static async Task SaveAsync(IContext context)
        => Assert.That(await context.SaveChangesAsync().ConfigureAwait(false), Is.True);

    private IPlayerContext CreateContext() => this._contextProvider.CreateNewPlayerContext(this._configuration);

    private async Task<Account> CreateAccountAsync(IPlayerContext context)
    {
        var account = this._filler.CreateAccount(context);
        await SaveAsync(context).ConfigureAwait(false);
        return account;
    }

    private async Task<string> CreateLoginNameOfNewAccountAsync()
    {
        using var context = this.CreateContext();
        return (await this.CreateAccountAsync(context).ConfigureAwait(false)).LoginName;
    }

    private async Task<Account> LoadAsync(IPlayerContext context, string loginName)
    {
        var account = await context.GetAccountByLoginNameAsync(loginName).ConfigureAwait(false);
        Assert.That(account, Is.Not.Null, loginName);
        return account!;
    }

    private async Task AssertIsSavedAsync(Account expected)
    {
        using var context = this.CreateContext();
        var actual = await this.LoadAsync(context, expected.LoginName).ConfigureAwait(false);
        Assert.That(DataModelDescription.GetDifferences(DataModelDescription.DescribeWithIdentities(expected), DataModelDescription.DescribeWithIdentities(actual)), Is.Empty);
    }
}
