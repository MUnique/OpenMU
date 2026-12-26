// <copyright file="MossRewardGroup.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

/// <summary>
/// The possible rewards of one item of the moss shop.
/// </summary>
public sealed class MossRewardGroup
{
    /// <summary>
    /// Gets or sets the item group of the moss shop item.
    /// </summary>
    [Range(0, MossRewardLimits.MaximumItemGroup)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardGroup_MossItemGroup_Caption), Description = nameof(PlugInResources.MossRewardGroup_MossItemGroup_Description), ResourceType = typeof(PlugInResources))]
    public byte MossItemGroup { get; set; } = 13;

    /// <summary>
    /// Gets or sets the item number of the moss shop item.
    /// </summary>
    [Range(0, short.MaxValue)]
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardGroup_MossItemNumber_Caption), Description = nameof(PlugInResources.MossRewardGroup_MossItemNumber_Description), ResourceType = typeof(PlugInResources))]
    public short MossItemNumber { get; set; }

    /// <summary>
    /// Gets or sets the rewards which can be won.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Display(Name = nameof(PlugInResources.MossRewardGroup_Rewards_Caption), Description = nameof(PlugInResources.MossRewardGroup_Rewards_Description), ResourceType = typeof(PlugInResources))]
    public IList<MossRewardItem> Rewards { get; set; } = [];
}
