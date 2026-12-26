// <copyright file="StoredItemPage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>A page of the stored items.</summary>
/// <param name="Items">The items of the page.</param>
/// <param name="Total">The number of all matching items.</param>
/// <param name="Pieces">The sum of the durabilities of all matching items, which is the number of pieces of stackable items.</param>
public sealed record StoredItemPage(IReadOnlyList<StoredItem> Items, int Total, double Pieces);
