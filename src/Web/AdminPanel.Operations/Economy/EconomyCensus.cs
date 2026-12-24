// <copyright file="EconomyCensus.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using MUnique.OpenMU.Persistence.Economy;

/// <summary>The money and jewels of all players.</summary>
/// <param name="CountedAt">The UTC time when it was counted.</param>
/// <param name="InventoryZen">The money in the inventories.</param>
/// <param name="VaultZen">The money in the vaults.</param>
/// <param name="Accounts">The number of counted accounts.</param>
/// <param name="Characters">The number of counted characters.</param>
/// <param name="Jewels">The jewels.</param>
/// <param name="Unreadable">The items which couldn't be counted.</param>
public sealed record EconomyCensus(DateTime CountedAt, long InventoryZen, long VaultZen, int Accounts, int Characters, IReadOnlyList<JewelAmount> Jewels, UnreadableItems Unreadable);
