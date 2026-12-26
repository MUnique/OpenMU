// <copyright file="EconomyAmountRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Economy;

/// <summary>The amount of the items of a definition and level.</summary>
internal sealed class EconomyAmountRow
{
    /// <summary>Gets or sets the identifier of the definition.</summary>
    public Guid DefinitionId { get; set; }

    /// <summary>Gets or sets the item level.</summary>
    public short Level { get; set; }

    /// <summary>Gets or sets the number of items.</summary>
    public long Items { get; set; }

    /// <summary>Gets or sets the sum of the durabilities.</summary>
    public double Durability { get; set; }
}
