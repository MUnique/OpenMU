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
    /// Gets or sets the number of attackers a monster remembers. When all entries are taken, the entries which don't count
    /// at that moment are freed for good, to make room for a new attacker.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.TopDamageSettings_MaximumAttackers_Caption))]
    public int MaximumAttackers { get; set; } = 40;

    /// <summary>
    /// Gets or sets the maximum distance in cells between an attacker and the monster, measured as the euclidean distance,
    /// rounded down: a circle of <see cref="MaximumDistance"/> cells, unlike the square of <c>IsInRange</c>.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.TopDamageSettings_MaximumDistance_Caption))]
    public int MaximumDistance { get; set; } = 20;

    /// <summary>
    /// Gets or sets how long ago the last hit of an attacker may be.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.TopDamageSettings_LastHitMaximumAge_Caption))]
    public TimeSpan LastHitMaximumAge { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets a value indicating whether the members of a party count as one by their summed damage, represented by the
    /// member with the highest own damage.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.TopDamageSettings_IsPartyPooled_Caption))]
    public bool IsPartyPooled { get; set; } = true;
}
