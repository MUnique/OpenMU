// <copyright file="DragonRoarSkillConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Configuration for the <see cref="DragonRoarSkillPlugIn"/>.
/// </summary>
/// <remarks>
/// It is also used by the <see cref="PhoenixShotSkillPlugIn"/>, with a smaller range by default.
/// </remarks>
public class DragonRoarSkillConfiguration
{
    /// <summary>
    /// Gets or sets the range around the target, in which additional targets are searched.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DragonRoarSkillConfiguration_Range_Name))]
    [Range(0, 15)]
    public int Range { get; set; } = 3;

    /// <summary>
    /// Gets or sets the maximum number of additional targets.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DragonRoarSkillConfiguration_MaximumAdditionalTargets_Name))]
    [Range(0, 100)]
    public int MaximumAdditionalTargets { get; set; } = 7;

    /// <summary>
    /// Gets or sets the number of additional targets which are always hit. The others are hit with the <see cref="AdditionalHitChancePercent"/>.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DragonRoarSkillConfiguration_GuaranteedAdditionalTargets_Name))]
    [Range(0, 100)]
    public int GuaranteedAdditionalTargets { get; set; } = 3;

    /// <summary>
    /// Gets or sets the chance in percent to hit an additional target after the <see cref="GuaranteedAdditionalTargets"/>.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DragonRoarSkillConfiguration_AdditionalHitChancePercent_Name))]
    [Range(0, 100)]
    public int AdditionalHitChancePercent { get; set; } = 50;
}
