// <copyright file="EconomyTrendPoint.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

/// <summary>The money and jewels of all players on a day.</summary>
/// <param name="Date">The day (UTC).</param>
/// <param name="InventoryZen">The money in the inventories.</param>
/// <param name="VaultZen">The money in the vaults.</param>
/// <param name="Jewels">The number of pieces of each jewel, by the group and number of the item, e.g. <c>14-13</c>.</param>
public sealed record EconomyTrendPoint(DateOnly Date, long InventoryZen, long VaultZen, IReadOnlyDictionary<string, long> Jewels);
