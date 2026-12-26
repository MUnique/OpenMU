// <copyright file="TopDamageTrackingPlugInConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

/// <summary>
/// The configuration of the <see cref="TopDamageTrackingPlugIn"/>.
/// </summary>
public class TopDamageTrackingPlugInConfiguration
{
    /// <summary>
    /// Gets or sets the rules by which the player who dealt the most damage is found.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.TopDamageTrackingPlugInConfiguration_Settings_Caption))]
    public TopDamageSettings Settings { get; set; } = new();

    /// <summary>
    /// Gets or sets the numbers of the monsters whose damage is tracked.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.TopDamageTrackingPlugInConfiguration_MonsterNumbers_Caption))]
    public List<short> MonsterNumbers { get; set; } = [];
}
