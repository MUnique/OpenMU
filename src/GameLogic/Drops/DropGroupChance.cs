// <copyright file="DropGroupChance.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Drops;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// The chance of one drop group within the drops of a monster, a box or an event reward.
/// </summary>
/// <param name="Group">The drop group.</param>
/// <param name="Chance">The chance that the group is selected at least once per kill, opened box or given reward.</param>
/// <param name="ChancePerRoll">The chance that the group is selected in one roll.</param>
/// <param name="Rolls">The number of rolls in which the group can be selected.</param>
/// <param name="Items">The items of which one is selected with the same chance. When it's empty, the group drops money or nothing.</param>
public sealed record DropGroupChance(DropItemGroup Group, double Chance, double ChancePerRoll, int Rolls, IReadOnlyList<ItemDefinition> Items)
{
    /// <summary>
    /// Gets the chance that one roll of this group results in the item.
    /// </summary>
    /// <param name="item">The item definition.</param>
    /// <returns>The chance, from 0 to 1.</returns>
    internal double GetItemChancePerRoll(ItemDefinition item)
        => this.Items.Count == 0 ? 0 : this.ChancePerRoll * this.Items.Count(i => i.Equals(item)) / this.Items.Count;
}
