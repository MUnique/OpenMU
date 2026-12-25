// <copyright file="ItemHolders.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

/// <summary>A page of the items of a definition which the players have.</summary>
/// <param name="ItemName">The name of the item.</param>
/// <param name="Items">The items of the page.</param>
/// <param name="Total">The number of all matching items.</param>
/// <param name="Pieces">The number of pieces of all matching items, if the item is stackable; otherwise, <c>null</c>.</param>
public sealed record ItemHolders(string ItemName, IReadOnlyList<HeldItem> Items, int Total, long? Pieces);
