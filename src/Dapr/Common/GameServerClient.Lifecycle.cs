// <copyright file="GameServerClient.Lifecycle.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Dapr.Common;

using System.Threading;
using MUnique.OpenMU.Interfaces;

/// <content>The administration of the lifecycle of a remote game server.</content>
public sealed partial class GameServerClient : IGameServerLifecycle
{
    /// <summary>
    /// The game server saves and disconnects all of its players before it answers.
    /// </summary>
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The game server loads the whole saved configuration before it answers.
    /// </summary>
    private static readonly TimeSpan ReloadTimeout = TimeSpan.FromMinutes(2);

    /// <inheritdoc />
    public ValueTask<GameServerLifecycleState> GetLifecycleStateAsync(CancellationToken cancellationToken)
        => this.InvokeAdministrationAsync<GameServerLifecycleState>(nameof(this.GetLifecycleStateAsync), new(), cancellationToken);

    /// <inheritdoc />
    public ValueTask<GameServerAdminResult> SetLoginsPausedAsync(Guid instanceId, bool paused, CancellationToken cancellationToken)
        => this.InvokeAdministrationAsync<GameServerAdminResult>(nameof(this.SetLoginsPausedAsync), new() { InstanceId = instanceId, AreLoginsPaused = paused }, cancellationToken);

    /// <inheritdoc />
    public ValueTask<GameServerAdminResult> CloseAsync(Guid instanceId, bool disconnectPlayers, bool restart, CancellationToken cancellationToken)
        => this.InvokeAdministrationAsync<GameServerAdminResult>(nameof(this.CloseAsync), new() { InstanceId = instanceId, DisconnectPlayers = disconnectPlayers, Restart = restart }, cancellationToken, CloseTimeout);

    /// <inheritdoc />
    public ValueTask<GameServerAdminResult> ReloadDropRulesAsync(Guid instanceId, CancellationToken cancellationToken)
        => this.InvokeAdministrationAsync<GameServerAdminResult>(nameof(this.ReloadDropRulesAsync), new() { InstanceId = instanceId }, cancellationToken, ReloadTimeout);

    /// <summary>
    /// Shuts the game server down and ends its process, so that it loads the saved configuration when it's started again.
    /// </summary>
    /// <param name="instanceId">The instance for which it was approved.</param>
    /// <param name="disconnectPlayers">Whether players may be disconnected.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result.</returns>
    public ValueTask<GameServerAdminResult> ReloadConfigurationAsync(Guid instanceId, bool disconnectPlayers, CancellationToken cancellationToken)
        => this.InvokeAdministrationAsync<GameServerAdminResult>(nameof(this.ReloadConfigurationAsync), new() { InstanceId = instanceId, DisconnectPlayers = disconnectPlayers }, cancellationToken, CloseTimeout);
}
