// <copyright file="GuildWriteOperationsTests.cs" company="MUnique">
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
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GuildServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Guilds;
using Account = MUnique.OpenMU.DataModel.Entities.Account;
using Character = MUnique.OpenMU.DataModel.Entities.Character;
using Guild = MUnique.OpenMU.DataModel.Entities.Guild;

/// <summary>
/// Verifies the changes of guilds with the real guild server. The guild server keeps loaded guilds in memory, so each
/// change is checked in the database and in the memory of the guild server.
/// </summary>
/// <remarks>
/// Run the PostgreSQL variant alone with OPENMU_TEST_MCP_POSTGRES pointing to an empty disposable PostgreSQL database.
/// </remarks>
[TestFixture(false)]
[TestFixture(true, Explicit = true, Reason = "Requires an empty disposable PostgreSQL database and a separate test process.")]
[NonParallelizable]
public sealed class GuildWriteOperationsTests(bool usePostgreSql)
{
    private const byte ServerId = 1;
    private readonly Dictionary<string, Guid> _characterIds = [];
    private readonly Dictionary<string, LivePlayerInfo> _livePlayers = [];
    private IPersistenceContextProvider _persistence = null!;
    private GameConfiguration _configuration = null!;
    private MUnique.OpenMU.LoginServer.LoginServer _login = null!;
    private Mock<IGuildChangePublisher> _publisher = null!;
    private GuildServer _guildServer = null!;
    private InMemoryAdminAuditRepository _audit = null!;
    private GuildWriteOperations _operations = null!;
    private int _guildNumber;

    /// <summary>Creates the configuration once.</summary>
    [OneTimeSetUp]
    public async Task CreateConfigurationAsync()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        if (usePostgreSql)
        {
            ConnectionConfigurator.Initialize(new PostgreSqlTestDatabaseSettings(Environment.GetEnvironmentVariable("OPENMU_TEST_MCP_POSTGRES")!));
            await using var schema = new EntityDataContext();
            await schema.GetService<IRelationalDatabaseCreator>().CreateTablesAsync().ConfigureAwait(false);
            this._persistence = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        }

        using (var setup = this._persistence.CreateNewContext())
        {
            var configuration = setup.CreateNew<GameConfiguration>();
            foreach (var stat in new[] { Stats.Level, Stats.MasterLevel, Stats.MaximumAllianceSize })
            {
                configuration.Attributes.Add(setup.CreateNew<AttributeDefinition>(stat.Id, stat.Designation, stat.Description));
            }

            var characterClass = setup.CreateNew<CharacterClass>();
            characterClass.Name = "Knight";
            configuration.CharacterClasses.Add(characterClass);
            configuration.GlobalBaseAttributeValues.Add(setup.CreateNew<ConstValueAttribute>(3f, configuration.Attributes.First(a => a == Stats.MaximumAllianceSize), AggregateType.AddRaw));
            await setup.SaveChangesAsync().ConfigureAwait(false);
        }

        using var context = this._persistence.CreateNewContext();
        this._configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    /// <summary>Creates a guild server without loaded guilds.</summary>
    [SetUp]
    public void SetUp()
    {
        this._livePlayers.Clear();
        this._login = new MUnique.OpenMU.LoginServer.LoginServer();
        this._publisher = new Mock<IGuildChangePublisher>();
        this._publisher.Setup(p => p.TryAssignGuildToPlayerAsync(It.IsAny<byte>(), It.IsAny<string>(), It.IsAny<GuildMemberStatus>())).ReturnsAsync(true);
        this._guildServer = new GuildServer(this._publisher.Object, this._persistence, NullLogger<GuildServer>.Instance);
        this._audit = new InMemoryAdminAuditRepository();
        this._operations = this.CreateOperations(AdminRoles.Administrator);
    }

    /// <summary>The notice is changed in a loaded guild, so that a later save of the guild keeps it.</summary>
    [Test]
    public async Task NoticeSurvivesLaterSavesAsync()
    {
        var (name, id) = await this.CreateGuildAsync().ConfigureAwait(false);
        var runtimeId = await this.EnterGameAsync($"{name}M").ConfigureAwait(false);
        await ApplyAsync((apply, token) => this._operations.ChangeNoticeAsync(name, " Welcome! ", apply, token, default)).ConfigureAwait(false);
        Assert.That((await this._guildServer.GetGuildAsync(runtimeId).ConfigureAwait(false))!.Notice, Is.EqualTo("Welcome!"));

        await this._guildServer.IncreaseGuildScoreAsync(runtimeId, 5).ConfigureAwait(false);
        var saved = await this.ReadGuildAsync(id).ConfigureAwait(false);
        Assert.That((saved!.Notice, saved.Score), Is.EqualTo(("Welcome!", 5)));

        Assert.That(async () => await this._operations.ChangeNoticeAsync(name, new string('x', 101), false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
        Assert.That(async () => await this._operations.ChangeNoticeAsync("nobody", "x", false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
    }

    /// <summary>A preview changes nothing, and the applied change has an audit entry.</summary>
    [Test]
    public async Task ChangesNeedConfirmationAndAreAuditedAsync()
    {
        var (name, id) = await this.CreateGuildAsync().ConfigureAwait(false);
        var preview = await this._operations.ChangeNoticeAsync(name, "Hello", false, null, default).ConfigureAwait(false);
        Assert.That((await this.ReadGuildAsync(id).ConfigureAwait(false))!.Notice, Is.Null);
        Assert.That(async () => await this._operations.ChangeNoticeAsync(name, "Other", true, preview["confirmationToken"]!.GetValue<string>(), default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
        await ApplyAsync((apply, token) => this._operations.ChangeNoticeAsync(name, "Hello", apply, token, default)).ConfigureAwait(false);
        var entries = await this._audit.ReadAsync(0, 10).ConfigureAwait(false);
        Assert.That(entries.Items.Select(entry => entry.Operation), Is.EqualTo(new[] { "guilds_set_notice" }));
    }

    /// <summary>A character is added offline, or while it plays. In that case, its game server is informed.</summary>
    /// <param name="isOnline">Whether the character plays.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AddsMemberAsync(bool isOnline)
    {
        var (name, id) = await this.CreateGuildAsync().ConfigureAwait(false);
        var newMember = $"{name}N";
        await this.CreateCharacterAsync(newMember, 50).ConfigureAwait(false);
        if (isOnline)
        {
            await this.SetOnlineAsync(newMember, 60).ConfigureAwait(false);
        }

        await ApplyAsync((apply, token) => this._operations.AddMemberAsync(name, newMember, apply, token, default)).ConfigureAwait(false);
        var member = (await this.ReadGuildAsync(id).ConfigureAwait(false))!.Members.Single(m => m.Id == this._characterIds[newMember]);
        Assert.That(member.Status, Is.EqualTo(GuildPosition.NormalMember));
        this._publisher.Verify(p => p.TryAssignGuildToPlayerAsync(ServerId, newMember, It.Is<GuildMemberStatus>(s => s.Position == GuildPosition.NormalMember)), Times.Exactly(isOnline ? 1 : 0));

        // An offline guild must not stay in the memory of the guild server.
        Assert.That(await this._guildServer.GetGuildIdByNameAsync(name).ConfigureAwait(false), isOnline ? Is.Not.Zero : Is.Zero);
        Assert.That(async () => await this._operations.AddMemberAsync(name, newMember, false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
    }

    /// <summary>A character which left the game before its game server got the guild is an offline member.</summary>
    [Test]
    public async Task MemberWhoLeftInTheMeantimeIsOfflineAsync()
    {
        var (name, id) = await this.CreateGuildAsync().ConfigureAwait(false);
        var newMember = $"{name}N";
        await this.CreateCharacterAsync(newMember, 50).ConfigureAwait(false);
        await this.SetOnlineAsync(newMember, 60).ConfigureAwait(false);
        this._publisher.Setup(p => p.TryAssignGuildToPlayerAsync(ServerId, newMember, It.IsAny<GuildMemberStatus>())).ReturnsAsync(false);

        await ApplyAsync((apply, token) => this._operations.AddMemberAsync(name, newMember, apply, token, default)).ConfigureAwait(false);
        Assert.That((await this.ReadGuildAsync(id).ConfigureAwait(false))!.Members.Any(m => m.Id == this._characterIds[newMember]), Is.True);
        Assert.That(await this._guildServer.GetGuildIdByNameAsync(name).ConfigureAwait(false), Is.Zero);
    }

    /// <summary>A guild which is disbanded by an admin while its master leaves is deleted once.</summary>
    [Test]
    public async Task DisbandWhileTheMasterLeavesDeletesOnceAsync()
    {
        var (name, id) = await this.CreateGuildAsync().ConfigureAwait(false);
        var runtimeId = await this.EnterGameAsync($"{name}M").ConfigureAwait(false);
        var blockerName = $"{name}B";
        await this.CreateCharacterAsync(blockerName, 50).ConfigureAwait(false);
        await this._guildServer.AddMemberAsync(id, this._characterIds[blockerName], blockerName, ServerId).ConfigureAwait(false);
        var isBusy = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        this._publisher.Setup(p => p.GuildPlayerKickedAsync(blockerName)).Returns(async () =>
        {
            isBusy.TrySetResult();
            await release.Task.ConfigureAwait(false);
        });

        // Another change blocks the guild server, so that both requests wait.
        var blocker = this._guildServer.RemoveMemberAsync(id, this._characterIds[blockerName]).AsTask();
        await isBusy.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        var disband = this._guildServer.DisbandAsync(id).AsTask();
        var kick = this._guildServer.KickMemberAsync(runtimeId, $"{name}M").AsTask();
        release.SetResult();
        await Task.WhenAll(blocker, disband, kick).WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        this._publisher.Verify(p => p.GuildDeletedAsync(runtimeId), Times.Once);
    }

    /// <summary>A game server which doesn't answer must not block the other requests to the guild server.</summary>
    [Test]
    public async Task NewMemberDoesNotBlockOtherRequestsAsync()
    {
        var (name, id) = await this.CreateGuildAsync().ConfigureAwait(false);
        var newMember = $"{name}N";
        await this.CreateCharacterAsync(newMember, 50).ConfigureAwait(false);
        var isBusy = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        this._publisher.Setup(p => p.TryAssignGuildToPlayerAsync(ServerId, newMember, It.IsAny<GuildMemberStatus>())).Returns(async () =>
        {
            isBusy.TrySetResult();
            return await release.Task.ConfigureAwait(false);
        });

        var adding = this._guildServer.AddMemberAsync(id, this._characterIds[newMember], newMember, ServerId).AsTask();
        await isBusy.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        await this.EnterGameAsync($"{name}M").WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        release.SetResult(true);
        Assert.That((await adding.ConfigureAwait(false)).Succeeded, Is.True);
    }

    /// <summary>A guild whose rival can't be saved stays with its alliance and its rivalry, also after later saves.</summary>
    [Test]
    public async Task UnsavedRivalKeepsTheGuildAsync()
    {
        var guild = await this.CreateGuildAsync().ConfigureAwait(false);
        var ally = await this.CreateGuildAsync().ConfigureAwait(false);
        var rival = await this.CreateGuildAsync().ConfigureAwait(false);
        var isRefused = false;
        var provider = new Mock<IPersistenceContextProvider>();
        provider.Setup(p => p.CreateNewGuildContext()).Returns(() => UnsavedContextProxy.Create(this._persistence.CreateNewGuildContext(), () => isRefused));
        this._guildServer = new GuildServer(this._publisher.Object, provider.Object, NullLogger<GuildServer>.Instance);
        await this.EnterGameAsync($"{guild.Name}M").ConfigureAwait(false);
        var rivalRuntimeId = await this.EnterGameAsync($"{rival.Name}M").ConfigureAwait(false);
        Assert.That((await this._guildServer.JoinAllianceAsync(guild.Id, ally.Id, 5).ConfigureAwait(false)).Succeeded, Is.True);
        Assert.That((await this._guildServer.ChangeRivalryAsync(rival.Id, guild.Id, true).ConfigureAwait(false)).Succeeded, Is.True);

        isRefused = true;
        Assert.That((await this._guildServer.DisbandAsync(guild.Id).ConfigureAwait(false)).Succeeded, Is.False);
        isRefused = false;
        await this._guildServer.IncreaseGuildScoreAsync(rivalRuntimeId, 1).ConfigureAwait(false);
        Assert.That((await this.ReadGuildAsync(rival.Id).ConfigureAwait(false))!.Hostility?.Name, Is.EqualTo(guild.Name));
        Assert.That((await this.ReadGuildAsync(ally.Id).ConfigureAwait(false))!.AllianceGuild?.Name, Is.EqualTo(guild.Name));

        Assert.That((await this._guildServer.DisbandAsync(guild.Id).ConfigureAwait(false)).Succeeded, Is.True);
        Assert.That(await this.ReadGuildAsync(guild.Id).ConfigureAwait(false), Is.Null);
        Assert.That((await this.ReadGuildAsync(rival.Id).ConfigureAwait(false))!.Hostility, Is.Null);
    }

    /// <summary>A member whose removal can't be saved stays in the guild, also after later saves.</summary>
    [Test]
    public async Task UnsavedRemovalKeepsTheMemberAsync()
    {
        var (name, id) = await this.CreateGuildAsync().ConfigureAwait(false);
        var member = $"{name}N";
        await this.CreateCharacterAsync(member, 50).ConfigureAwait(false);
        await ApplyAsync((apply, token) => this._operations.AddMemberAsync(name, member, apply, token, default)).ConfigureAwait(false);
        var isRefused = false;
        var provider = new Mock<IPersistenceContextProvider>();
        provider.Setup(p => p.CreateNewGuildContext()).Returns(() => UnsavedContextProxy.Create(this._persistence.CreateNewGuildContext(), () => isRefused));
        this._guildServer = new GuildServer(this._publisher.Object, provider.Object, NullLogger<GuildServer>.Instance);
        var runtimeId = await this.EnterGameAsync($"{name}M").ConfigureAwait(false);

        isRefused = true;
        Assert.That((await this._guildServer.RemoveMemberAsync(id, this._characterIds[member]).ConfigureAwait(false)).Succeeded, Is.False);
        isRefused = false;
        await this._guildServer.IncreaseGuildScoreAsync(runtimeId, 1).ConfigureAwait(false);
        Assert.That((await this.ReadGuildAsync(id).ConfigureAwait(false))!.Members.Any(m => m.Id == this._characterIds[member]), Is.True);
        Assert.That((await this._guildServer.GetGuildListAsync(runtimeId).ConfigureAwait(false)).Any(m => m.PlayerName == member), Is.True);
        this._publisher.Verify(p => p.GuildPlayerKickedAsync(It.IsAny<string>()), Times.Never);

        Assert.That((await this._guildServer.RemoveMemberAsync(id, this._characterIds[member]).ConfigureAwait(false)).Succeeded, Is.True);
        this._publisher.Verify(p => p.GuildPlayerKickedAsync(member), Times.Once);
    }

    /// <summary>The minimum level of the game applies.</summary>
    [Test]
    public async Task NewMemberNeedsTheMinimumLevelAsync()
    {
        var (name, _) = await this.CreateGuildAsync().ConfigureAwait(false);
        await this.CreateCharacterAsync($"{name}N", 5).ConfigureAwait(false);
        Assert.That(async () => await this._operations.AddMemberAsync(name, $"{name}N", false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
    }

    /// <summary>An online member loses its guild in the game, and it can join again.</summary>
    [Test]
    public async Task RemovesMemberAsync()
    {
        var (name, id) = await this.CreateGuildAsync("A").ConfigureAwait(false);
        var runtimeId = await this.EnterGameAsync($"{name}A").ConfigureAwait(false);
        await ApplyAsync((apply, token) => this._operations.RemoveMemberAsync(name, $"{name}A", apply, token, default)).ConfigureAwait(false);
        this._publisher.Verify(p => p.GuildPlayerKickedAsync($"{name}A"), Times.Once);
        Assert.That((await this._guildServer.GetGuildListAsync(runtimeId).ConfigureAwait(false)).Select(m => m.PlayerName), Is.EqualTo(new[] { $"{name}M" }));
        Assert.That((await this.ReadGuildAsync(id).ConfigureAwait(false))!.Members, Has.Count.EqualTo(1));
        Assert.That(async () => await this._operations.RemoveMemberAsync(name, $"{name}M", false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());

        await ApplyAsync((apply, token) => this._operations.AddMemberAsync(name, $"{name}A", apply, token, default)).ConfigureAwait(false);
        Assert.That((await this.ReadGuildAsync(id).ConfigureAwait(false))!.Members, Has.Count.EqualTo(2));
    }

    /// <summary>The number of assistants and battle masters is limited, the latter by the level of the guild master.</summary>
    [Test]
    public async Task PositionsAreLimitedAsync()
    {
        var (name, id) = await this.CreateGuildAsync("A", "B", "C").ConfigureAwait(false);
        await this.EnterGameAsync($"{name}A").ConfigureAwait(false);
        await SetAsync("A", GuildPosition.AssistantMaster).ConfigureAwait(false);
        this._publisher.Verify(p => p.AssignGuildToPlayerAsync(ServerId, $"{name}A", It.Is<GuildMemberStatus>(s => s.Position == GuildPosition.AssistantMaster)), Times.Once);
        AssertRefused("B", GuildPosition.AssistantMaster);
        AssertRefused("M", GuildPosition.NormalMember);
        AssertRefused("B", GuildPosition.GuildMaster);

        // The master has level 150, so only one battle master is allowed, until the master plays and has a higher level.
        await SetAsync("B", GuildPosition.BattleMaster).ConfigureAwait(false);
        AssertRefused("C", GuildPosition.BattleMaster);
        await this.SetOnlineAsync($"{name}M", 200).ConfigureAwait(false);
        await SetAsync("C", GuildPosition.BattleMaster).ConfigureAwait(false);

        var members = (await this.ReadGuildAsync(id).ConfigureAwait(false))!.Members.ToDictionary(m => m.Id, m => m.Status);
        Assert.That(members[this._characterIds[$"{name}A"]], Is.EqualTo(GuildPosition.AssistantMaster));
        Assert.That(members.Values.Count(status => status == GuildPosition.BattleMaster), Is.EqualTo(2));

        Task SetAsync(string member, GuildPosition position)
            => ApplyAsync((apply, token) => this._operations.ChangePositionAsync(name, $"{name}{member}", position, apply, token, default));

        void AssertRefused(string member, GuildPosition position)
            => Assert.That(async () => await this._operations.ChangePositionAsync(name, $"{name}{member}", position, false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
    }

    /// <summary>The new master needs the level to found a guild. Both roles are shown before and changed at once.</summary>
    /// <param name="isOnline">Whether both players are online.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task TransfersLeadershipAsync(bool isOnline)
    {
        var (name, id) = await this.CreateGuildAsync("A").ConfigureAwait(false);
        var (master, heir) = ($"{name}M", $"{name}A");
        Assert.That(async () => await this._operations.TransferLeadershipAsync(name, heir, false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>(), "level 99");
        await this.SetLevelAsync(heir, 100).ConfigureAwait(false);
        if (isOnline)
        {
            await this.EnterGameAsync(master).ConfigureAwait(false);
            await this.EnterGameAsync(heir).ConfigureAwait(false);
        }

        var preview = await this._operations.TransferLeadershipAsync(name, heir, false, null, default).ConfigureAwait(false);
        var (before, after) = (preview["change"]!["before"]!, preview["change"]!["after"]!);
        Assert.That((before[master]!.GetValue<string>(), before[heir]!.GetValue<string>()), Is.EqualTo(("GuildMaster", "NormalMember")));
        Assert.That((after[master]!.GetValue<string>(), after[heir]!.GetValue<string>()), Is.EqualTo(("NormalMember", "GuildMaster")));
        await this._operations.TransferLeadershipAsync(name, heir, true, preview["confirmationToken"]!.GetValue<string>(), default).ConfigureAwait(false);

        var members = (await this.ReadGuildAsync(id).ConfigureAwait(false))!.Members.ToDictionary(m => m.Id, m => m.Status);
        Assert.That((members[this._characterIds[master]], members[this._characterIds[heir]]), Is.EqualTo((GuildPosition.NormalMember, GuildPosition.GuildMaster)));
        this._publisher.Verify(p => p.AssignGuildToPlayerAsync(ServerId, heir, It.Is<GuildMemberStatus>(s => s.Position == GuildPosition.GuildMaster)), Times.Exactly(isOnline ? 1 : 0));
    }

    /// <summary>A guild whose master is missing gets a new one.</summary>
    [Test]
    public async Task GuildWithoutMasterGetsOneAsync()
    {
        var (name, id) = await this.CreateGuildAsync("A").ConfigureAwait(false);
        await this.SetLevelAsync($"{name}A", 100).ConfigureAwait(false);
        using (var context = this._persistence.CreateNewGuildContext())
        {
            var guild = (await context.GetByIdAsync<Guild>(id).ConfigureAwait(false))!;
            var master = guild.Members.Single(m => m.Status == GuildPosition.GuildMaster);
            guild.Members.Remove(master);
            await context.DeleteAsync(master).ConfigureAwait(false);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        await ApplyAsync((apply, token) => this._operations.TransferLeadershipAsync(name, $"{name}A", apply, token, default)).ConfigureAwait(false);
        Assert.That((await this.ReadGuildAsync(id).ConfigureAwait(false))!.Members.Single().Status, Is.EqualTo(GuildPosition.GuildMaster));
    }

    /// <summary>An alliance is founded, limited to the configured size, and dissolved with the last member.</summary>
    [Test]
    public async Task ManagesAlliancesAsync()
    {
        var guilds = new List<(string Name, Guid Id)>();
        for (var i = 0; i < 4; i++)
        {
            guilds.Add(await this.CreateGuildAsync().ConfigureAwait(false));
        }

        await JoinAsync(1).ConfigureAwait(false);
        await JoinAsync(2).ConfigureAwait(false);
        Assert.That(async () => await this._operations.JoinAllianceAsync(guilds[0].Name, guilds[3].Name, false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>(), "size");
        Assert.That(async () => await this._operations.JoinAllianceAsync(guilds[1].Name, guilds[3].Name, false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>(), "not the leader");
        Assert.That(async () => await this._operations.ChangeRivalryAsync(guilds[1].Name, guilds[2].Name, true, false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>(), "allies");
        Assert.That(await this.GetAllianceAsync(guilds).ConfigureAwait(false), Is.EqualTo(new Guid?[] { guilds[0].Id, guilds[0].Id, guilds[0].Id, null }));

        await LeaveAsync(2).ConfigureAwait(false);
        Assert.That(await this.GetAllianceAsync(guilds).ConfigureAwait(false), Is.EqualTo(new Guid?[] { guilds[0].Id, guilds[0].Id, null, null }));
        await LeaveAsync(1).ConfigureAwait(false);
        Assert.That(await this.GetAllianceAsync(guilds).ConfigureAwait(false), Is.All.Null);

        await JoinAsync(1).ConfigureAwait(false);
        await JoinAsync(2).ConfigureAwait(false);
        await LeaveAsync(0).ConfigureAwait(false);
        Assert.That(await this.GetAllianceAsync(guilds).ConfigureAwait(false), Is.All.Null);

        Task JoinAsync(int index) => ApplyAsync((apply, token) => this._operations.JoinAllianceAsync(guilds[0].Name, guilds[index].Name, apply, token, default));
        Task LeaveAsync(int index) => ApplyAsync((apply, token) => this._operations.LeaveAllianceAsync(guilds[index].Name, apply, token, default));
    }

    /// <summary>A rivalry is saved for both guilds, and the game servers know it as soon as both guilds are online.</summary>
    [Test]
    public async Task ManagesRivalriesAsync()
    {
        var first = await this.CreateGuildAsync().ConfigureAwait(false);
        var second = await this.CreateGuildAsync().ConfigureAwait(false);
        var third = await this.CreateGuildAsync().ConfigureAwait(false);
        await this.EnterGameAsync($"{first.Name}M").ConfigureAwait(false);
        await SetAsync(true).ConfigureAwait(false);
        Assert.That((await this.ReadGuildAsync(first.Id).ConfigureAwait(false))!.Hostility?.Name, Is.EqualTo(second.Name));
        Assert.That((await this.ReadGuildAsync(second.Id).ConfigureAwait(false))!.Hostility?.Name, Is.EqualTo(first.Name));
        Assert.That(async () => await this._operations.ChangeRivalryAsync(third.Name, second.Name, true, false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());

        // The second guild was unloaded after the change.
        Assert.That(await this._guildServer.GetGuildIdByNameAsync(second.Name).ConfigureAwait(false), Is.Zero);
        this._publisher.Invocations.Clear();
        await this.EnterGameAsync($"{second.Name}M").ConfigureAwait(false);
        this._publisher.Verify(p => p.GuildHostilityChangedAsync(It.IsAny<uint>(), It.IsAny<IReadOnlyList<uint>>(), It.IsAny<uint>(), It.IsAny<IReadOnlyList<uint>>(), true), Times.Once);

        await SetAsync(false).ConfigureAwait(false);
        this._publisher.Verify(p => p.GuildHostilityChangedAsync(It.IsAny<uint>(), It.IsAny<IReadOnlyList<uint>>(), It.IsAny<uint>(), It.IsAny<IReadOnlyList<uint>>(), false), Times.Once);
        Assert.That((await this.ReadGuildAsync(first.Id).ConfigureAwait(false))!.Hostility, Is.Null);
        Assert.That((await this.ReadGuildAsync(second.Id).ConfigureAwait(false))!.Hostility, Is.Null);

        Task SetAsync(bool create) => ApplyAsync((apply, token) => this._operations.ChangeRivalryAsync(first.Name, second.Name, create, apply, token, default));
    }

    /// <summary>A disbanded guild leaves neither a rival nor an alliance with only one guild behind.</summary>
    /// <param name="isOnline">Whether the guild master and the rival are online.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task DisbandsGuildAsync(bool isOnline)
    {
        var guild = await this.CreateGuildAsync("A").ConfigureAwait(false);
        var leader = await this.CreateGuildAsync().ConfigureAwait(false);
        var rival = await this.CreateGuildAsync().ConfigureAwait(false);
        await ApplyAsync((apply, token) => this._operations.ChangeRivalryAsync(guild.Name, rival.Name, true, apply, token, default)).ConfigureAwait(false);
        await ApplyAsync((apply, token) => this._operations.JoinAllianceAsync(leader.Name, guild.Name, apply, token, default)).ConfigureAwait(false);
        if (isOnline)
        {
            await this.EnterGameAsync($"{guild.Name}M").ConfigureAwait(false);
            await this.EnterGameAsync($"{rival.Name}M").ConfigureAwait(false);
        }

        await ApplyAsync((apply, token) => this._operations.DisbandAsync(guild.Name, apply, token, default)).ConfigureAwait(false);
        Assert.That(await this.ReadGuildAsync(guild.Id).ConfigureAwait(false), Is.Null);
        Assert.That((await this.ReadGuildAsync(rival.Id).ConfigureAwait(false))!.Hostility, Is.Null);
        Assert.That((await this.ReadGuildAsync(leader.Id).ConfigureAwait(false))!.AllianceGuild, Is.Null);
        this._publisher.Verify(p => p.GuildDeletedAsync(It.IsAny<uint>()), Times.Once);

        // The rival is free for another rivalry, and the members for another guild. Only the database deletes the members with the guild.
        await ApplyAsync((apply, token) => this._operations.ChangeRivalryAsync(leader.Name, rival.Name, true, apply, token, default)).ConfigureAwait(false);
        if (usePostgreSql)
        {
            await ApplyAsync((apply, token) => this._operations.AddMemberAsync(leader.Name, $"{guild.Name}M", apply, token, default)).ConfigureAwait(false);
        }
    }

    /// <summary>Only administrators disband guilds.</summary>
    [Test]
    public async Task OperatorCannotDisbandAsync()
    {
        var (name, _) = await this.CreateGuildAsync().ConfigureAwait(false);
        var operations = this.CreateOperations(AdminRoles.Operator);
        Assert.That(async () => await operations.ChangeNoticeAsync(name, "x", false, null, default).ConfigureAwait(false), Throws.Nothing);
        Assert.That(async () => await operations.DisbandAsync(name, false, null, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
    }

    private static async Task ApplyAsync(Func<bool, string?, ValueTask<JsonObject>> operation)
    {
        var preview = await operation(false, null).ConfigureAwait(false);
        await operation(true, preview["confirmationToken"]!.GetValue<string>()).ConfigureAwait(false);
    }

    private GuildWriteOperations CreateOperations(string role)
    {
        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        var server = new Mock<IGameServer>();
        server.SetupGet(s => s.Id).Returns(ServerId);
        server.SetupGet(s => s.ServerState).Returns(ServerState.Started);
        server.As<IGameServerAdministration>()
            .Setup(s => s.GetPlayerAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns<string, CancellationToken>((name, _) => ValueTask.FromResult(this._livePlayers.GetValueOrDefault(name)));
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer> { server.Object });
        return new GuildWriteOperations(
            this._persistence,
            configurations.Object,
            servers.Object,
            new OfflineAccountGuard(this._login, servers.Object, NullLogger<OfflineAccountGuard>.Instance),
            new PlugInManager([], NullLoggerFactory.Instance, null, null),
            AdminOperationTestServices.CreateExecutor(audit: this._audit, actor: () => new AdminActor("id", "tester", "panel", [role])),
            new AdminChangeConfirmation(TimeProvider.System),
            new AdminWriteSettings { ReadOnly = false },
            this._guildServer);
    }

    /// <summary>Creates a guild with a master (M) with level 150, and other members with level 99.</summary>
    private async Task<(string Name, Guid Id)> CreateGuildAsync(params string[] members)
    {
        var name = $"G{++this._guildNumber}";
        await this.CreateCharacterAsync($"{name}M", 150).ConfigureAwait(false);
        using var context = this._persistence.CreateNewGuildContext();
        var guild = context.CreateNew<Guild>();
        guild.Name = name;
        AddMember("M", GuildPosition.GuildMaster);
        foreach (var member in members)
        {
            await this.CreateCharacterAsync($"{name}{member}", 99).ConfigureAwait(false);
            AddMember(member, GuildPosition.NormalMember);
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
        return (name, guild.Id);

        void AddMember(string suffix, GuildPosition position)
        {
            var guildMember = context.CreateNew<MUnique.OpenMU.DataModel.Entities.GuildMember>(this._characterIds[$"{name}{suffix}"]);
            guildMember.Status = position;
            guildMember.GuildId = guild.Id;
            guild.Members.Add(guildMember);
        }
    }

    private async Task CreateCharacterAsync(string name, int level)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var account = context.CreateNew<Account>();
        account.LoginName = name;
        account.PasswordHash = "hash";
        var character = context.CreateNew<Character>();
        character.Name = name;
        character.CharacterClass = this._configuration.CharacterClasses.Single();
        character.Attributes.Add(context.CreateNew<StatAttribute>(this._configuration.Attributes.First(a => a == Stats.Level), (float)level));
        account.Characters.Add(character);
        await context.SaveChangesAsync().ConfigureAwait(false);
        this._characterIds[name] = character.GetId();
    }

    private async Task SetLevelAsync(string characterName, int level)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var account = (await context.GetAccountByCharacterNameAsync(characterName).ConfigureAwait(false))!;
        account.Characters.Single().Attributes.Single().Value = level;
        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    private async Task SetOnlineAsync(string characterName, int level)
    {
        await this._login.TryLoginAsync(characterName, ServerId).ConfigureAwait(false);
        this._livePlayers[characterName] = new LivePlayerInfo(this._characterIds[characterName], characterName, characterName, 0, 0, 0, level, 0, null, false);
    }

    private async Task<uint> EnterGameAsync(string characterName)
    {
        await this.SetOnlineAsync(characterName, 150).ConfigureAwait(false);
        await this._guildServer.PlayerEnteredGameAsync(this._characterIds[characterName], characterName, ServerId).ConfigureAwait(false);
        return await this._guildServer.GetGuildIdByNameAsync(characterName[..^1]).ConfigureAwait(false);
    }

    private async Task<Guild?> ReadGuildAsync(Guid id)
    {
        using var context = this._persistence.CreateNewGuildContext();
        return await context.GetByIdAsync<Guild>(id).ConfigureAwait(false);
    }

    private async Task<Guid?[]> GetAllianceAsync(IEnumerable<(string Name, Guid Id)> guilds)
    {
        var result = new List<Guid?>();
        foreach (var (_, id) in guilds)
        {
            result.Add((await this.ReadGuildAsync(id).ConfigureAwait(false))!.AllianceGuild?.GetId());
        }

        return result.ToArray();
    }
}
