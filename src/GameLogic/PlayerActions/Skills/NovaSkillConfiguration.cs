// <copyright file="NovaSkillConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Configuration for the <see cref="NovaSkillStartPlugin"/>.
/// </summary>
/// <remarks>
/// The game client shows up to 12 stages, so more stages are not visible there.
/// </remarks>
public class NovaSkillConfiguration
{
    /// <summary>
    /// Gets or sets the additional damage of each stage. The number of entries is the number of stages.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.NovaSkillConfiguration_StageDamages_Name), Description = nameof(PlugInResources.NovaSkillConfiguration_StageDamages_Description))]
    public IList<int> StageDamages { get; set; } = new List<int> { 20, 50, 99, 160, 225, 325, 425, 550, 700, 880, 1090, 1320 };

    /// <summary>
    /// Gets or sets the time until the next stage is reached. It's limited to 10 seconds.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.NovaSkillConfiguration_StageDelay_Name))]
    public TimeSpan StageDelay { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Gets or sets the time between the release of the nova and the hits on its targets. It's limited to 10 seconds.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.NovaSkillConfiguration_HitDelay_Name))]
    public TimeSpan HitDelay { get; set; } = TimeSpan.FromMilliseconds(500);
}
