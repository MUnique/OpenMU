// <copyright file="EconomyTotalsRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Economy;

/// <summary>The money of all players.</summary>
internal sealed class EconomyTotalsRow
{
    /// <summary>Gets or sets the money in the inventories.</summary>
    public long InventoryZen { get; set; }

    /// <summary>Gets or sets the money in the vaults.</summary>
    public long VaultZen { get; set; }

    /// <summary>Gets or sets the number of accounts.</summary>
    public int Accounts { get; set; }

    /// <summary>Gets or sets the number of characters.</summary>
    public int Characters { get; set; }
}
