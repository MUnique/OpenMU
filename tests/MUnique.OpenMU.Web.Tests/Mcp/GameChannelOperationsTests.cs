// <copyright file="GameChannelOperationsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Text.Json.Nodes;
using System.Threading;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Components;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>Verifies that single game servers are only stopped, restarted or reloaded after a review.</summary>
[TestFixture]
public sealed class GameChannelOperationsTests
{
    private readonly Guid _instanceId = Guid.NewGuid();
    private GameServerLifecycleState _state = null!;
    private Mock<IGameServer> _server = null!;
    private Mock<IGameServerLifecycle> _lifecycle = null!;
    private Mock<IGameServerInstanceManager> _manager = null!;
    private Mock<IServerProvider> _provider = null!;
    private InMemoryAdminAuditRepository _audit = null!;
    private GameChannelOperations _operations = null!;

    /// <summary>Creates a started game server with one player.</summary>
    [SetUp]
    public void SetUp()
    {
        this._state = new(this._instanceId, ServerState.Started, false, 1, 0);
        this._server = new Mock<IGameServer>();
        this._server.SetupGet(s => s.Id).Returns(4);
        this._server.SetupGet(s => s.Type).Returns(ServerType.GameServer);
        this._server.SetupGet(s => s.Description).Returns("Channel 4");
        this._server.SetupGet(s => s.ServerState).Returns(ServerState.Started);
        this._lifecycle = this._server.As<IGameServerLifecycle>();
        this._lifecycle.Setup(s => s.GetLifecycleStateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => this._state);
        this._lifecycle.Setup(s => s.CloseAsync(this._instanceId, It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(GameServerAdminResult.Success);
        this._lifecycle.Setup(s => s.SetLoginsPausedAsync(this._instanceId, It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(GameServerAdminResult.Success);
        this._lifecycle.Setup(s => s.ReloadDropRulesAsync(this._instanceId, It.IsAny<CancellationToken>())).ReturnsAsync(GameServerAdminResult.Success);
        this._manager = new Mock<IGameServerInstanceManager>();
        this._manager.Setup(m => m.ReloadGameServerAsync(4, this._instanceId, It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(GameServerAdminResult.Success);
        this._provider = new Mock<IServerProvider>();
        this._provider.SetupGet(p => p.Servers).Returns(new List<IManageableServer> { this._server.Object });
        this._audit = new InMemoryAdminAuditRepository();
        this._operations = new(this._provider.Object, AdminOperationTestServices.CreateExecutor(audit: this._audit), new AdminChangeConfirmation(TimeProvider.System), new AdminWriteSettings(), this._manager.Object);
    }

    /// <summary>Without the approval to disconnect everyone, a game server with players isn't touched.</summary>
    [Test]
    public void RefusesWhenPlayersAreOnline()
    {
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.StopAsync(4, false, false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.RestartAsync(4, false, false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.ReloadConfigurationAsync(4, false, false, null, default).ConfigureAwait(false));
        this._lifecycle.Verify(s => s.CloseAsync(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The review shows how many players are disconnected, and it's still valid when that number changes.</summary>
    [Test]
    public async Task RestartsAfterReviewAsync()
    {
        var preview = await this._operations.RestartAsync(4, true, false, null, default).ConfigureAwait(false);
        Assert.That(preview["change"]!["before"]!["onlinePlayers"]!.GetValue<int>(), Is.EqualTo(1));
        this._lifecycle.Verify(s => s.CloseAsync(It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);

        this._state = this._state with { OnlinePlayers = 2 };
        await this._operations.RestartAsync(4, true, true, Token(preview), default).ConfigureAwait(false);

        this._lifecycle.Verify(s => s.CloseAsync(this._instanceId, true, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A review of a game server which was replaced in the meantime can't be applied.</summary>
    [Test]
    public async Task RefusesReviewOfReplacedServerAsync()
    {
        var preview = await this._operations.ReloadConfigurationAsync(4, true, false, null, default).ConfigureAwait(false);
        this._state = this._state with { InstanceId = Guid.NewGuid() };

        Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.ReloadConfigurationAsync(4, true, true, Token(preview), default).ConfigureAwait(false));
        this._manager.Verify(m => m.ReloadGameServerAsync(It.IsAny<byte>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The configuration is reloaded by the instance manager, also for a stopped game server.</summary>
    /// <param name="state">The state of the game server.</param>
    [TestCase(ServerState.Started)]
    [TestCase(ServerState.Stopped)]
    public async Task ReloadsConfigurationAsync(ServerState state)
    {
        this._state = this._state with { State = state, OnlinePlayers = 0 };
        var preview = await this._operations.ReloadConfigurationAsync(4, false, false, null, default).ConfigureAwait(false);
        await this._operations.ReloadConfigurationAsync(4, false, true, Token(preview), default).ConfigureAwait(false);
        this._manager.Verify(m => m.ReloadGameServerAsync(4, this._instanceId, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Pausing logins and reloading drop rules disconnect nobody, so they are possible with players.</summary>
    [Test]
    public async Task AppliesChangesWithoutDisconnectingAsync()
    {
        var pause = await this._operations.SetLoginsPausedAsync(4, true, false, null, default).ConfigureAwait(false);
        await this._operations.SetLoginsPausedAsync(4, true, true, Token(pause), default).ConfigureAwait(false);
        var drops = await this._operations.ReloadDropRulesAsync(4, false, null, default).ConfigureAwait(false);
        await this._operations.ReloadDropRulesAsync(4, true, Token(drops), default).ConfigureAwait(false);

        this._lifecycle.Verify(s => s.SetLoginsPausedAsync(this._instanceId, true, It.IsAny<CancellationToken>()), Times.Once);
        this._lifecycle.Verify(s => s.ReloadDropRulesAsync(this._instanceId, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>The tool which stops servers without a review can't be used to disconnect players.</summary>
    [Test]
    public void StopWithoutReviewRequiresEmptyServer()
    {
        var operations = new ServerWriteOperations(this._provider.Object, AdminOperationTestServices.CreateExecutor(), new AdminWriteSettings());
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.StopAsync(4, ServerType.GameServer, default).ConfigureAwait(false));
        this._server.Verify(s => s.ShutdownAsync(), Times.Never);
    }

    /// <summary>The panel shows the paused logins and restarts the game server after the review.</summary>
    [Test]
    public async Task PanelRestartsAfterReviewAsync()
    {
        this._state = this._state with { AreLoginsPaused = true };
        using var context = new BunitContext();
        var modal = new TestModalService(true);
        var toast = Mock.Of<IToastService>();
        context.Services.AddSingleton(this._operations);
        context.Services.AddSingleton(new ReviewedChangeRunner(modal, toast, NullLogger<ReviewedChangeRunner>.Instance));
        context.Services.AddSingleton(toast);
        var component = context.Render<GameChannelActions>(parameters => parameters.Add(p => p.Server, this._server.Object));
        Assert.That(component.Find(".badge").TextContent, Is.EqualTo("Logins paused"));

        await component.Find("button.channel-menu").ClickAsync(new()).ConfigureAwait(false);
        await component.Find("button.channel-restart").ClickAsync(new()).ConfigureAwait(false);

        this._lifecycle.Verify(s => s.CloseAsync(this._instanceId, true, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static string Token(JsonObject preview) => preview["confirmationToken"]!.GetValue<string>();
}
