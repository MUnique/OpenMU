// <copyright file="AccountEditOperationsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using Account = MUnique.OpenMU.DataModel.Entities.Account;
using BasicAccount = MUnique.OpenMU.Persistence.BasicModel.Account;
using BasicCharacter = MUnique.OpenMU.Persistence.BasicModel.Character;

/// <summary>Verifies that edits of saved accounts never compete with a game server which holds the same account.</summary>
[TestFixture]
[NonParallelizable]
public sealed class AccountEditOperationsTests
{
    private readonly GameConfiguration _configuration = new();

    /// <summary>The presence tells the editor who holds the account, and leaves no reservation behind.</summary>
    [Test]
    public async Task PresenceIsDeterminedAsync()
    {
        var login = new MUnique.OpenMU.LoginServer.LoginServer();
        var guard = CreateGuard(login, isOfflineLeveling: false);
        Assert.That((await guard.GetPresenceAsync("tester", default).ConfigureAwait(false)).Presence, Is.EqualTo(AccountPresence.Offline));
        Assert.That(await login.TryLoginAsync("tester", 3).ConfigureAwait(false), Is.True, "The probe must not block the login.");
        Assert.That(await guard.GetPresenceAsync("TESTER", default).ConfigureAwait(false), Is.EqualTo((AccountPresence.Online, (int?)3)));
        await login.LogOffAsync("tester", 3).ConfigureAwait(false);
        await login.TryReserveAccountAsync("tester", 1000).ConfigureAwait(false);
        Assert.That((await guard.GetPresenceAsync("tester", default).ConfigureAwait(false)).Presence, Is.EqualTo(AccountPresence.Unavailable));
    }

    /// <summary>An offline leveling character is unknown to the login server, but still held by its game server.</summary>
    [Test]
    public async Task OfflineLevelingAccountIsRefusedAsync()
    {
        var login = new MUnique.OpenMU.LoginServer.LoginServer();
        var guard = CreateGuard(login, isOfflineLeveling: true);
        Assert.That(await guard.GetPresenceAsync("tester", default).ConfigureAwait(false), Is.EqualTo((AccountPresence.OfflineLeveling, (int?)1)));
        var executed = false;
        ValueTask<bool> ExecuteAsync()
        {
            executed = true;
            return ValueTask.FromResult(true);
        }

        Assert.ThrowsAsync<AdminOperationException>(async () => await guard.RunReservedAsync("tester", ExecuteAsync, default).ConfigureAwait(false));
        Assert.That(executed, Is.False);
        Assert.That(await login.TryLoginAsync("tester", 0).ConfigureAwait(false), Is.True, "The reservation must be released.");
    }

    /// <summary>A game server which doesn't answer could hold the account, so the edit is refused.</summary>
    [Test]
    public void UnknownOfflineLevelingIsRefused()
    {
        var server = CreateServer(false);
        server.As<IGameServerAdministration>().Setup(s => s.IsOfflineLevelingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException());
        var guard = CreateGuard(new MUnique.OpenMU.LoginServer.LoginServer(), server);
        Assert.ThrowsAsync<AdminOperationException>(async () => await guard.RunReservedAsync("tester", () => ValueTask.FromResult(true), default).ConfigureAwait(false));
    }

    /// <summary>The account can't log in while its editor saves.</summary>
    [Test]
    public async Task LoginIsBlockedDuringSaveAsync()
    {
        var login = new MUnique.OpenMU.LoginServer.LoginServer();
        var (operations, account, editContext, _) = this.CreateOperations(login);
        bool? couldLogin = null;
        editContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(async () =>
        {
            couldLogin = await login.TryLoginAsync("tester", 0).ConfigureAwait(false);
            return true;
        });
        var state = await operations.GetStateAsync(account.Id, default).ConfigureAwait(false);
        var result = await operations.SaveAsync(account, editContext.Object, state.Version, "Account", default).ConfigureAwait(false);
        Assert.That(result.Status, Is.EqualTo(AccountSaveStatus.Saved));
        Assert.That(couldLogin, Is.False);
        Assert.That(await login.TryLoginAsync("tester", 0).ConfigureAwait(false), Is.True);
    }

    /// <summary>Data which a finished session saved after the editor was opened is never overwritten.</summary>
    [Test]
    public async Task ChangeSinceOpeningIsNotOverwrittenAsync()
    {
        var audit = new InMemoryAdminAuditRepository();
        var (operations, account, editContext, saved) = this.CreateOperations(new MUnique.OpenMU.LoginServer.LoginServer(), audit);
        var state = await operations.GetStateAsync(account.Id, default).ConfigureAwait(false);
        saved.Characters.Single().Experience = 4711;
        var result = await operations.SaveAsync(account, editContext.Object, state.Version, "Account", default).ConfigureAwait(false);
        Assert.That(result.Status, Is.EqualTo(AccountSaveStatus.ChangedMeanwhile));
        editContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        Assert.That((await audit.ReadAsync(0, 10).ConfigureAwait(false)).Items.Single().Outcome, Is.EqualTo("Refused"));
    }

    /// <summary>Saving is refused while the player is in the game.</summary>
    [Test]
    public async Task OnlineAccountIsNotSavedAsync()
    {
        var login = new MUnique.OpenMU.LoginServer.LoginServer();
        var (operations, account, editContext, _) = this.CreateOperations(login);
        var state = await operations.GetStateAsync(account.Id, default).ConfigureAwait(false);
        await login.TryLoginAsync("tester", 0).ConfigureAwait(false);
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.SaveAsync(account, editContext.Object, state.Version, "Account", default).ConfigureAwait(false));
        editContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The order of the rows is up to the database, so it doesn't count as change.</summary>
    [Test]
    public async Task FingerprintIgnoresOrderAsync()
    {
        var first = CreateAccount();
        var second = CreateAccount();
        var other = Guid.NewGuid();
        first.RawCharacters.Add(new BasicCharacter { Id = other, Name = "Other", CreateDate = DateTime.UnixEpoch });
        second.RawCharacters.Clear();
        second.RawCharacters.Add(new BasicCharacter { Id = other, Name = "Other", CreateDate = DateTime.UnixEpoch });
        second.RawCharacters.Add(first.RawCharacters.First());
        var expected = await AccountFingerprint.CreateAsync(first, default).ConfigureAwait(false);
        Assert.That(await AccountFingerprint.CreateAsync(second, default).ConfigureAwait(false), Is.EqualTo(expected));
        second.RawCharacters.First().Name = "Renamed";
        Assert.That(await AccountFingerprint.CreateAsync(second, default).ConfigureAwait(false), Is.Not.EqualTo(expected));
    }

    /// <summary>Checks the versions with separate contexts of the real persistence.</summary>
    /// <remarks>Run alone with OPENMU_TEST_MCP_POSTGRES pointing to an empty disposable PostgreSQL database.</remarks>
    [Test]
    [Explicit("Requires an empty disposable PostgreSQL database and a separate test process.")]
    public async Task PostgreSqlAccountIsProtectedAsync()
    {
        ConnectionConfigurator.Initialize(new PostgreSqlTestDatabaseSettings(Environment.GetEnvironmentVariable("OPENMU_TEST_MCP_POSTGRES")!));
        await using (var schema = new EntityDataContext())
        {
            await schema.GetService<IRelationalDatabaseCreator>().CreateTablesAsync().ConfigureAwait(false);
        }

        var provider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        using (var setup = provider.CreateNewContext())
        {
            setup.CreateNew<GameConfiguration>();
            await setup.SaveChangesAsync().ConfigureAwait(false);
        }

        using IDataSource<GameConfiguration> configurations = new GameConfigurationDataSource(NullLogger<GameConfigurationDataSource>.Instance, provider);
        var configuration = await configurations.GetOwnerAsync().ConfigureAwait(false);
        Guid id;
        using (var setup = provider.CreateNewPlayerContext(configuration))
        {
            var created = setup.CreateNew<Account>();
            created.LoginName = "tester";
            created.PasswordHash = "hash";
            created.Vault = setup.CreateNew<ItemStorage>();
            id = created.GetId();
            await setup.SaveChangesAsync().ConfigureAwait(false);
        }

        var operations = new AccountEditOperations(provider, configurations, CreateGuard(new MUnique.OpenMU.LoginServer.LoginServer(), false), AdminOperationTestServices.CreateExecutor());
        using var editor = provider.CreateNewPlayerContext(configuration);
        var state = await operations.GetStateAsync(id, default).ConfigureAwait(false);
        var account = (await editor.GetByIdAsync<Account>(id).ConfigureAwait(false))!;
        account.Vault!.Money = 100;
        var result = await operations.SaveAsync(account, editor, state.Version, "Account", default).ConfigureAwait(false);
        Assert.That(result.Status, Is.EqualTo(AccountSaveStatus.Saved));

        // A second save of the same editor must not mistake its own first save for a foreign change.
        account.Vault!.Money = 200;
        result = await operations.SaveAsync(account, editor, result.Version, "Account", default).ConfigureAwait(false);
        Assert.That(result.Status, Is.EqualTo(AccountSaveStatus.Saved));

        using (var session = provider.CreateNewPlayerContext(configuration))
        {
            var played = (await session.GetByIdAsync<Account>(id).ConfigureAwait(false))!;
            Assert.That(played.Vault!.Money, Is.EqualTo(200));
            played.Vault!.Money = 5000;
            await session.SaveChangesAsync().ConfigureAwait(false);
        }

        account.Vault!.Money = 300;
        result = await operations.SaveAsync(account, editor, result.Version, "Account", default).ConfigureAwait(false);
        Assert.That(result.Status, Is.EqualTo(AccountSaveStatus.ChangedMeanwhile));
        using var check = provider.CreateNewPlayerContext(configuration);
        Assert.That((await check.GetByIdAsync<Account>(id).ConfigureAwait(false))!.Vault!.Money, Is.EqualTo(5000));
    }

    /// <summary>An operator can neither grant nor edit privileges with the editor, an administrator can.</summary>
    [TestCase(AccountState.GameMaster, AccountState.Normal, CharacterStatus.Normal)]
    [TestCase(AccountState.Normal, AccountState.GameMaster, CharacterStatus.Normal)]
    [TestCase(AccountState.Normal, AccountState.Normal, CharacterStatus.GameMaster)]
    public async Task PrivilegedChangeNeedsAdministratorAsync(AccountState savedState, AccountState editedState, CharacterStatus editedStatus)
    {
        foreach (var role in new[] { AdminRoles.Operator, AdminRoles.Administrator })
        {
            var (operations, account, editContext, saved) = this.CreateOperations(new MUnique.OpenMU.LoginServer.LoginServer(), role: role);
            saved.State = savedState;
            account.State = editedState;
            account.Characters.Single().CharacterStatus = editedStatus;
            var state = await operations.GetStateAsync(account.Id, default).ConfigureAwait(false);
            async Task SaveAsync() => await operations.SaveAsync(account, editContext.Object, state.Version, "Account", default).ConfigureAwait(false);
            if (role == AdminRoles.Operator)
            {
                Assert.ThrowsAsync<AdminOperationException>(SaveAsync);
                editContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
            }
            else
            {
                await SaveAsync().ConfigureAwait(false);
                editContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
            }
        }
    }

    /// <summary>The login server doesn't know an offline leveling account, but its game server disconnects it.</summary>
    [Test]
    public async Task OfflineLevelingAccountIsDisconnectedAsync()
    {
        var server = CreateServer(true);
        server.Setup(s => s.DisconnectAccountAsync("tester")).ReturnsAsync(true);
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer> { server.Object });
        var guard = new OfflineAccountGuard(new MUnique.OpenMU.LoginServer.LoginServer(), servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        var players = new PlayerWriteOperations(servers.Object, guard, new AccountWriteOperations(Mock.Of<IPersistenceContextProvider>(), Mock.Of<IDataSource<GameConfiguration>>(), guard, AdminOperationTestServices.CreateExecutor()), AdminOperationTestServices.CreateExecutor());
        var result = await players.DisconnectAsync("tester", default).ConfigureAwait(false);
        Assert.That(result["disconnected"]!.GetValue<bool>(), Is.True);
        server.Verify(s => s.DisconnectAccountAsync("tester"), Times.Once);
    }

    private static BasicAccount CreateAccount()
    {
        var account = new BasicAccount { Id = new Guid("11111111-1111-1111-1111-111111111111"), LoginName = "tester", RegistrationDate = DateTime.UnixEpoch, LastSeenDate = DateTime.UnixEpoch };
        account.RawCharacters.Add(new BasicCharacter { Id = new Guid("22222222-2222-2222-2222-222222222222"), Name = "Hero", CreateDate = DateTime.UnixEpoch });
        return account;
    }

    private static Mock<IGameServer> CreateServer(bool isOfflineLeveling)
    {
        var server = new Mock<IGameServer>();
        server.SetupGet(s => s.Id).Returns(1);
        server.SetupGet(s => s.ServerState).Returns(ServerState.Started);
        server.As<IGameServerAdministration>().Setup(s => s.IsOfflineLevelingAsync("tester", It.IsAny<CancellationToken>())).ReturnsAsync(isOfflineLeveling);
        return server;
    }

    private static OfflineAccountGuard CreateGuard(ILoginServer login, bool isOfflineLeveling) => CreateGuard(login, CreateServer(isOfflineLeveling));

    private static OfflineAccountGuard CreateGuard(ILoginServer login, Mock<IGameServer> server)
    {
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer> { server.Object });
        return new OfflineAccountGuard(login, servers.Object, NullLogger<OfflineAccountGuard>.Instance);
    }

    private (AccountEditOperations Operations, BasicAccount Edited, Mock<IContext> EditContext, BasicAccount Saved) CreateOperations(ILoginServer login, InMemoryAdminAuditRepository? audit = null, string? role = null)
    {
        var saved = CreateAccount();
        var context = new Mock<IPlayerContext>();
        context.Setup(c => c.GetByIdAsync<Account>(saved.Id, It.IsAny<CancellationToken>())).ReturnsAsync(saved);
        context.Setup(c => c.GetAccountLoginStateAsync(saved.Id, It.IsAny<CancellationToken>())).ReturnsAsync(("tester", AccountState.Normal));
        var persistence = new Mock<IPersistenceContextProvider>();
        persistence.Setup(p => p.CreateNewPlayerContext(this._configuration)).Returns(context.Object);
        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        var editContext = new Mock<IContext>();
        editContext.SetupGet(c => c.HasChanges).Returns(true);
        editContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var operations = new AccountEditOperations(persistence.Object, configurations.Object, CreateGuard(login, false), AdminOperationTestServices.CreateExecutor(actor: () => new AdminActor("test-id", "test", "panel", [role ?? AdminRoles.Operator]), audit: audit));
        return (operations, CreateAccount(), editContext, saved);
    }
}
