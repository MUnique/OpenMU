// <copyright file="ItemPricePreviewCalculation.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.ItemPrices;

using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;

/// <summary>
/// Calculates the prices which the server charges and pays for an item, with the same calculator as the game logic.
/// </summary>
public static class ItemPricePreviewCalculation
{
    /// <summary>
    /// The highest item level which the game logic supports. An item definition can be configured with a higher one,
    /// but the durability of such an item isn't defined.
    /// </summary>
    private const byte HighestSupportedLevel = 15;

    /// <summary>
    /// Determines whether the durability of the item is a quantity, e.g. the number of potions or arrows.
    /// </summary>
    /// <param name="item">The item definition.</param>
    /// <returns><see langword="true"/>, if the durability is a quantity.</returns>
    public static bool HasQuantity(ItemDefinition item)
        => item.Durability > 1
           && (item.ItemSlot is null || item.PriceDefinition is { QuantityScaling: not ItemPriceQuantityScaling.None });

    /// <summary>
    /// Gets the quantity which the preview starts with: one piece, if the price is the one of a piece, or otherwise a full item.
    /// </summary>
    /// <param name="item">The item definition.</param>
    /// <returns>The initial quantity.</returns>
    public static byte GetInitialQuantity(ItemDefinition item)
        => item.PriceDefinition?.QuantityScaling == ItemPriceQuantityScaling.PerPiece ? (byte)1 : item.Durability;

    /// <summary>
    /// Calculates the prices of the item without options for all of its supported levels.
    /// </summary>
    /// <param name="item">The item definition.</param>
    /// <param name="quantity">The quantity, if the item has one. See <see cref="HasQuantity"/>.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <returns>The prices per level.</returns>
    public static IReadOnlyList<ItemPricePreviewRow> Calculate(ItemDefinition item, byte quantity, GameConfiguration gameConfiguration)
    {
        var calculator = new ItemPriceCalculator(gameConfiguration);
        return Enumerable.Range(0, Math.Min(item.MaximumItemLevel, HighestSupportedLevel) + 1)
            .Select(level => CalculateRow(calculator, item, (byte)level, quantity))
            .ToList();
    }

    private static ItemPricePreviewRow CalculateRow(ItemPriceCalculator calculator, ItemDefinition definition, byte level, byte quantity)
    {
        var source = GetSource(definition.PriceDefinition, level);
        var item = new TemporaryItem { Definition = definition, Level = level };
        item.Durability = HasQuantity(definition) ? quantity : item.GetMaximumDurabilityOfOnePiece();
        try
        {
            return new(level, source, calculator.CalculateFinalBuyingPrice(item), calculator.CalculateSellingPrice(item, item.Durability()));
        }
        catch (InvalidOperationException)
        {
            // The formula is invalid, or its result is not a valid price.
            return new(level, source, null, null);
        }
    }

    private static ItemPriceSource GetSource(ItemPriceDefinition? priceDefinition, byte level)
    {
        if (priceDefinition?.PricePerLevel.Any(price => price.Level == level) is true)
        {
            return ItemPriceSource.FixedPrice;
        }

        return string.IsNullOrWhiteSpace(priceDefinition?.BasePriceFormula) ? ItemPriceSource.Automatic : ItemPriceSource.Formula;
    }
}
