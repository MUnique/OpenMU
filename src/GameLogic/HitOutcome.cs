// <copyright file="HitOutcome.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The outcome of committing damage or a health cost to the vitals of a player.
/// </summary>
internal enum HitOutcome
{
    /// <summary>
    /// Nothing was applied, because the life was already over.
    /// </summary>
    Rejected,

    /// <summary>
    /// The hit took effect and the life continues.
    /// </summary>
    Survived,

    /// <summary>
    /// The hit took the last health and owns the death of the life.
    /// </summary>
    Lethal,
}
