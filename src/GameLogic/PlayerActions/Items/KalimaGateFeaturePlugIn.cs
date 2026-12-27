// <copyright file="KalimaGateFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Feature plugin which provides the configuration of the gates to Kalima.
/// </summary>
/// <remarks>
/// If the plugin is not active, the default configuration is used.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.KalimaGateFeaturePlugIn_Name), Description = nameof(PlugInResources.KalimaGateFeaturePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("89139905-407C-411B-A2A0-EC98FB198759")]
public class KalimaGateFeaturePlugIn : IFeaturePlugIn, ISupportCustomConfiguration<KalimaGateConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc/>
    public KalimaGateConfiguration? Configuration { get; set; }

    /// <summary>
    /// Gets the active configuration of the specified game context.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The active configuration.</returns>
    public static KalimaGateConfiguration GetActiveConfiguration(IGameContext gameContext)
        => gameContext.FeaturePlugIns.GetPlugIn<KalimaGateFeaturePlugIn>()?.Configuration ?? new KalimaGateConfiguration();

    /// <inheritdoc />
    public object CreateDefaultConfig() => new KalimaGateConfiguration();
}
