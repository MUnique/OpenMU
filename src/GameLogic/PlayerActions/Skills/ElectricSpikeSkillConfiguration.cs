// <copyright file="ElectricSpikeSkillConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Configuration for the <see cref="ElectricSpikeSkillPlugIn"/>.
/// </summary>
public class ElectricSpikeSkillConfiguration
{
    /// <summary>
    /// Gets or sets the percentage of the current health which a nearby party member loses. At least 1 health is left.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.ElectricSpikeSkillConfiguration_HealthCostPercent_Name))]
    [Range(0, 100)]
    public int HealthCostPercent { get; set; } = 20;

    /// <summary>
    /// Gets or sets the percentage of the current mana which a nearby party member loses.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.ElectricSpikeSkillConfiguration_ManaCostPercent_Name))]
    [Range(0, 100)]
    public int ManaCostPercent { get; set; } = 5;
}
