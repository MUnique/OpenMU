// <copyright file="RequiemSkillConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Configuration for the <see cref="RequiemSkillPlugIn"/>.
/// </summary>
public class RequiemSkillConfiguration
{
    /// <summary>
    /// Gets or sets the duration of the stun.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.RequiemSkillConfiguration_StunDuration_Name))]
    public TimeSpan StunDuration { get; set; } = TimeSpan.FromSeconds(3);
}
