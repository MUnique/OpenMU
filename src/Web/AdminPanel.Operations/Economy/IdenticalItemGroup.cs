// <copyright file="IdenticalItemGroup.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

/// <summary>Rare items of different owners with identical options.</summary>
/// <param name="Items">The items; not more than 20.</param>
/// <param name="Total">The number of all items of the group.</param>
public sealed record IdenticalItemGroup(IReadOnlyList<HeldItem> Items, int Total);
