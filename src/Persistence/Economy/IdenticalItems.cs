// <copyright file="IdenticalItems.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>Items of different owners which have identical options.</summary>
/// <param name="Items">The items, at most <see cref="IEconomyRepository.MaximumItemsPerGroup"/>.</param>
/// <param name="Total">The number of all items of the group.</param>
public sealed record IdenticalItems(IReadOnlyList<StoredItem> Items, int Total);
