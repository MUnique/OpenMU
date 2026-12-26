// <copyright file="InitialItemsConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.InitialItems;

using MUnique.OpenMU.DataModel.Composition;

/// <summary>
/// The configuration of the <see cref="InitialItemsPlugIn"/>.
/// </summary>
public class InitialItemsConfiguration
{
    /// <summary>
    /// Gets or sets the items which newly created characters get.
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItemsConfiguration_Items_Name), Description = nameof(PlugInResources.InitialItemsConfiguration_Items_Description), ResourceType = typeof(PlugInResources))]
    [MemberOfAggregate]
    [ScaffoldColumn(true)]
    public ICollection<InitialItem> Items { get; set; } = new List<InitialItem>();
}
