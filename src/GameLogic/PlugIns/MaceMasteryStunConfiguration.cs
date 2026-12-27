// <copyright file="MaceMasteryStunConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

/// <summary>
/// Configuration for the <see cref="MaceMasteryStunPlugIn"/>.
/// </summary>
public class MaceMasteryStunConfiguration
{
    /// <summary>
    /// Gets or sets the duration of the stun.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.MaceMasteryStunConfiguration_StunDuration_Name))]
    public TimeSpan StunDuration { get; set; } = TimeSpan.FromSeconds(2);
}
