// <copyright file="RespawnResult.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The outcome of an attempt to respawn a player after death.
/// </summary>
internal enum RespawnResult
{
    /// <summary>
    /// The respawn completed, or another path already completed it.
    /// </summary>
    Completed,

    /// <summary>
    /// The respawn could not start right now, e.g. because the player is changing map or another forced
    /// placement is in progress. It should be retried.
    /// </summary>
    Deferred,

    /// <summary>
    /// There is no valid life to respawn anymore, e.g. because the player left the game or a newer death
    /// owns the player. The respawn must not be retried.
    /// </summary>
    Abandoned,
}
