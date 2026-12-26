// <copyright file="MossRewardItem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

using System.ComponentModel;
using System.Text.Json.Serialization;

/// <summary>
/// One possible outcome of a gamble: an item and the values which differ from the
/// <see cref="MossMerchantConfiguration.Defaults"/>.
/// </summary>
public sealed class MossRewardItem
{
    /// <summary>
    /// Gets or sets the item group of the reward.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumItemGroup)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_ItemGroup_Caption), Description = nameof(PlugInResources.MossRewardItem_ItemGroup_Description), ResourceType = typeof(PlugInResources))]
    public byte ItemGroup { get; set; }

    /// <summary>
    /// Gets or sets the item number of the reward.
    /// </summary>
    [Range(0, short.MaxValue)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_ItemNumber_Caption), Description = nameof(PlugInResources.MossRewardItem_ItemNumber_Description), ResourceType = typeof(PlugInResources))]
    public short ItemNumber { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the whole server is notified when this reward is won.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_Announce_Caption), Description = nameof(PlugInResources.MossRewardItem_Announce_Description), ResourceType = typeof(PlugInResources))]
    public bool Announce { get; set; }

    /// <summary>
    /// Gets or sets the weight of the outcome, relative to the other outcomes; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, int.MaxValue)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_Weight_Caption), Description = nameof(PlugInResources.MossRewardItem_Weight_Description), ResourceType = typeof(PlugInResources))]
    public int? Weight { get; set; }

    /// <summary>
    /// Gets or sets the minimum item level; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumItemLevel)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MinimumLevel_Caption), Description = nameof(PlugInResources.MossRewardItem_MinimumLevel_Description), ResourceType = typeof(PlugInResources))]
    public byte? MinimumLevel { get; set; }

    /// <summary>
    /// Gets or sets the maximum item level; <see langword="null"/> uses the default value. A value below the
    /// minimum is treated as equal to it.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumItemLevel)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MaximumLevel_Caption), Description = nameof(PlugInResources.MossRewardItem_MaximumLevel_Description), ResourceType = typeof(PlugInResources))]
    public byte? MaximumLevel { get; set; }

    /// <summary>
    /// Gets or sets the chance in percent that the reward has its skill; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumPercentage)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_SkillChancePercentage_Caption), Description = nameof(PlugInResources.MossRewardItem_SkillChancePercentage_Description), ResourceType = typeof(PlugInResources))]
    public int? SkillChancePercentage { get; set; }

    /// <summary>
    /// Gets or sets the chance in percent that the reward has the luck option; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumPercentage)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_LuckChancePercentage_Caption), Description = nameof(PlugInResources.MossRewardItem_LuckChancePercentage_Description), ResourceType = typeof(PlugInResources))]
    public int? LuckChancePercentage { get; set; }

    /// <summary>
    /// Gets or sets the chance in percent that the reward has the additional option; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumPercentage)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_AdditionalOptionChancePercentage_Caption), Description = nameof(PlugInResources.MossRewardItem_AdditionalOptionChancePercentage_Description), ResourceType = typeof(PlugInResources))]
    public int? AdditionalOptionChancePercentage { get; set; }

    /// <summary>
    /// Gets or sets the minimum level of the additional option, where one level stands for +4; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumAdditionalOptionLevel)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MinimumAdditionalOptionLevel_Caption), Description = nameof(PlugInResources.MossRewardItem_MinimumAdditionalOptionLevel_Description), ResourceType = typeof(PlugInResources))]
    public byte? MinimumAdditionalOptionLevel { get; set; }

    /// <summary>
    /// Gets or sets the maximum level of the additional option; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumAdditionalOptionLevel)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MaximumAdditionalOptionLevel_Caption), Description = nameof(PlugInResources.MossRewardItem_MaximumAdditionalOptionLevel_Description), ResourceType = typeof(PlugInResources))]
    public byte? MaximumAdditionalOptionLevel { get; set; }

    /// <summary>
    /// Gets or sets the chance in percent that the reward has excellent options; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumPercentage)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_ExcellentChancePercentage_Caption), Description = nameof(PlugInResources.MossRewardItem_ExcellentChancePercentage_Description), ResourceType = typeof(PlugInResources))]
    public int? ExcellentChancePercentage { get; set; }

    /// <summary>
    /// Gets or sets the minimum number of excellent options if the roll succeeds; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumExcellentOptions)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MinimumExcellentOptions_Caption), Description = nameof(PlugInResources.MossRewardItem_MinimumExcellentOptions_Description), ResourceType = typeof(PlugInResources))]
    public byte? MinimumExcellentOptions { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of excellent options, limited by the item; <see langword="null"/> uses the default value.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumExcellentOptions)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MaximumExcellentOptions_Caption), Description = nameof(PlugInResources.MossRewardItem_MaximumExcellentOptions_Description), ResourceType = typeof(PlugInResources))]
    public byte? MaximumExcellentOptions { get; set; }

    /// <summary>
    /// Gets the number of values which replace the default values.
    /// </summary>
    [JsonIgnore]
    [Browsable(false)]
    public int OverrideCount =>
        (this.Weight.HasValue ? 1 : 0)
        + (this.MinimumLevel.HasValue ? 1 : 0)
        + (this.MaximumLevel.HasValue ? 1 : 0)
        + (this.SkillChancePercentage.HasValue ? 1 : 0)
        + (this.LuckChancePercentage.HasValue ? 1 : 0)
        + (this.AdditionalOptionChancePercentage.HasValue ? 1 : 0)
        + (this.MinimumAdditionalOptionLevel.HasValue ? 1 : 0)
        + (this.MaximumAdditionalOptionLevel.HasValue ? 1 : 0)
        + (this.ExcellentChancePercentage.HasValue ? 1 : 0)
        + (this.MinimumExcellentOptions.HasValue ? 1 : 0)
        + (this.MaximumExcellentOptions.HasValue ? 1 : 0);

    /// <summary>
    /// Resolves this reward against the <paramref name="defaults"/>.
    /// </summary>
    /// <param name="defaults">The default values.</param>
    /// <returns>The profile which decides how this reward is generated.</returns>
    public MossRewardProfile Resolve(MossRewardProfile defaults)
    {
        return new MossRewardProfile
        {
            Weight = this.Weight ?? defaults.Weight,
            MinimumLevel = this.MinimumLevel ?? defaults.MinimumLevel,
            MaximumLevel = this.MaximumLevel ?? defaults.MaximumLevel,
            SkillChancePercentage = this.SkillChancePercentage ?? defaults.SkillChancePercentage,
            LuckChancePercentage = this.LuckChancePercentage ?? defaults.LuckChancePercentage,
            AdditionalOptionChancePercentage = this.AdditionalOptionChancePercentage ?? defaults.AdditionalOptionChancePercentage,
            MinimumAdditionalOptionLevel = this.MinimumAdditionalOptionLevel ?? defaults.MinimumAdditionalOptionLevel,
            MaximumAdditionalOptionLevel = this.MaximumAdditionalOptionLevel ?? defaults.MaximumAdditionalOptionLevel,
            ExcellentChancePercentage = this.ExcellentChancePercentage ?? defaults.ExcellentChancePercentage,
            MinimumExcellentOptions = this.MinimumExcellentOptions ?? defaults.MinimumExcellentOptions,
            MaximumExcellentOptions = this.MaximumExcellentOptions ?? defaults.MaximumExcellentOptions,
        };
    }

    /// <summary>
    /// Removes all overrides, so that this reward uses the default values again.
    /// </summary>
    public void ClearOverrides()
    {
        this.Weight = null;
        this.MinimumLevel = null;
        this.MaximumLevel = null;
        this.SkillChancePercentage = null;
        this.LuckChancePercentage = null;
        this.AdditionalOptionChancePercentage = null;
        this.MinimumAdditionalOptionLevel = null;
        this.MaximumAdditionalOptionLevel = null;
        this.ExcellentChancePercentage = null;
        this.MinimumExcellentOptions = null;
        this.MaximumExcellentOptions = null;
    }
}
