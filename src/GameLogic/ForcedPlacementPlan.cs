// <copyright file="ForcedPlacementPlan.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Describes what a forced placement has to do beyond closing the player's interactions and moving it
/// to the target gate. The callbacks belong together, so they are passed as one object instead of a
/// handful of independent delegates.
/// </summary>
internal sealed record ForcedPlacementPlan
{
    /// <summary>
    /// Gets a plan for a plain forced placement, e.g. a castle siege reposition. It doesn't prepare a
    /// new life and it clears a pending respawn token when the placement completes.
    /// </summary>
    public static ForcedPlacementPlan Plain { get; } = new() { ClearsRespawnToken = true };

    /// <summary>
    /// Gets a callback which tells whether the placement is still current. <c>null</c> means that only
    /// the identity of the player and its character matter.
    /// </summary>
    public Func<bool>? IsCurrent { get; init; }

    /// <summary>
    /// Gets the synchronous preparation which commits owned resources under the state transition lock,
    /// e.g. reviving a dead player or resetting a duel partner.
    /// </summary>
    public Func<bool>? TryPrepare { get; init; }

    /// <summary>
    /// Gets a callback which publishes the attributes changed by <see cref="TryPrepare"/> after the lock
    /// was released and before the player is moved.
    /// </summary>
    public Func<ValueTask>? PublishPreparedAttributes { get; init; }

    /// <summary>
    /// Gets the synchronous bookkeeping which has to happen under the state transition lock, after the
    /// coordinates were committed.
    /// </summary>
    public Action? Complete { get; init; }

    /// <summary>
    /// Gets a value indicating whether a pending respawn token is cleared when the placement completes.
    /// A death respawn must not clear its own token before it completed.
    /// </summary>
    public bool ClearsRespawnToken { get; init; }

    /// <summary>
    /// Creates a copy of this plan with the specified current-check, keeping all other callbacks.
    /// </summary>
    /// <param name="isCurrent">The current-check which additionally validates the caller's placement context.</param>
    /// <returns>The composed plan.</returns>
    public ForcedPlacementPlan WithCurrent(Func<bool> isCurrent) => this with { IsCurrent = isCurrent };
}
