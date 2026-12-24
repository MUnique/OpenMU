// <copyright file="DropChances.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Drops;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// The chances of everything which can drop per kill, opened box or given reward.
/// </summary>
/// <param name="Guaranteed">The groups which are always selected.</param>
/// <param name="Random">The groups of which one is selected per roll.</param>
/// <param name="NothingPerRoll">The chance that a roll selects none of the <paramref name="Random"/> groups.</param>
/// <param name="Ignored">The groups with a chance of 100 % which never drop, because the previous ones use up all rolls.</param>
public sealed record DropChances(IReadOnlyList<DropGroupChance> Guaranteed, IReadOnlyList<DropGroupChance> Random, double NothingPerRoll, IReadOnlyList<DropGroupChance> Ignored)
{
    /// <summary>
    /// Gets all groups which can drop something.
    /// </summary>
    public IEnumerable<DropGroupChance> Groups => this.Guaranteed.Concat(this.Random);

    /// <summary>
    /// Gets the items which can drop.
    /// </summary>
    public IEnumerable<ItemDefinition> Items => this.Groups.Where(group => group.Chance > 0).SelectMany(group => group.Items).Distinct();

    /// <summary>
    /// Gets the chance that at least one of the item drops.
    /// </summary>
    /// <param name="item">The item definition.</param>
    /// <returns>The chance, from 0 to 1.</returns>
    public double GetItemChance(ItemDefinition item)
    {
        var missed = this.Guaranteed.Aggregate(1.0, (current, group) => current * (1.0 - group.GetItemChancePerRoll(item)));
        if (this.Random.Count > 0)
        {
            var chancePerRoll = this.Random.Sum(group => group.GetItemChancePerRoll(item));
            missed *= Math.Pow(Math.Max(0, 1.0 - chancePerRoll), this.Random[0].Rolls);
        }

        return ToChance(missed);
    }

    /// <summary>
    /// Gets the chance of something which can be missed. As long as it can be missed, it's never rounded to 1.
    /// </summary>
    /// <param name="missed">The chance to miss it.</param>
    /// <returns>The chance, from 0 to 1.</returns>
    internal static double ToChance(double missed) => missed > 0 ? Math.Min(1.0 - missed, Math.BitDecrement(1.0)) : 1.0;
}
