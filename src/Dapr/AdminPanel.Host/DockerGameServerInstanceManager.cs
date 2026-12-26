// <copyright file="DockerGameServerInstanceManager.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.AdminPanel.Host;

using System.Threading;
using MUnique.OpenMU.Dapr.Common;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// An implementation of <see cref="IGameServerInstanceManager"/>.
/// </summary>
public class DockerGameServerInstanceManager : IGameServerInstanceManager
{
    private readonly IServerProvider _serverProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="DockerGameServerInstanceManager"/> class.
    /// </summary>
    /// <param name="serverProvider">The server provider.</param>
    public DockerGameServerInstanceManager(IServerProvider serverProvider)
    {
        this._serverProvider = serverProvider;
    }

    /// <inheritdoc />
    public async ValueTask RestartAllAsync(bool onDatabaseInit)
    {
        var gameServers = this._serverProvider.Servers.OfType<GameServerClient>().ToList();
        foreach (var gameServer in gameServers)
        {
            // The process ends, and it's started again by the restart policy of its container.
            await gameServer.RestartAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask InitializeGameServerAsync(byte serverId)
    {
        // TODO: Implement this... by starting a new docker container
    }

    /// <inheritdoc />
    /// <remarks>
    /// Each game server is an own process, so it reloads its configuration by ending it. It's started again by the restart policy of its container.
    /// </remarks>
    public async ValueTask<GameServerAdminResult> ReloadGameServerAsync(byte serverId, Guid instanceId, bool disconnectPlayers, CancellationToken cancellationToken)
        => this._serverProvider.Servers.OfType<GameServerClient>().FirstOrDefault(server => server.Id == serverId) is { } gameServer
            ? await gameServer.ReloadConfigurationAsync(instanceId, disconnectPlayers, cancellationToken).ConfigureAwait(false)
            : new GameServerAdminResult(false, "The game server doesn't exist.");

    /// <inheritdoc />
    public async ValueTask RemoveGameServerAsync(byte serverId)
    {
        var gameServer = this._serverProvider.Servers
            .Where(server => server.Type == ServerType.GameServer)
            .FirstOrDefault(server => server.Id == serverId);
        if (gameServer is not null)
        {
            await gameServer.ShutdownAsync().ConfigureAwait(false);

            // TODO: Remove the docker container
        }
    }
}