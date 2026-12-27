// <copyright file="ChainLightningSkillConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Configuration for the <see cref="ChainLightningSkillPlugIn"/>.
/// </summary>
public class ChainLightningSkillConfiguration
{
    /// <summary>
    /// Gets or sets the range around a target, in which the next target is searched.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.ChainLightningSkillConfiguration_JumpRange_Name))]
    [Range(0, 15)]
    public int JumpRange { get; set; } = 2;

    /// <summary>
    /// Gets or sets the time until the next target is hit. It's limited to 10 seconds.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.ChainLightningSkillConfiguration_JumpDelay_Name))]
    public TimeSpan JumpDelay { get; set; } = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// Gets or sets the damage to the second target in percent.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.ChainLightningSkillConfiguration_SecondTargetDamagePercent_Name))]
    [Range(0, 1000)]
    public int SecondTargetDamagePercent { get; set; } = 70;

    /// <summary>
    /// Gets or sets the damage to the third target in percent.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.ChainLightningSkillConfiguration_ThirdTargetDamagePercent_Name))]
    [Range(0, 1000)]
    public int ThirdTargetDamagePercent { get; set; } = 50;
}
