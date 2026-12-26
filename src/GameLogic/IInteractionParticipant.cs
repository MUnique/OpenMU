// <copyright file="IInteractionParticipant.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Implemented by player interactions (trades, NPC dialogs, party invitations) that must
/// be ended cleanly when their owner dies or undergoes forced placement.
/// </summary>
public interface IInteractionParticipant
{
    /// <summary>
    /// Called when the owning player is dying or being forcibly relocated, so the
    /// interaction can cancel or close itself without leaving stale state behind.
    /// </summary>
    /// <param name="reason">The reason why the interaction is being interrupted.</param>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous cleanup.</returns>
    ValueTask OnInteractionInterruptedAsync(InteractionInterruption reason);
}
