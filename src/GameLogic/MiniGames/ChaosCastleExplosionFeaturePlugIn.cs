// <copyright file="ChaosCastleExplosionFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The feature plug-in of the explosions of died monsters in the Chaos Castle. Its configuration is the chance of an
/// explosion and how far it pushes the players, so that it can be lowered in the admin panel.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ChaosCastleExplosionFeaturePlugIn_Name), Description = nameof(PlugInResources.ChaosCastleExplosionFeaturePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("58D48163-7A67-4E1C-9A51-D2E34B97AE09")]
public class ChaosCastleExplosionFeaturePlugIn : IFeaturePlugIn, ISupportCustomConfiguration<ChaosCastleExplosionConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public ChaosCastleExplosionConfiguration? Configuration { get; set; }

    /// <summary>
    /// Gets the configuration of the explosions of the game context, or the default one without the plug-in.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The configuration of the explosions.</returns>
    public static ChaosCastleExplosionConfiguration GetConfiguration(IGameContext gameContext)
    {
        return gameContext.FeaturePlugIns.GetPlugIn<ChaosCastleExplosionFeaturePlugIn>()?.Configuration ?? new ChaosCastleExplosionConfiguration();
    }

    /// <inheritdoc />
    public object CreateDefaultConfig()
    {
        return new ChaosCastleExplosionConfiguration();
    }
}
