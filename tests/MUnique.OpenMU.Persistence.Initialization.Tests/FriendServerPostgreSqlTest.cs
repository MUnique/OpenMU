// <copyright file="FriendServerPostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.FriendServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Tests.PostgreSql;

/// <summary>
/// Tests the <see cref="FriendServer"/> with a PostgreSQL database.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class FriendServerPostgreSqlTest
{
    private const string Requester = "Requester";
    private const string Responder = "Responder";
    private const string UnknownName = "Nobody";

    private PostgreSqlTestDatabase? _database;
    private PersistenceContextProvider _contextProvider = null!;
    private Guid _requesterId;
    private Guid _responderId;

    /// <summary>
    /// Creates the database with two characters.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        this._database = await PostgreSqlTestDatabase.CreateAsync().ConfigureAwait(false);
        this._contextProvider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        await new Version075.DataInitialization(this._contextProvider, NullLoggerFactory.Instance).CreateInitialDataAsync(1, false).ConfigureAwait(false);

        using var configurationContext = this._contextProvider.CreateNewConfigurationContext();
        var configuration = (await configurationContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        this._requesterId = await this.CreateCharacterAsync(Requester, configuration).ConfigureAwait(false);
        this._responderId = await this.CreateCharacterAsync(Responder, configuration).ConfigureAwait(false);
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
    /// Removes the friendship of the previous test.
    /// </summary>
    [TearDown]
    public async Task DeleteFriendshipAsync()
    {
        await this.CreateServer().DeleteFriendAsync(Requester, Responder).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that only the names of characters are reported as existing.
    /// </summary>
    [Test]
    public async Task OnlyKnownCharactersExistAsync()
    {
        using var context = this._contextProvider.CreateNewFriendServerContext();

        Assert.That(await context.CharacterExistsAsync(Requester).ConfigureAwait(false), Is.True);
        Assert.That(await context.CharacterExistsAsync(UnknownName).ConfigureAwait(false), Is.False);
    }

    /// <summary>
    /// Tests that a request is shown to the other player when entering the game, and isn't a friendship yet.
    /// </summary>
    [Test]
    public async Task RequestIsOpenUntilAnsweredAsync()
    {
        Assert.That(await this.CreateServer().FriendRequestAsync(Requester, Responder).ConfigureAwait(false), Is.True);
        Assert.That(await this.CreateServer().FriendRequestAsync(Requester, Responder).ConfigureAwait(false), Is.False, "It's requested already.");

        var responder = await this.EnterGameAsync(this._responderId, Responder).ConfigureAwait(false);
        Assert.That(responder.OpenFriendRequests, Is.EqualTo(new[] { Requester }));
        Assert.That(responder.Friends, Is.Empty);
        Assert.That(await this.CreateServer().IsFriendAsync(Requester, Responder).ConfigureAwait(false), Is.False);
    }

    /// <summary>
    /// Tests that both players are friends after the request was accepted.
    /// </summary>
    [Test]
    public async Task AcceptedRequestIsFriendshipOfBothAsync()
    {
        await this.CreateServer().FriendRequestAsync(Requester, Responder).ConfigureAwait(false);
        await this.CreateServer().FriendResponseAsync(Responder, Requester, true).ConfigureAwait(false);

        var requester = await this.EnterGameAsync(this._requesterId, Requester).ConfigureAwait(false);
        var responder = await this.EnterGameAsync(this._responderId, Responder).ConfigureAwait(false);
        Assert.That(requester.Friends, Is.EqualTo(new[] { Responder }));
        Assert.That(responder.Friends, Is.EqualTo(new[] { Requester }));
        Assert.That(responder.OpenFriendRequests, Is.Empty);
        Assert.That(await this.CreateServer().IsFriendAsync(Requester, Responder).ConfigureAwait(false), Is.True);
        Assert.That(await this.CreateServer().IsFriendAsync(Responder, Requester).ConfigureAwait(false), Is.True);
    }

    /// <summary>
    /// Tests that a declined request is neither open nor a friendship.
    /// </summary>
    [Test]
    public async Task DeclinedRequestIsNoFriendshipAsync()
    {
        await this.CreateServer().FriendRequestAsync(Requester, Responder).ConfigureAwait(false);
        await this.CreateServer().FriendResponseAsync(Responder, Requester, false).ConfigureAwait(false);

        var responder = await this.EnterGameAsync(this._responderId, Responder).ConfigureAwait(false);
        Assert.That(responder.Friends, Is.Empty);
        Assert.That(responder.OpenFriendRequests, Is.Empty);
        Assert.That(await this.CreateServer().IsFriendAsync(Requester, Responder).ConfigureAwait(false), Is.False);
    }

    /// <summary>
    /// Tests that a deleted friendship is gone for both players, whoever deletes it.
    /// </summary>
    /// <param name="name">The name of the player who deletes the friendship.</param>
    /// <param name="friendName">The name of the deleted friend.</param>
    [TestCase(Requester, Responder)]
    [TestCase(Responder, Requester)]
    public async Task DeletedFriendshipIsGoneForBothAsync(string name, string friendName)
    {
        await this.CreateServer().FriendRequestAsync(Requester, Responder).ConfigureAwait(false);
        await this.CreateServer().FriendResponseAsync(Responder, Requester, true).ConfigureAwait(false);

        await this.CreateServer().DeleteFriendAsync(name, friendName).ConfigureAwait(false);

        Assert.That((await this.EnterGameAsync(this._requesterId, Requester).ConfigureAwait(false)).Friends, Is.Empty);
        Assert.That((await this.EnterGameAsync(this._responderId, Responder).ConfigureAwait(false)).Friends, Is.Empty);
    }

    /// <summary>
    /// Creates a new server, which doesn't know anything but the content of the database.
    /// </summary>
    private FriendServer CreateServer(IFriendNotifier? notifier = null)
        => new(notifier ?? Mock.Of<IFriendNotifier>(), Mock.Of<IChatServer>(), this._contextProvider, NullLogger<FriendServer>.Instance);

    private async ValueTask<MessengerInitializationData> EnterGameAsync(Guid characterId, string characterName)
    {
        MessengerInitializationData? result = null;
        var notifier = new Mock<IFriendNotifier>();
        notifier.Setup(n => n.InitializeMessengerAsync(It.IsAny<int>(), It.IsAny<MessengerInitializationData>()))
            .Callback((int _, MessengerInitializationData data) => result = data);
        await this.CreateServer(notifier.Object).PlayerEnteredGameAsync(0, characterId, characterName).ConfigureAwait(false);

        return result ?? throw new InvalidOperationException("The messenger wasn't initialized.");
    }

    private async ValueTask<Guid> CreateCharacterAsync(string name, GameConfiguration configuration)
    {
        using var context = this._contextProvider.CreateNewPlayerContext(configuration);
        var account = context.CreateNew<Account>();
        account.LoginName = name;
        account.PasswordHash = string.Empty;
        account.SecurityCode = string.Empty;
        var character = context.CreateNew<Character>();
        character.Name = name;
        character.CharacterClass = configuration.CharacterClasses.First();
        account.Characters.Add(character);
        await context.SaveChangesAsync().ConfigureAwait(false);
        return character.Id;
    }
}
