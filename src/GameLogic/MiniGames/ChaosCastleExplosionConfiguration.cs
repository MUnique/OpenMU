// <copyright file="ChaosCastleExplosionConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

using System.ComponentModel;

/// <summary>
/// The configuration of the explosion of a died monster in the Chaos Castle, which pushes the players nearby away.
/// The default values are the ones of the original game, so that nothing changes without a configuration.
/// </summary>
/// <remarks>
/// A server operator who finds the push too strong can lower the chance, or the distances of the steps.
/// The distance of a player to the explosion is rounded down to a step between 0 (next to the monster) and 3.
/// The push of a step is a number of coordinates on each axis between its minimum and its maximum.
/// </remarks>
public class ChaosCastleExplosionConfiguration
{
    /// <summary>
    /// Gets or sets the chance in percent, that a died monster explodes. 0 turns the explosions off.
    /// </summary>
    [DefaultValue(50)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_ExplosionChancePercent_Caption), Description = nameof(PlugInResources.ChaosCastleExplosionConfiguration_ExplosionChancePercent_Description), ResourceType = typeof(PlugInResources))]
    [Range(0, 100)]
    public int ExplosionChancePercent { get; set; } = 50;

    /// <summary>
    /// Gets or sets the minimum push in coordinates on each axis of a player at the distance step 0.
    /// </summary>
    [DefaultValue(3)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_Push0Min_Caption), ResourceType = typeof(PlugInResources))]
    [Range(0, 10)]
    public int Push0Min { get; set; } = 3;

    /// <summary>
    /// Gets or sets the maximum push in coordinates on each axis of a player at the distance step 0.
    /// </summary>
    [DefaultValue(4)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_Push0Max_Caption), ResourceType = typeof(PlugInResources))]
    [Range(0, 10)]
    public int Push0Max { get; set; } = 4;

    /// <summary>
    /// Gets or sets the minimum push in coordinates on each axis of a player at the distance step 1.
    /// </summary>
    [DefaultValue(3)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_Push1Min_Caption), ResourceType = typeof(PlugInResources))]
    [Range(0, 10)]
    public int Push1Min { get; set; } = 3;

    /// <summary>
    /// Gets or sets the maximum push in coordinates on each axis of a player at the distance step 1.
    /// </summary>
    [DefaultValue(4)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_Push1Max_Caption), ResourceType = typeof(PlugInResources))]
    [Range(0, 10)]
    public int Push1Max { get; set; } = 4;

    /// <summary>
    /// Gets or sets the minimum push in coordinates on each axis of a player at the distance step 2.
    /// </summary>
    [DefaultValue(2)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_Push2Min_Caption), ResourceType = typeof(PlugInResources))]
    [Range(0, 10)]
    public int Push2Min { get; set; } = 2;

    /// <summary>
    /// Gets or sets the maximum push in coordinates on each axis of a player at the distance step 2.
    /// </summary>
    [DefaultValue(3)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_Push2Max_Caption), ResourceType = typeof(PlugInResources))]
    [Range(0, 10)]
    public int Push2Max { get; set; } = 3;

    /// <summary>
    /// Gets or sets the minimum push in coordinates on each axis of a player at the distance step 3.
    /// </summary>
    [DefaultValue(0)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_Push3Min_Caption), ResourceType = typeof(PlugInResources))]
    [Range(0, 10)]
    public int Push3Min { get; set; } = 0;

    /// <summary>
    /// Gets or sets the maximum push in coordinates on each axis of a player at the distance step 3.
    /// </summary>
    [DefaultValue(1)]
    [Display(Name = nameof(PlugInResources.ChaosCastleExplosionConfiguration_Push3Max_Caption), ResourceType = typeof(PlugInResources))]
    [Range(0, 10)]
    public int Push3Max { get; set; } = 1;

    /// <summary>
    /// Gets the push of a player at the given distance step.
    /// </summary>
    /// <param name="distance">The distance of the player to the explosion, from 0 to 3.</param>
    /// <returns>The minimum and the maximum push in coordinates on each axis. The maximum is never lower than the minimum.</returns>
    public (int Min, int Max) GetPush(int distance)
    {
        var (min, max) = distance switch
        {
            <= 0 => (this.Push0Min, this.Push0Max),
            1 => (this.Push1Min, this.Push1Max),
            2 => (this.Push2Min, this.Push2Max),
            _ => (this.Push3Min, this.Push3Max),
        };

        min = Math.Max(0, min);
        return (min, Math.Max(min, max));
    }
}
