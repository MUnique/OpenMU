// <copyright file="MarketPlaceConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

/// <summary>
/// The configuration of the warp to the market, see <see cref="MarketPlaceFeaturePlugIn"/>.
/// </summary>
public class MarketPlaceConfiguration
{
    /// <summary>
    /// Gets or sets the number of the map of the market.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.MarketPlaceConfiguration_MarketMapNumber_Name))]
    public short MarketMapNumber { get; set; } = 79;

    /// <summary>
    /// Gets or sets the number of the map to which the players are warped back from the market. By default, it's Lorencia (0).
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.MarketPlaceConfiguration_ReturnMapNumber_Name))]
    public short ReturnMapNumber { get; set; }
}
