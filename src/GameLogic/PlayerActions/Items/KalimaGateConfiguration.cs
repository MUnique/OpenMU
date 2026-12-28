// <copyright file="KalimaGateConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// The configuration of the gates to Kalima, see <see cref="KalimaGateFeaturePlugIn"/>.
/// </summary>
public class KalimaGateConfiguration
{
    /// <summary>
    /// Gets or sets the levels of Kalima, beginning with the first one.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.KalimaGateConfiguration_Levels_Name))]
    public IList<KalimaLevelConfiguration> Levels { get; set; } = new List<KalimaLevelConfiguration>
    {
        new() { MapNumber = 24, GateNpcNumber = 152 },
        new() { MapNumber = 25, GateNpcNumber = 153 },
        new() { MapNumber = 26, GateNpcNumber = 154 },
        new() { MapNumber = 27, GateNpcNumber = 155 },
        new() { MapNumber = 28, GateNpcNumber = 156 },
        new() { MapNumber = 29, GateNpcNumber = 157 },
        new() { MapNumber = 36, GateNpcNumber = 158 },
    };

    /// <summary>
    /// Gets or sets the time after which a gate disappears.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.KalimaGateConfiguration_GateDuration_Name))]
    public TimeSpan GateDuration { get; set; } = TimeSpan.FromMinutes(1);
}
