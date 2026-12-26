// <copyright file="EconomySample.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>The money and jewels of all players on one day.</summary>
public sealed class EconomySample
{
    /// <summary>Gets or sets the day (UTC), of which there is only one sample.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Gets or sets the UTC time when it was counted.</summary>
    public DateTime CountedAt { get; set; }

    /// <summary>Gets or sets the money in the inventories.</summary>
    public long InventoryZen { get; set; }

    /// <summary>Gets or sets the money in the vaults.</summary>
    public long VaultZen { get; set; }

    /// <summary>Gets or sets the number of pieces of each jewel as JSON object, by the group and number of the item, e.g. <c>14-13</c>.</summary>
    public string JewelsJson { get; set; } = "{}";
}
