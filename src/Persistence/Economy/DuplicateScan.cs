// <copyright file="DuplicateScan.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>The result of a search for duplicated items.</summary>
/// <param name="InSeveralPlaces">The items which are in more than one place, once for each place.</param>
/// <param name="InSeveralPlacesTotal">The number of all items which are in more than one place.</param>
/// <param name="Identical">The groups of identical rare items, starting with the ones with the most options.</param>
/// <param name="IdenticalTotal">The number of all groups of identical rare items.</param>
/// <param name="Unreadable">The items which couldn't be compared.</param>
public sealed record DuplicateScan(IReadOnlyList<StoredItem> InSeveralPlaces, int InSeveralPlacesTotal, IReadOnlyList<IdenticalItems> Identical, int IdenticalTotal, UnreadableItems Unreadable);
