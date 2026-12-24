// <copyright file="GameServer.Lifecycle.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer;

using System.Diagnostics;
using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Bots;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using Nito.AsyncEx;

/// <content>The administration of the lifecycle of a game server.</content>
public sealed partial class GameServer : IGameServerLifecycle
{
    private static readonly TimeSpan LoginCompletionTimeout = TimeSpan.FromSeconds(10);

    private readonly AsyncLock _lifecycleLock = new();

    /// <summary>
    /// Gets the identifier of this instance, see <see cref="GameServerLifecycleState.InstanceId"/>.
    /// </summary>
    public Guid InstanceId { get; } = Guid.NewGuid();

    /// <inheritdoc />
    public async ValueTask<GameServerLifecycleState> GetLifecycleStateAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var players = (await this._gameContext.GetPlayersAsync().ConfigureAwait(false)).Where(player => player is not BotPlayer && player.PlayerState.CurrentState.IsLoggedIn()).ToList();
        var offlineCharacters = players.OfType<OfflinePlayer>().Count();
        return new GameServerLifecycleState(this.InstanceId, this.ServerState, this._gameContext.AreLoginsPaused, players.Count - offlineCharacters, offlineCharacters);
    }

    /// <inheritdoc />
    public async ValueTask<GameServerAdminResult> SetLoginsPausedAsync(Guid instanceId, bool paused, CancellationToken cancellationToken)
    {
        using var l = await this._lifecycleLock.LockAsync(cancellationToken).ConfigureAwait(false);
        if (this.GetRefusal(instanceId) is { } refusal)
        {
            return refusal;
        }

        this._gameContext.AreLoginsPaused = paused;
        this._logger.LogInformation(paused ? "New logins are paused." : "New logins are allowed again.");
        this.OnPropertyChanged(nameof(this.ServerState));
        return GameServerAdminResult.Success;
    }

    /// <inheritdoc />
    public async ValueTask<GameServerAdminResult> CloseAsync(Guid instanceId, bool disconnectPlayers, bool restart, CancellationToken cancellationToken)
    {
        using var l = await this._lifecycleLock.LockAsync(cancellationToken).ConfigureAwait(false);
        if (this.GetRefusal(instanceId) is { } refusal)
        {
            return refusal;
        }

        var werePaused = this._gameContext.AreLoginsPaused;
        this._gameContext.AreLoginsPaused = true;
        try
        {
            // Logins which passed the check before are counted as soon as they're done.
            var stopwatch = Stopwatch.StartNew();
            while (this._gameContext.LoginsInProgress > 0 && stopwatch.Elapsed < LoginCompletionTimeout)
            {
                await Task.Delay(50, cancellationToken).ConfigureAwait(false);
            }

            var state = await this.GetLifecycleStateAsync(cancellationToken).ConfigureAwait(false);
            if (!disconnectPlayers && (!state.IsEmpty || this._gameContext.LoginsInProgress > 0))
            {
                this._gameContext.AreLoginsPaused = werePaused;
                return new GameServerAdminResult(false, $"The game server is not empty: {state.OnlinePlayers} players are online and {state.OfflineCharacters} characters are leveling offline. Pause the logins and wait, or approve to disconnect everyone.");
            }
        }
        catch
        {
            this._gameContext.AreLoginsPaused = werePaused;
            throw;
        }

        // From here on, it can't be cancelled anymore, so that the server doesn't stay in between.
        await this.ShutdownAsync().ConfigureAwait(false);
        if (!restart)
        {
            return GameServerAdminResult.Success;
        }

        await this.StartAsync().ConfigureAwait(false);
        return this.ServerState == ServerState.Started
            ? GameServerAdminResult.Success
            : new GameServerAdminResult(false, "The game server was stopped, but it couldn't be started again. The reason is in its log.");
    }

    /// <inheritdoc />
    public async ValueTask<GameServerAdminResult> ReloadDropRulesAsync(Guid instanceId, CancellationToken cancellationToken)
    {
        using var l = await this._lifecycleLock.LockAsync(cancellationToken).ConfigureAwait(false);
        if (this.GetRefusal(instanceId) is { } refusal)
        {
            return refusal;
        }

        var configuration = this._gameContext.Configuration;
        var reloadSupport = this._gameContext.PersistenceContextProvider as IConfigurationReloadSupport;
        GameConfiguration? saved = null;
        if (reloadSupport is not null)
        {
            saved = await reloadSupport.LoadSavedConfigurationAsync(configuration.GetId(), cancellationToken).ConfigureAwait(false);
            if (saved is null)
            {
                return new GameServerAdminResult(false, "The saved game configuration was not found.");
            }
        }

        // Without a database, the running configuration is the saved one already.
        await this._gameContext.DropGenerator.ReloadRulesAsync(() =>
        {
            if (saved is not null)
            {
                DropRuleSynchronizer.Synchronize(configuration, saved);
            }
        }).ConfigureAwait(false);
        reloadSupport?.RefreshConfigurationCaches();

        // Other game servers of this process may use the same instance of the configuration.
        if (this._gameContext.ConfigurationChangeMediator is IConfigurationChangeMediatorListener listener)
        {
            await listener.HandleConfigurationChangedAsync(typeof(GameConfiguration), configuration.GetId(), configuration).ConfigureAwait(false);
        }

        this._logger.LogInformation("The drop rules have been reloaded.");
        return GameServerAdminResult.Success;
    }

    private GameServerAdminResult? GetRefusal(Guid instanceId)
    {
        if (instanceId != this.InstanceId)
        {
            return new GameServerAdminResult(false, "The game server was replaced in the meantime. Check its current state and try again.");
        }

        return this.ServerState == ServerState.Started
            ? null
            : new GameServerAdminResult(false, "The game server is not running.");
    }
}
