// <copyright file="DrainLifeSkillConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Configuration for the <see cref="DrainLifeSkillPlugIn"/>.
/// </summary>
public class DrainLifeSkillConfiguration
{
    /// <summary>
    /// Gets or sets the divisor of the total energy of the attacker, whose result is restored when a monster is hit.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DrainLifeSkillConfiguration_MonsterEnergyDivisor_Name), Description = nameof(PlugInResources.DrainLifeSkillConfiguration_MonsterEnergyDivisor_Description))]
    [Range(0.1, 100000)]
    public float MonsterEnergyDivisor { get; set; } = 15;

    /// <summary>
    /// Gets or sets the divisor of the level of a monster, whose result is additionally restored when it is hit.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DrainLifeSkillConfiguration_MonsterLevelDivisor_Name), Description = nameof(PlugInResources.DrainLifeSkillConfiguration_MonsterLevelDivisor_Description))]
    [Range(0.1, 100000)]
    public float MonsterLevelDivisor { get; set; } = 2.5f;

    /// <summary>
    /// Gets or sets the divisor of the total energy of the attacker, whose result is restored when a player is hit.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DrainLifeSkillConfiguration_PlayerEnergyDivisor_Name), Description = nameof(PlugInResources.DrainLifeSkillConfiguration_PlayerEnergyDivisor_Description))]
    [Range(0.1, 100000)]
    public float PlayerEnergyDivisor { get; set; } = 23;

    /// <summary>
    /// Gets or sets the factor of the damage to a player, which is additionally restored.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DrainLifeSkillConfiguration_PlayerDamageFactor_Name), Description = nameof(PlugInResources.DrainLifeSkillConfiguration_PlayerDamageFactor_Description))]
    [Range(0.0, 100.0)]
    public float PlayerDamageFactor { get; set; } = 0.1f;
}
