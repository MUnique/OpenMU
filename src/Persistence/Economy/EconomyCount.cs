// <copyright file="EconomyCount.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>The money and items of all players at one time.</summary>
/// <param name="InventoryZen">The money in the inventories.</param>
/// <param name="VaultZen">The money in the vaults.</param>
/// <param name="Accounts">The number of counted accounts.</param>
/// <param name="Characters">The number of counted characters.</param>
/// <param name="Items">The amounts of the requested items.</param>
/// <param name="Unreadable">The items which couldn't be counted.</param>
public sealed record EconomyCount(long InventoryZen, long VaultZen, int Accounts, int Characters, IReadOnlyList<ItemAmount> Items, UnreadableItems Unreadable);
