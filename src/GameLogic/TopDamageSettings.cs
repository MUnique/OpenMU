// <copyright file="TopDamageSettings.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The rules by which a <see cref="TopDamageTracker"/> finds the player who dealt the most damage to a monster.
/// </summary>
public class TopDamageSettings
{
    /// <summary>
    /// Gets or sets the number of attackers a monster remembers.
    /// </summary>
    public int MaximumAttackers { get; set; } = 40;

    /// <summary>
    /// Gets or sets the maximum distance in cells between an attacker and the monster, measured as the euclidean distance,
    /// rounded down.
    /// </summary>
    public int MaximumDistance { get; set; } = 20;

    /// <summary>
    /// Gets or sets how long ago the last hit of an attacker may be.
    /// </summary>
    public TimeSpan LastHitMaximumAge { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets a value indicating whether the members of a party count as one by their summed damage, represented by the
    /// member with the highest own damage.
    /// </summary>
    public bool IsPartyPooled { get; set; } = true;
}
