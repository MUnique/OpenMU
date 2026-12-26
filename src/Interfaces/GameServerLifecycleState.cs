// <copyright file="GameServerLifecycleState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>What an administrator needs to know before stopping, restarting or reloading a game server.</summary>
/// <param name="InstanceId">The identifier of the running instance. It changes when the server is replaced, so that a request for a previous instance can be refused.</param>
/// <param name="State">The state of the server.</param>
/// <param name="AreLoginsPaused">Whether the server refuses new logins.</param>
/// <param name="OnlinePlayers">The number of logged in players, without bots and offline leveling characters.</param>
/// <param name="OfflineCharacters">The number of characters which are leveling offline, without bots.</param>
public sealed record GameServerLifecycleState(Guid InstanceId, ServerState State, bool AreLoginsPaused, int OnlinePlayers, int OfflineCharacters)
{
    /// <summary>
    /// Gets a value indicating whether nobody would be disconnected.
    /// </summary>
    public bool IsEmpty => this.OnlinePlayers == 0 && this.OfflineCharacters == 0;
}
