// <copyright file="InteractionInterruption.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The reason why an interaction was interrupted.
/// </summary>
public enum InteractionInterruption
{
    /// <summary>
    /// The owning player died.
    /// </summary>
    Death,

    /// <summary>
    /// The owning player is being moved by a forced placement, e.g. a respawn or a duel reset. A plain
    /// warp is no forced placement: no other placement can take over while it runs.
    /// </summary>
    ForcedPlacement,
}
