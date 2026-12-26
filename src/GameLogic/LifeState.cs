// <copyright file="LifeState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The phase of the current life which the <see cref="RespawnCoordinator"/> owns.
/// </summary>
/// <remarks>
/// The states are mutually exclusive and only change while the coordinator's lock is held. Keeping
/// them explicit prevents the life token, the respawn claim and the deferred map-change death from
/// drifting apart into an implicit state machine.
/// </remarks>
internal enum LifeState
{
    /// <summary>
    /// No death owns the current life. A forced placement may still be in progress.
    /// </summary>
    Alive,

    /// <summary>
    /// A death happened while the player was changing map. It is completed when the client signals
    /// that the new map is ready.
    /// </summary>
    DeathPending,

    /// <summary>
    /// A death owns the current life and the player waits for its scheduled respawn.
    /// </summary>
    Dead,

    /// <summary>
    /// A respawn attempt claimed the dead life and is preparing the next one.
    /// </summary>
    Respawning,

    /// <summary>
    /// The next life already started (<see cref="PlayerVitals.Revive"/> ran), but its map placement is
    /// still being committed.
    /// </summary>
    Reviving,
}
