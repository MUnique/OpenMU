// <copyright file="ItemPriceSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.ItemPrices;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// The source of the base price of an item.
/// </summary>
public enum ItemPriceSource
{
    /// <summary>
    /// The automatic price of equipment, because there is no formula.
    /// </summary>
    Automatic,

    /// <summary>
    /// The <see cref="ItemPriceDefinition.BasePriceFormula"/>.
    /// </summary>
    Formula,

    /// <summary>
    /// The fixed price of the level in <see cref="ItemPriceDefinition.PricePerLevel"/>.
    /// </summary>
    FixedPrice,
}
