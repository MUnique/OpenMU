// <copyright file="KalimaLevelConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// A level of Kalima in the <see cref="KalimaGateConfiguration"/>.
/// </summary>
public class KalimaLevelConfiguration
{
    /// <summary>
    /// Gets or sets the number of the map.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.KalimaLevelConfiguration_MapNumber_Name))]
    public short MapNumber { get; set; }

    /// <summary>
    /// Gets or sets the number of the NPC which is the gate to this level.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.KalimaLevelConfiguration_GateNpcNumber_Name))]
    public short GateNpcNumber { get; set; }
}
