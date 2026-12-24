// <copyright file="SourceItem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Drops;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>An item which is provided by a source.</summary>
/// <param name="Item">The item definition.</param>
/// <param name="Level">The level of the item, if the source defines it.</param>
/// <param name="Chance">The chance per kill, opened box or given reward; <c>null</c>, if the source has none or if it can't be calculated.</param>
public sealed record SourceItem(ItemDefinition Item, byte? Level, double? Chance)
{
    /// <summary>
    /// Gets the name of the item.
    /// </summary>
    public string Name => $"{this.Item.GetNameForLevel(this.Level ?? 0)}";
}
