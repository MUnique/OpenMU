// <copyright file="QuestMapEntranceFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Feature plugin which provides the configuration of the NPCs who let players with a specific quest enter a map.
/// </summary>
/// <remarks>
/// If the plugin is not active, the default configuration is used.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.QuestMapEntranceFeaturePlugIn_Name), Description = nameof(PlugInResources.QuestMapEntranceFeaturePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("6DAD8ABB-7FB9-47F4-AABF-2771A3F2C714")]
public class QuestMapEntranceFeaturePlugIn : IFeaturePlugIn, ISupportCustomConfiguration<QuestMapEntranceConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc/>
    public QuestMapEntranceConfiguration? Configuration { get; set; }

    /// <summary>
    /// Gets the active configuration of the specified game context.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The active configuration.</returns>
    public static QuestMapEntranceConfiguration GetActiveConfiguration(IGameContext gameContext)
        => gameContext.FeaturePlugIns.GetPlugIn<QuestMapEntranceFeaturePlugIn>()?.Configuration ?? new QuestMapEntranceConfiguration();

    /// <inheritdoc />
    public object CreateDefaultConfig() => new QuestMapEntranceConfiguration();
}
