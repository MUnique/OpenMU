// <copyright file="InventoryStorageExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.Persistence;

/// <summary>
/// Extensions for inventory storages.
/// </summary>
internal static class InventoryStorageExtensions
{
    /// <summary>
    /// Gives the zen of a trade window back to the inventory.
    /// </summary>
    /// <param name="inventory">The inventory storage.</param>
    /// <param name="tradingMoney">The zen which was in the trade window.</param>
    /// <remarks>
    /// The zen of the trade window was taken from the inventory before, so it's given back even if it
    /// exceeds the configured maximum. The sum is calculated as long, so that it can't wrap to a negative value.
    /// </remarks>
    internal static void ReturnTradedZen(this IInventoryStorage inventory, int tradingMoney)
    {
        inventory.ItemStorage.Money = (int)Math.Min((long)inventory.ItemStorage.Money + Math.Max(tradingMoney, 0), int.MaxValue);
    }
}
