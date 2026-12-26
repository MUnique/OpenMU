// <copyright file="ItemPricePreviewRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.ItemPrices;

/// <summary>
/// The prices of an item at one item level.
/// </summary>
/// <param name="Level">The item level.</param>
/// <param name="Source">The source of the base price.</param>
/// <param name="BuyingPrice">The buying price, or <c>null</c> if it can't be calculated.</param>
/// <param name="SellingPrice">The selling price, or <c>null</c> if it can't be calculated.</param>
public sealed record ItemPricePreviewRow(int Level, ItemPriceSource Source, long? BuyingPrice, long? SellingPrice)
{
    /// <summary>
    /// Gets a value indicating whether merchants refuse to sell the item, because its price is
    /// negative or higher than the money which a player can have.
    /// </summary>
    public bool IsPurchaseRefused => this.BuyingPrice is < 0 or > int.MaxValue;
}
