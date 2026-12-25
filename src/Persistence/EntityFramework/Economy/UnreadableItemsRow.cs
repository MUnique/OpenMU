// <copyright file="UnreadableItemsRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Economy;

/// <summary>The number of items which a report can't evaluate.</summary>
internal sealed class UnreadableItemsRow
{
    /// <summary>Gets or sets the number of items without owner.</summary>
    public int WithoutOwner { get; set; }

    /// <summary>Gets or sets the number of items without definition.</summary>
    public int WithoutDefinition { get; set; }

    /// <summary>Gets or sets the number of items with a missing option.</summary>
    public int WithIncompleteOptions { get; set; }
}
