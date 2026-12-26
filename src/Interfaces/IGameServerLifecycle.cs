// <copyright file="IGameServerLifecycle.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

using System.Threading;

/// <summary>
/// Administration of the lifecycle of one running game server.
/// </summary>
/// <remarks>Internal server channel. Public front ends must authorize and audit writes before calling it.</remarks>
public interface IGameServerLifecycle
{
    /// <summary>
    /// Reads the current state.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The current state.</returns>
    ValueTask<GameServerLifecycleState> GetLifecycleStateAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Pauses or allows new logins. Players who are logged in already can continue to play.
    /// </summary>
    /// <param name="instanceId">The instance for which it was approved.</param>
    /// <param name="paused">Whether new logins should be refused.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result.</returns>
    ValueTask<GameServerAdminResult> SetLoginsPausedAsync(Guid instanceId, bool paused, CancellationToken cancellationToken);

    /// <summary>
    /// Refuses new logins and shuts the server down, if it's empty or if disconnecting everyone was approved.
    /// </summary>
    /// <param name="instanceId">The instance for which it was approved.</param>
    /// <param name="disconnectPlayers">Whether players may be disconnected.</param>
    /// <param name="restart">Whether the server should be started again with the configuration it has already loaded.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result. When it's refused, the server continues to run as before.</returns>
    ValueTask<GameServerAdminResult> CloseAsync(Guid instanceId, bool disconnectPlayers, bool restart, CancellationToken cancellationToken);

    /// <summary>
    /// Applies the saved drop rules (drop item groups, and which monsters, maps and items use them) without disconnecting anyone.
    /// </summary>
    /// <param name="instanceId">The instance for which it was approved.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result.</returns>
    ValueTask<GameServerAdminResult> ReloadDropRulesAsync(Guid instanceId, CancellationToken cancellationToken);
}
