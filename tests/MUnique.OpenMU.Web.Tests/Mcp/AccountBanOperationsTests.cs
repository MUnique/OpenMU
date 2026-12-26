// <copyright file="AccountBanOperationsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using Account = MUnique.OpenMU.DataModel.Entities.Account;
using Character = MUnique.OpenMU.DataModel.Entities.Character;

/// <summary>Verifies that bans are stored with their details, whether or not the player is online.</summary>
[TestFixture]
[NonParallelizable]
public sealed class AccountBanOperationsTests
{
    private GameConfiguration _configuration = new();
    private readonly MUnique.OpenMU.LoginServer.LoginServer _login = new();
    private readonly List<Action<Account>> _sessionSaves = [];
    private IPersistenceContextProvider _persistence = null!;
    private Func<Task<bool>>? _offlineLevelingCheck;

    /// <summary>Creates the account.</summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        this._configuration = new GameConfiguration();
        this._sessionSaves.Clear();
        this._offlineLevelingCheck = null;
        this._persistence = new InMemoryPersistenceContextProvider();
        await this.CreateAccountAsync("tester", AccountState.Normal, null).ConfigureAwait(false);
        await this._login.LogOffAsync("tester", 1).ConfigureAwait(false);
    }

    /// <summary>A ban by login or character name stores the end, the reason and who issued it.</summary>
    /// <param name="byCharacter">Whether the ban names the character.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task TemporaryBanIsStoredAsync(bool byCharacter)
    {
        var until = DateTimeOffset.UtcNow.AddHours(6);
        var accounts = this.CreateOperations();
        var result = byCharacter
            ? await new PlayerWriteOperations(Mock.Of<IServerProvider>(), new OfflineAccountGuard(this._login, Mock.Of<IServerProvider>(), NullLogger<OfflineAccountGuard>.Instance), accounts, AdminOperationTestServices.CreateExecutor()).BanAsync("Hero", until, "Abuse", default).ConfigureAwait(false)
            : await accounts.BanAsync("tester", until, "Abuse", default).ConfigureAwait(false);
        Assert.That(result["wasOnline"]!.GetValue<bool>(), Is.False);
        var account = await this.ReadAsync("tester").ConfigureAwait(false);
        Assert.That(account.State, Is.EqualTo(AccountState.TemporarilyBanned));
        Assert.That(account.BanUntil, Is.EqualTo(until.UtcDateTime));
        Assert.That(account.BanReason, Is.EqualTo("Abuse"));
        Assert.That(account.BannedBy, Is.EqualTo("test-admin"));
    }

    /// <summary>An online player is disconnected first, so that the save of its session doesn't overwrite the ban.</summary>
    [Test]
    public async Task OnlinePlayerIsDisconnectedFirstAsync()
    {
        await this._login.TryLoginAsync("tester", 1).ConfigureAwait(false);
        this._sessionSaves.Add(account => account.State = AccountState.Normal);
        var result = await this.CreateOperations().BanAsync("tester", null, "Abuse", default).ConfigureAwait(false);
        Assert.That(result["wasOnline"]!.GetValue<bool>(), Is.True);
        var account = await this.ReadAsync("tester").ConfigureAwait(false);
        Assert.That(account.State, Is.EqualTo(AccountState.Banned));
        Assert.That(account.BanUntil, Is.Null);
    }

    /// <summary>The account can't log in while the ban is saved. A login just before that is disconnected, too.</summary>
    [Test]
    public async Task LoginDuringBanCannotOverwriteItAsync()
    {
        var logins = new List<bool>();
        this._offlineLevelingCheck = async () =>
        {
            // The first check happens before the reservation, the next one after the login which slipped in was disconnected.
            logins.Add(await this._login.TryLoginAsync("tester", 1).ConfigureAwait(false));
            return false;
        };
        this._sessionSaves.Add(account =>
        {
            this._offlineLevelingCheck = null;
            account.State = AccountState.Normal;
        });
        var result = await this.CreateOperations().BanAsync("tester", null, "Abuse", default).ConfigureAwait(false);
        Assert.That(logins, Is.EqualTo(new[] { true }));
        Assert.That(result["wasOnline"]!.GetValue<bool>(), Is.True);
        Assert.That((await this.ReadAsync("tester").ConfigureAwait(false)).State, Is.EqualTo(AccountState.Banned));

        await this.CreateAccountAsync("other", AccountState.Normal, null).ConfigureAwait(false);
        logins.Clear();
        var checks = 0;
        this._offlineLevelingCheck = async () =>
        {
            if (++checks == 2)
            {
                logins.Add(await this._login.TryLoginAsync("other", 1).ConfigureAwait(false));
            }

            return false;
        };
        await this.CreateOperations().BanAsync("other", null, "Abuse", default).ConfigureAwait(false);
        Assert.That(logins, Is.EqualTo(new[] { false }), "The reservation must block the login.");
    }

    /// <summary>A game server which stops answering after the save doesn't hide that the ban was saved.</summary>
    [Test]
    public async Task FailedCheckAfterBanIsReportedAsync()
    {
        var checks = 0;
        this._offlineLevelingCheck = () => ++checks < 3 ? Task.FromResult(false) : throw new TimeoutException();
        var error = Assert.ThrowsAsync<AdminOperationException>(async () => await this.CreateOperations().BanAsync("tester", null, "Abuse", default).ConfigureAwait(false))!;
        Assert.That(error.Kind, Is.EqualTo(AdminOperationErrorKind.Uncertain));
        Assert.That(error.Message, Does.StartWith("The ban was saved"));
        Assert.That((await this.ReadAsync("tester").ConfigureAwait(false)).State, Is.EqualTo(AccountState.Banned));
    }

    /// <summary>A ban needs an end in the future and a reason.</summary>
    [Test]
    public async Task InvalidBansAreRefusedAsync()
    {
        var operations = this.CreateOperations();
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.BanAsync("tester", DateTimeOffset.UtcNow.AddMinutes(-1), "Abuse", default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.BanAsync("tester", null, " ", default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.UnbanAsync("tester", "Not banned", default).ConfigureAwait(false));
        Assert.That((await this.ReadAsync("tester").ConfigureAwait(false)).State, Is.EqualTo(AccountState.Normal));
    }

    /// <summary>An operator can't ban a game master.</summary>
    [Test]
    public async Task OperatorCannotBanGameMasterAsync()
    {
        await this.CreateAccountAsync("master", AccountState.GameMaster, null).ConfigureAwait(false);
        var operations = this.CreateOperations(() => new AdminActor("operator-id", "operator", "panel", [AdminRoles.Operator]));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.BanAsync("master", null, "Abuse", default).ConfigureAwait(false));
        Assert.That((await this.ReadAsync("master").ConfigureAwait(false)).State, Is.EqualTo(AccountState.GameMaster));
    }

    /// <summary>Lifting a ban removes its details.</summary>
    [Test]
    public async Task UnbanClearsDetailsAsync()
    {
        var operations = this.CreateOperations();
        await operations.BanAsync("tester", DateTimeOffset.UtcNow.AddDays(1), "Abuse", default).ConfigureAwait(false);
        await operations.UnbanAsync("tester", "Appeal accepted", default).ConfigureAwait(false);
        var account = await this.ReadAsync("tester").ConfigureAwait(false);
        Assert.That((account.State, account.BanUntil, account.BanReason, account.BannedBy), Is.EqualTo((AccountState.Normal, (DateTime?)null, (string?)null, (string?)null)));
    }

    /// <summary>The list starts with the temporary bans which end next, and leaves out the ones which are over.</summary>
    [Test]
    public async Task BannedAccountsAreOrderedAsync()
        => await this.VerifyOrderAsync().ConfigureAwait(false);

    /// <summary>The real persistence returns the banned accounts in the same order.</summary>
    /// <remarks>Run alone with OPENMU_TEST_MCP_POSTGRES pointing to an empty disposable PostgreSQL database.</remarks>
    [Test]
    [Explicit("Requires an empty disposable PostgreSQL database and a separate test process.")]
    public async Task PostgreSqlBannedAccountsAreOrderedAsync()
    {
        ConnectionConfigurator.Initialize(new PostgreSqlTestDatabaseSettings(Environment.GetEnvironmentVariable("OPENMU_TEST_MCP_POSTGRES")!));
        await using (var schema = new EntityDataContext())
        {
            await schema.GetService<IRelationalDatabaseCreator>().CreateTablesAsync().ConfigureAwait(false);
        }

        this._persistence = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        using (var setup = this._persistence.CreateNewContext())
        {
            setup.CreateNew<GameConfiguration>();
            await setup.SaveChangesAsync().ConfigureAwait(false);
        }

        using IDataSource<GameConfiguration> configurations = new GameConfigurationDataSource(NullLogger<GameConfigurationDataSource>.Instance, this._persistence);
        this._configuration = await configurations.GetOwnerAsync().ConfigureAwait(false);
        await this.VerifyOrderAsync().ConfigureAwait(false);
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        Assert.That(await context.GetAccountBanUntilAsync("over").ConfigureAwait(false), Is.LessThan(DateTime.UtcNow));
        Assert.That(await context.GetAccountBanUntilAsync("forever").ConfigureAwait(false), Is.Null);
        Assert.That((await context.GetAccountStatisticsAsync(DateTime.UtcNow).ConfigureAwait(false)).BannedAccountCount, Is.EqualTo(4));
    }

    private async Task VerifyOrderAsync()
    {
        var now = DateTime.UtcNow;
        await this.CreateAccountAsync("forever", AccountState.Banned, null).ConfigureAwait(false);
        await this.CreateAccountAsync("open", AccountState.TemporarilyBanned, null).ConfigureAwait(false);
        await this.CreateAccountAsync("late", AccountState.TemporarilyBanned, now.AddDays(7)).ConfigureAwait(false);
        await this.CreateAccountAsync("soon", AccountState.TemporarilyBanned, now.AddHours(1)).ConfigureAwait(false);
        await this.CreateAccountAsync("over", AccountState.TemporarilyBanned, now.AddHours(-1)).ConfigureAwait(false);
        var reads = new AccountReadOperations(this._persistence, this.CreateConfigurations(), this._login);
        var page = await reads.ListBannedAsync(0, 3, default).ConfigureAwait(false);
        Assert.That(page["total"]!.GetValue<int>(), Is.EqualTo(4));
        Assert.That(LoginNames(page), Is.EqualTo(new[] { "soon", "late", "open" }));
        Assert.That(LoginNames(await reads.ListBannedAsync(3, 3, default).ConfigureAwait(false)), Is.EqualTo(new[] { "forever" }));
        Assert.That((await reads.GetAsync("over", default).ConfigureAwait(false))["state"]!.GetValue<string>(), Is.EqualTo("Normal"));
    }

    private static IEnumerable<string> LoginNames(JsonObject page) => page["items"]!.AsArray().Select(item => item!["loginName"]!.GetValue<string>());

    private IDataSource<GameConfiguration> CreateConfigurations()
    {
        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        return configurations.Object;
    }

    private AccountWriteOperations CreateOperations(Func<AdminActor>? actor = null)
    {
        var server = new Mock<IGameServer>();
        server.SetupGet(s => s.Id).Returns(1);
        server.SetupGet(s => s.ServerState).Returns(ServerState.Started);
        server.As<IGameServerAdministration>().Setup(s => s.IsOfflineLevelingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(async () => this._offlineLevelingCheck is { } check && await check().ConfigureAwait(false));
        server.Setup(s => s.DisconnectAccountAsync("tester")).Returns(async () =>
        {
            using var session = this._persistence.CreateNewPlayerContext(this._configuration);
            var account = (await session.GetAccountByLoginNameAsync("tester").ConfigureAwait(false))!;
            this._sessionSaves.ForEach(save => save(account));
            await session.SaveChangesAsync().ConfigureAwait(false);
            await this._login.LogOffAsync("tester", 1).ConfigureAwait(false);
            return true;
        });
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer> { server.Object });
        var guard = new OfflineAccountGuard(this._login, servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        return new AccountWriteOperations(this._persistence, this.CreateConfigurations(), guard, AdminOperationTestServices.CreateExecutor(actor: actor));
    }

    private async Task CreateAccountAsync(string loginName, AccountState state, DateTime? until)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var account = context.CreateNew<Account>();
        account.LoginName = loginName;
        account.PasswordHash = "hash";
        AccountBan.Set(account, state, until, "Test", "admin");
        if (loginName == "tester")
        {
            var character = context.CreateNew<Character>();
            character.Name = "Hero";
            account.Characters.Add(character);
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    private async Task<Account> ReadAsync(string loginName)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        return (await context.GetAccountByLoginNameAsync(loginName).ConfigureAwait(false))!;
    }
}
