// <copyright file="HitCommit.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The result of committing damage or a health cost to the vitals of a player.
/// </summary>
/// <param name="Split">The part of the hit which reached shield and health.</param>
/// <param name="IsLethal">A value indicating whether this commit took the last health of the life.</param>
/// <param name="IsRejected">A value indicating whether nothing was applied, because the life was already over.</param>
internal readonly record struct HitCommit(DamageSplit Split, bool IsLethal, bool IsRejected)
{
    /// <summary>
    /// Gets a commit of a hit which took no effect, because the life was already over.
    /// </summary>
    public static HitCommit Rejected => new(default, false, true);

    /// <summary>
    /// Creates the commit of a hit which took effect.
    /// </summary>
    /// <param name="split">The part of the hit which reached shield and health.</param>
    /// <param name="isLethal">A value indicating whether this commit took the last health of the life.</param>
    /// <returns>The commit.</returns>
    public static HitCommit Accepted(DamageSplit split, bool isLethal) => new(split, isLethal, false);
}
