// <copyright file="HitCommit.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The result of committing damage or a health cost to the vitals of a player.
/// </summary>
internal readonly record struct HitCommit
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HitCommit" /> struct.
    /// </summary>
    /// <param name="outcome">The outcome of the commit.</param>
    /// <param name="split">The part of the hit which reached shield and health.</param>
    private HitCommit(HitOutcome outcome, DamageSplit split)
    {
        this.Outcome = outcome;
        this.Split = split;
    }

    /// <summary>
    /// Gets a commit of a hit which took no effect, because the life was already over.
    /// </summary>
    public static HitCommit Rejected => new(HitOutcome.Rejected, default);

    /// <summary>
    /// Gets the outcome of the commit.
    /// </summary>
    public HitOutcome Outcome { get; }

    /// <summary>
    /// Gets the part of the hit which reached shield and health.
    /// </summary>
    public DamageSplit Split { get; }

    /// <summary>
    /// Gets a value indicating whether nothing was applied, because the life was already over.
    /// </summary>
    public bool IsRejected => this.Outcome == HitOutcome.Rejected;

    /// <summary>
    /// Gets a value indicating whether this commit took the last health of the life.
    /// </summary>
    public bool IsLethal => this.Outcome == HitOutcome.Lethal;

    /// <summary>
    /// Creates the commit of a hit which took effect and survived.
    /// </summary>
    /// <param name="split">The part of the hit which reached shield and health.</param>
    /// <returns>The commit.</returns>
    public static HitCommit Accepted(DamageSplit split)
        => new(HitOutcome.Survived, split);

    /// <summary>
    /// Creates the commit of a hit which took the last health of the life.
    /// </summary>
    /// <param name="split">The part of the hit which reached shield and health.</param>
    /// <returns>The commit.</returns>
    public static HitCommit Lethal(DamageSplit split)
        => new(HitOutcome.Lethal, split);
}
