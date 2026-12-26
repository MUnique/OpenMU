// <copyright file="RecipeEntry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>A crafting recipe.</summary>
/// <param name="Id">The identifier of its settings.</param>
/// <param name="Name">The name.</param>
/// <param name="Npc">The name of the NPC.</param>
/// <param name="RequiredItems">The descriptions of the required items.</param>
/// <param name="ResultItems">The descriptions of the possible results.</param>
/// <param name="Money">The base price in Zen.</param>
/// <param name="MoneyPerSuccessPercentage">The price in Zen which is added for each percent of the final success rate.</param>
/// <param name="SuccessPercent">The base success rate.</param>
/// <param name="MaximumSuccessPercent">The highest possible success rate; 0, if it's not limited.</param>
/// <param name="IsRateByPrice">Whether the success rate is determined by the price of the items instead of <paramref name="SuccessPercent"/>.</param>
public sealed record RecipeEntry(Guid Id, string Name, string Npc, IReadOnlyList<string> RequiredItems, IReadOnlyList<string> ResultItems, int Money, int MoneyPerSuccessPercentage, byte SuccessPercent, byte MaximumSuccessPercent, bool IsRateByPrice)
{
    /// <summary>
    /// Gets the success rate without additional items.
    /// </summary>
    public byte BaseRate => this.MaximumSuccessPercent > 0 ? Math.Min(this.MaximumSuccessPercent, this.SuccessPercent) : this.SuccessPercent;
}
