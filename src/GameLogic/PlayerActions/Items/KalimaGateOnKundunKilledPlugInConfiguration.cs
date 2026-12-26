// <copyright file="KalimaGateOnKundunKilledPlugInConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// The configuration of the <see cref="KalimaGateOnKundunKilledPlugIn"/>.
/// </summary>
public class KalimaGateOnKundunKilledPlugInConfiguration
{
    /// <summary>
    /// Gets or sets the numbers of the monsters which open a gate to the next level of Kalima, when they are killed on a Kalima map.
    /// </summary>
    /// <remarks>
    /// By default, these are the Illusions of Kundun of Kalima 1 to 5. The Illusion of Kundun of Kalima 6 (338) opens no gate,
    /// so Kalima 7 can only be entered with a lost map or a ticket.
    /// </remarks>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.KalimaGateOnKundunKilledPlugInConfiguration_IllusionOfKundunNumbers_Name))]
    public List<short> IllusionOfKundunNumbers { get; set; } = [161, 181, 189, 197, 267];

    /// <summary>
    /// Gets or sets the delay after which the gate starts to warp the killer and his party.
    /// </summary>
    /// <remarks>
    /// The gate opens where the Illusion of Kundun died, and its drop lands there as well.
    /// Without a delay, the killers standing at the corpse would be warped before they can pick up the drop.
    /// </remarks>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.KalimaGateOnKundunKilledPlugInConfiguration_WarpDelay_Name))]
    public TimeSpan WarpDelay { get; set; } = TimeSpan.FromSeconds(10);
}
