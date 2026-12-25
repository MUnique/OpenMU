// <copyright file="DuplicateReport.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using MUnique.OpenMU.Persistence.Economy;

/// <summary>The items which could have been duplicated.</summary>
/// <param name="ScannedAt">The UTC time of the scan.</param>
/// <param name="InSeveralPlaces">The items which are in more than one place, once for each place.</param>
/// <param name="InSeveralPlacesTotal">The number of all items which are in more than one place. Only the first ones are contained.</param>
/// <param name="Identical">The groups of identical rare items, starting with the ones with the most options.</param>
/// <param name="IdenticalTotal">The number of all groups of identical rare items.</param>
/// <param name="Unreadable">The items which couldn't be compared.</param>
public sealed record DuplicateReport(DateTime ScannedAt, IReadOnlyList<HeldItem> InSeveralPlaces, int InSeveralPlacesTotal, IReadOnlyList<IdenticalItemGroup> Identical, int IdenticalTotal, UnreadableItems Unreadable);
