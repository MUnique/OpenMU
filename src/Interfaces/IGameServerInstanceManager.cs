// <copyright file="IGameServerInstanceManager.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

using System.Threading;

/// <summary>
/// Interface for an instance which manages game servers.
/// </summary>
public interface IGameServerInstanceManager
{
    /// <summary>
    /// Restarts all servers of this container.
    /// </summary>
    /// <param name="onDatabaseInit">If set to <c>true</c>, this method is called during a database initialization.</param>
    ValueTask RestartAllAsync(bool onDatabaseInit);

    /// <summary>
    /// Initializes a game server.
    /// </summary>
    /// <param name="serverId">The server identifier.</param>
    ValueTask InitializeGameServerAsync(byte serverId);

    /// <summary>
    /// Removes the game server instance.
    /// </summary>
    /// <param name="serverId">The server identifier.</param>
    ValueTask RemoveGameServerAsync(byte serverId);

    /// <summary>
    /// Replaces a single game server by a new one which uses the saved configuration. The other game servers continue to run.
    /// </summary>
    /// <param name="serverId">The server identifier.</param>
    /// <param name="instanceId">The running instance for which it was approved, see <see cref="GameServerLifecycleState.InstanceId"/>.</param>
    /// <param name="disconnectPlayers">Whether players may be disconnected. Otherwise, the server has to be empty.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result. When it's refused, the server continues to run as before.</returns>
    ValueTask<GameServerAdminResult> ReloadGameServerAsync(byte serverId, Guid instanceId, bool disconnectPlayers, CancellationToken cancellationToken);
}
