// <copyright file="AccountDeletionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Api;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>
/// Tests for <see cref="AccountWriteOperations.DeleteAsync"/>.
/// </summary>
[TestFixture]
public class AccountDeletionTests
{
    private const string LoginName = "leaver";

    private const string CharacterName = "Leaver1";

    private InMemoryPersistenceContextProvider _persistenceContextProvider = null!;

    private InMemoryAdminAuditRepository _audit = null!;

    private MUnique.OpenMU.LoginServer.LoginServer _login = null!;

    /// <summary>
    /// Sets up an in-memory database with an account which has a character.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        this._audit = new InMemoryAdminAuditRepository();
        this._login = new MUnique.OpenMU.LoginServer.LoginServer();
        this._persistenceContextProvider = new InMemoryPersistenceContextProvider();
        using var context = this._persistenceContextProvider.CreateNewPlayerContext(new GameConfiguration());
        var account = context.CreateNew<Account>();
        account.LoginName = LoginName;
        var character = context.CreateNew<Character>();
        character.Name = CharacterName;
        account.Characters.Add(character);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// An offline account is deleted, and the deletion is audited.
    /// </summary>
    [Test]
    public async Task DeletesOfflineAccountAsync()
    {
        var result = await this.CreateOperations().DeleteAsync(LoginName, default).ConfigureAwait(false);

        Assert.That(result["deletedCharacters"]!.GetValue<int>(), Is.EqualTo(1));
        Assert.That(await this.GetAccountAsync().ConfigureAwait(false), Is.Null);
        Assert.That(await this._login.TryLoginAsync(LoginName, 0).ConfigureAwait(false), Is.True, "The reservation must be released.");
        var entry = (await this._audit.ReadAsync(0, 10).ConfigureAwait(false)).Items.Single();
        Assert.That(entry.Operation, Is.EqualTo("accounts_delete"));
        Assert.That(entry.Outcome, Is.EqualTo("Succeeded"));
    }

    /// <summary>
    /// An unknown account is reported.
    /// </summary>
    [Test]
    public void RefusesUnknownAccount()
    {
        Assert.ThrowsAsync<AdminOperationException>(async () => await this.CreateOperations().DeleteAsync("nobody", default).ConfigureAwait(false));
    }

    /// <summary>
    /// The game server keeps the account of an online player and would save it again, so it isn't deleted.
    /// </summary>
    [Test]
    public async Task RefusesOnlineAccountAsync()
    {
        await this._login.TryLoginAsync(LoginName, 0).ConfigureAwait(false);
        Assert.ThrowsAsync<AdminOperationException>(async () => await this.CreateOperations().DeleteAsync(LoginName, default).ConfigureAwait(false));
        Assert.That(await this.GetAccountAsync().ConfigureAwait(false), Is.Not.Null);
    }

    /// <summary>
    /// An offline leveling character is unknown to the login server, but its game server would save the account again.
    /// </summary>
    [Test]
    public async Task RefusesOfflineLevelingAccountAsync()
    {
        Assert.ThrowsAsync<AdminOperationException>(async () => await this.CreateOperations(isOfflineLeveling: true).DeleteAsync(LoginName, default).ConfigureAwait(false));
        Assert.That(await this.GetAccountAsync().ConfigureAwait(false), Is.Not.Null);
    }

    /// <summary>
    /// The player can't log in while the account is being deleted.
    /// </summary>
    [Test]
    public async Task LoginIsBlockedDuringDeletionAsync()
    {
        bool? couldLogin = null;
        var operations = this.CreateOperations(onOfflineLevelingCheck: async () => couldLogin = await this._login.TryLoginAsync(LoginName, 0).ConfigureAwait(false));
        await operations.DeleteAsync(LoginName, default).ConfigureAwait(false);
        Assert.That(couldLogin, Is.False);
        Assert.That(await this.GetAccountAsync().ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// An account isn't deleted as long as one of its characters is a member of a guild.
    /// </summary>
    [Test]
    public async Task RefusesGuildMemberAsync()
    {
        var characterId = (await this.GetAccountAsync().ConfigureAwait(false))!.Characters.Single().Id;
        using (var context = this._persistenceContextProvider.CreateNewGuildContext())
        {
            var guild = context.CreateNew<MUnique.OpenMU.DataModel.Entities.Guild>();
            guild.Name = "Guild";
            var member = context.CreateNew<GuildMember>();
            member.Id = characterId;
            member.GuildId = guild.GetId();
            guild.Members.Add(member);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var exception = Assert.ThrowsAsync<AdminOperationException>(async () => await this.CreateOperations().DeleteAsync(LoginName, default).ConfigureAwait(false));
        Assert.That(exception!.Message, Does.Contain(CharacterName));
        Assert.That(await this.GetAccountAsync().ConfigureAwait(false), Is.Not.Null);
    }

    /// <summary>
    /// The account of a game master can only be deleted by an administrator.
    /// </summary>
    [Test]
    public async Task PrivilegedAccountRequiresAdministratorAsync()
    {
        using (var context = this._persistenceContextProvider.CreateNewPlayerContext(new GameConfiguration()))
        {
            (await context.GetAccountByLoginNameAsync(LoginName).ConfigureAwait(false))!.State = AccountState.GameMaster;
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var exception = Assert.ThrowsAsync<AdminOperationException>(async () => await this.CreateOperations(role: AdminRoles.Operator).DeleteAsync(LoginName, default).ConfigureAwait(false));
        Assert.That(exception!.Kind, Is.EqualTo(AdminOperationErrorKind.Forbidden));
        Assert.That(await this.GetAccountAsync().ConfigureAwait(false), Is.Not.Null);

        await this.CreateOperations().DeleteAsync(LoginName, default).ConfigureAwait(false);
        Assert.That(await this.GetAccountAsync().ConfigureAwait(false), Is.Null);
    }

    private AccountWriteOperations CreateOperations(bool isOfflineLeveling = false, string? role = null, Func<Task>? onOfflineLevelingCheck = null)
    {
        var configurationSource = new Mock<IDataSource<GameConfiguration>>();
        configurationSource
            .Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GameConfiguration());
        var server = new Mock<IGameServer>();
        server.SetupGet(s => s.ServerState).Returns(ServerState.Started);
        server.As<IGameServerAdministration>()
            .Setup(s => s.IsOfflineLevelingAsync(LoginName, It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                if (onOfflineLevelingCheck is not null)
                {
                    await onOfflineLevelingCheck().ConfigureAwait(false);
                }

                return isOfflineLeveling;
            });
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns([server.Object]);
        var guard = new OfflineAccountGuard(this._login, servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        var actor = new AdminActor("test-id", "test", "panel", AdminRoles.GetEffectiveRoles(role ?? AdminRoles.Administrator).ToList());
        return new AccountWriteOperations(this._persistenceContextProvider, configurationSource.Object, guard, AdminOperationTestServices.CreateExecutor(audit: this._audit, actor: () => actor));
    }

    private async ValueTask<Account?> GetAccountAsync()
    {
        using var context = this._persistenceContextProvider.CreateNewPlayerContext(new GameConfiguration());
        return await context.GetAccountByLoginNameAsync(LoginName).ConfigureAwait(false);
    }
}
