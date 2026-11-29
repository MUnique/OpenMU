// <copyright file="MossRewardProfile.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

/// <summary>
/// The values which decide how a reward of the moss merchant looks like and how likely it is.
/// The profile of the <see cref="MossMerchantConfiguration"/> contains the default values of all rewards;
/// a <see cref="MossRewardItem"/> only has to name the values which differ.
/// </summary>
/// <remarks>
/// A common reward has a high weight and a low excellent chance; a rare reward has a low weight and an excellent
/// chance of 100. An item with excellent options is always +0; ancient and socket options are never generated.
/// </remarks>
public sealed class MossRewardProfile
{
    /// <summary>
    /// The default value of <see cref="Weight"/>.
    /// </summary>
    public static readonly int DefaultWeight = 100;

    /// <summary>
    /// The default value of <see cref="MinimumLevel"/>.
    /// </summary>
    public static readonly byte DefaultMinimumLevel = 0;

    /// <summary>
    /// The default value of <see cref="MaximumLevel"/>.
    /// </summary>
    public static readonly byte DefaultMaximumLevel = 9;

    /// <summary>
    /// The default value of <see cref="SkillChancePercentage"/>.
    /// </summary>
    public static readonly int DefaultSkillChancePercentage = 50;

    /// <summary>
    /// The default value of <see cref="LuckChancePercentage"/>.
    /// </summary>
    public static readonly int DefaultLuckChancePercentage = 25;

    /// <summary>
    /// The default value of <see cref="AdditionalOptionChancePercentage"/>.
    /// </summary>
    public static readonly int DefaultAdditionalOptionChancePercentage = 25;

    /// <summary>
    /// The default value of <see cref="MinimumAdditionalOptionLevel"/>.
    /// </summary>
    public static readonly byte DefaultMinimumAdditionalOptionLevel = 1;

    /// <summary>
    /// The default value of <see cref="MaximumAdditionalOptionLevel"/>.
    /// </summary>
    public static readonly byte DefaultMaximumAdditionalOptionLevel = 3;

    /// <summary>
    /// The default value of <see cref="ExcellentChancePercentage"/>.
    /// </summary>
    public static readonly int DefaultExcellentChancePercentage = 5;

    /// <summary>
    /// The default value of <see cref="MinimumExcellentOptions"/>.
    /// </summary>
    public static readonly byte DefaultMinimumExcellentOptions = 1;

    /// <summary>
    /// The default value of <see cref="MaximumExcellentOptions"/>.
    /// </summary>
    public static readonly byte DefaultMaximumExcellentOptions = 1;

    /// <summary>
    /// Gets or sets the weight of the outcome, relative to the other outcomes of the group.
    /// </summary>
    [Range(0, int.MaxValue)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_Weight_Caption), Description = nameof(PlugInResources.MossRewardItem_Weight_Description), ResourceType = typeof(PlugInResources))]
    public int Weight { get; set; } = DefaultWeight;

    /// <summary>
    /// Gets or sets the minimum item level of the reward.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumItemLevel)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MinimumLevel_Caption), Description = nameof(PlugInResources.MossRewardItem_MinimumLevel_Description), ResourceType = typeof(PlugInResources))]
    public byte MinimumLevel { get; set; } = DefaultMinimumLevel;

    /// <summary>
    /// Gets or sets the maximum item level of the reward. A value below the minimum is treated as equal to the minimum.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumItemLevel)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MaximumLevel_Caption), Description = nameof(PlugInResources.MossRewardItem_MaximumLevel_Description), ResourceType = typeof(PlugInResources))]
    public byte MaximumLevel { get; set; } = DefaultMaximumLevel;

    /// <summary>
    /// Gets or sets the chance in percent that the reward has its skill. Only applies to items which can have a skill.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumPercentage)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_SkillChancePercentage_Caption), Description = nameof(PlugInResources.MossRewardItem_SkillChancePercentage_Description), ResourceType = typeof(PlugInResources))]
    public int SkillChancePercentage { get; set; } = DefaultSkillChancePercentage;

    /// <summary>
    /// Gets or sets the chance in percent that the reward has the luck option, if the item can have it.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumPercentage)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_LuckChancePercentage_Caption), Description = nameof(PlugInResources.MossRewardItem_LuckChancePercentage_Description), ResourceType = typeof(PlugInResources))]
    public int LuckChancePercentage { get; set; } = DefaultLuckChancePercentage;

    /// <summary>
    /// Gets or sets the chance in percent that the reward has the additional option (+4, +8, +12), if the item can have it.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumPercentage)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_AdditionalOptionChancePercentage_Caption), Description = nameof(PlugInResources.MossRewardItem_AdditionalOptionChancePercentage_Description), ResourceType = typeof(PlugInResources))]
    public int AdditionalOptionChancePercentage { get; set; } = DefaultAdditionalOptionChancePercentage;

    /// <summary>
    /// Gets or sets the minimum level of the additional option. One level stands for +4.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumAdditionalOptionLevel)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MinimumAdditionalOptionLevel_Caption), Description = nameof(PlugInResources.MossRewardItem_MinimumAdditionalOptionLevel_Description), ResourceType = typeof(PlugInResources))]
    public byte MinimumAdditionalOptionLevel { get; set; } = DefaultMinimumAdditionalOptionLevel;

    /// <summary>
    /// Gets or sets the maximum level of the additional option; a value below the minimum is treated as equal to it.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumAdditionalOptionLevel)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MaximumAdditionalOptionLevel_Caption), Description = nameof(PlugInResources.MossRewardItem_MaximumAdditionalOptionLevel_Description), ResourceType = typeof(PlugInResources))]
    public byte MaximumAdditionalOptionLevel { get; set; } = DefaultMaximumAdditionalOptionLevel;

    /// <summary>
    /// Gets or sets the chance in percent that the reward has excellent options, if the item can have them.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumPercentage)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_ExcellentChancePercentage_Caption), Description = nameof(PlugInResources.MossRewardItem_ExcellentChancePercentage_Description), ResourceType = typeof(PlugInResources))]
    public int ExcellentChancePercentage { get; set; } = DefaultExcellentChancePercentage;

    /// <summary>
    /// Gets or sets the minimum number of excellent options if the excellent roll succeeds.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumExcellentOptions)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MinimumExcellentOptions_Caption), Description = nameof(PlugInResources.MossRewardItem_MinimumExcellentOptions_Description), ResourceType = typeof(PlugInResources))]
    public byte MinimumExcellentOptions { get; set; } = DefaultMinimumExcellentOptions;

    /// <summary>
    /// Gets or sets the maximum number of excellent options, limited by the item; a value below the minimum is
    /// treated as equal to it.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumExcellentOptions)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardItem_MaximumExcellentOptions_Caption), Description = nameof(PlugInResources.MossRewardItem_MaximumExcellentOptions_Description), ResourceType = typeof(PlugInResources))]
    public byte MaximumExcellentOptions { get; set; } = DefaultMaximumExcellentOptions;
}
