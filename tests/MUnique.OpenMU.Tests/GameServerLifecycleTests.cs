// <copyright file="GameServerLifecycleTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that a game server can be stopped, restarted and closed for logins by an administrator.
/// </summary>
[TestFixture]
public class GameServerLifecycleTests
{
    private GameServer _server = null!;

    /// <summary>
    /// Starts a game server without a listener.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        // Without these definitions, a game server refuses to start.
        var configuration = new BasicModel.GameConfiguration { RecoveryInterval = 5000 };
        configuration.ItemPriceDefinitions.Add(new BasicModel.ItemPriceDefinition());
        configuration.ItemStatProfiles.Add(new BasicModel.ItemStatProfile { Name = ItemStatProfile.DefaultName });
        this._server = new GameServer(
            new BasicModel.GameServerDefinition
            {
                GameConfiguration = configuration,
                ServerConfiguration = new BasicModel.GameServerConfiguration { MaximumPlayers = 10 },
            },
            Mock.Of<IGuildServer>(),
            Mock.Of<IEventPublisher>(),
            Mock.Of<ILoginServer>(),
            new InMemoryPersistenceContextProvider(),
            Mock.Of<IFriendServer>(),
            NullLoggerFactory.Instance,
            new PlugInManager([], NullLoggerFactory.Instance, null, null),
            new ConfigurationChangeMediator());
        await this._server.StartAsync().ConfigureAwait(false);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Started));
    }

    /// <summary>
    /// Disposes the game server.
    /// </summary>
    [TearDown]
    public async Task TearDownAsync() => await this._server.DisposeAsync().ConfigureAwait(false);

    /// <summary>
    /// While the logins are paused, nobody can reserve a place. Allowing them reverts that.
    /// </summary>
    [Test]
    public async Task PausesLoginsAsync()
    {
        Assert.That((await this._server.SetLoginsPausedAsync(this._server.InstanceId, true, default).ConfigureAwait(false)).Succeeded, Is.True);
        Assert.That(this._server.Context.TryReserveLoginPlace(10, null).Reservation, Is.Null);
        Assert.That((await this._server.GetLifecycleStateAsync(default).ConfigureAwait(false)).AreLoginsPaused, Is.True);

        await this._server.SetLoginsPausedAsync(this._server.InstanceId, false, default).ConfigureAwait(false);
        using var reservation = this._server.Context.TryReserveLoginPlace(10, null).Reservation;
        Assert.That(reservation, Is.Not.Null);
    }

    /// <summary>
    /// A request for a game server which was replaced in the meantime is refused.
    /// </summary>
    [Test]
    public async Task RefusesOtherInstanceAsync()
    {
        Assert.That((await this._server.CloseAsync(Guid.NewGuid(), true, false, default).ConfigureAwait(false)).Succeeded, Is.False);
        Assert.That((await this._server.SetLoginsPausedAsync(Guid.NewGuid(), true, default).ConfigureAwait(false)).Succeeded, Is.False);
        Assert.That((await this._server.ReloadDropRulesAsync(Guid.NewGuid(), default).ConfigureAwait(false)).Succeeded, Is.False);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Started));
    }

    /// <summary>
    /// A game server with players is only stopped after it was approved, and otherwise it keeps accepting logins.
    /// </summary>
    /// <param name="offline">Whether the character levels offline.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task RequiresApprovalToDisconnectAsync(bool offline)
    {
        await this.AddPlayerAsync(offline).ConfigureAwait(false);
        var state = await this._server.GetLifecycleStateAsync(default).ConfigureAwait(false);
        Assert.That((state.OnlinePlayers, state.OfflineCharacters), Is.EqualTo(offline ? (0, 1) : (1, 0)));

        var refused = await this._server.CloseAsync(this._server.InstanceId, false, false, default).ConfigureAwait(false);

        Assert.That(refused.Succeeded, Is.False);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Started));
        Assert.That(this._server.Context.AreLoginsPaused, Is.False);

        var closed = await this._server.CloseAsync(this._server.InstanceId, true, false, default).ConfigureAwait(false);
        Assert.That(closed.Succeeded, Is.True, closed.Error);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Stopped));
    }

    /// <summary>
    /// After a restart, logins are possible again and the periodic tasks run.
    /// </summary>
    [Test]
    public async Task RestartsAsync()
    {
        await this._server.SetLoginsPausedAsync(this._server.InstanceId, true, default).ConfigureAwait(false);

        var result = await this._server.CloseAsync(this._server.InstanceId, false, true, default).ConfigureAwait(false);

        Assert.That(result.Succeeded, Is.True, result.Error);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Started));
        Assert.That(this._server.Context.AreLoginsPaused, Is.False);
        Assert.That(((GameContext)this._server.Context).ArePeriodicTasksStopped, Is.False);
    }

    /// <summary>
    /// A login which passed the check before the logins were paused is awaited, so its player isn't overlooked.
    /// </summary>
    [Test]
    public async Task WaitsForLoginsInProgressAsync()
    {
        var reservation = this._server.Context.TryReserveLoginPlace(10, null).Reservation;
        Assert.That(reservation, Is.Not.Null);
        var closing = this._server.CloseAsync(this._server.InstanceId, false, false, default).AsTask();
        await Task.Delay(200).ConfigureAwait(false);
        Assert.That(closing.IsCompleted, Is.False);

        await this.AddPlayerAsync(false).ConfigureAwait(false);
        reservation!.Dispose();

        Assert.That((await closing.ConfigureAwait(false)).Succeeded, Is.False);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Started));
    }

    /// <summary>
    /// A shutdown during a restart waits until the server is started again, so that it's stopped in the end.
    /// </summary>
    [Test]
    public async Task ShutdownWaitsForRestartAsync()
    {
        var reservation = this._server.Context.TryReserveLoginPlace(10, null).Reservation;
        var restarting = this._server.CloseAsync(this._server.InstanceId, true, true, default).AsTask();
        var stopping = this._server.ShutdownAsync().AsTask();
        await Task.Delay(200).ConfigureAwait(false);
        Assert.That(stopping.IsCompleted, Is.False);

        reservation!.Dispose();

        Assert.That((await restarting.ConfigureAwait(false)).Succeeded, Is.True);
        await stopping.ConfigureAwait(false);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Stopped));
    }

    /// <summary>
    /// The server isn't stopped while a login is in progress, even if all players should be disconnected.
    /// </summary>
    [Test]
    public async Task RefusesToStopDuringLoginAsync()
    {
        using var reservation = this._server.Context.TryReserveLoginPlace(10, null).Reservation;

        var result = await this._server.CloseAsync(this._server.InstanceId, true, false, default).ConfigureAwait(false);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Started));
        Assert.That(this._server.Context.AreLoginsPaused, Is.False);
    }

    /// <summary>
    /// A replaced game server can't be started anymore, except when the replacement was cancelled.
    /// </summary>
    [Test]
    public async Task ReplacedServerDoesNotStartAsync()
    {
        var (result, wasStarted) = await this._server.CloseForReplacementAsync(this._server.InstanceId, false, default).ConfigureAwait(false);
        Assert.That((result.Succeeded, wasStarted), Is.EqualTo((true, true)));

        await this._server.StartAsync().ConfigureAwait(false);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Stopped));

        await this._server.CancelReplacementAsync().ConfigureAwait(false);
        await this._server.StartAsync().ConfigureAwait(false);
        Assert.That(this._server.ServerState, Is.EqualTo(ServerState.Started));
    }

    private async ValueTask AddPlayerAsync(bool offline)
    {
        var context = this._server.Context;
        Player player = offline ? new OfflinePlayer(context) : new LoginTestPlayer(context);
        await context.AddPlayerAsync(player).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.Authenticated).ConfigureAwait(false);
    }
}
