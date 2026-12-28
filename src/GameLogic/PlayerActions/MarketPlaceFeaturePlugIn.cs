// <copyright file="MarketPlaceFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Feature plugin which provides the configuration of the warp to the Loren Market.
/// </summary>
/// <remarks>
/// If the plugin is not active, the default configuration is used.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.MarketPlaceFeaturePlugIn_Name), Description = nameof(PlugInResources.MarketPlaceFeaturePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("25E7DCBD-BD29-47BC-9309-74FA6F846021")]
public class MarketPlaceFeaturePlugIn : IFeaturePlugIn, ISupportCustomConfiguration<MarketPlaceConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc/>
    public MarketPlaceConfiguration? Configuration { get; set; }

    /// <summary>
    /// Gets the active configuration of the specified game context.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The active configuration.</returns>
    public static MarketPlaceConfiguration GetActiveConfiguration(IGameContext gameContext)
        => gameContext.FeaturePlugIns.GetPlugIn<MarketPlaceFeaturePlugIn>()?.Configuration ?? new MarketPlaceConfiguration();

    /// <inheritdoc />
    public object CreateDefaultConfig() => new MarketPlaceConfiguration();
}
