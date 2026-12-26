// <copyright file="HeldItem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>An item of a player.</summary>
/// <param name="Id">The identifier of the item.</param>
/// <param name="Description">The name and options.</param>
/// <param name="LoginName">The login name of the account.</param>
/// <param name="CharacterName">The name of the character; <c>null</c>, if the item is in the vault.</param>
/// <param name="Place">The place.</param>
/// <param name="Slot">The slot in the inventory or vault.</param>
/// <param name="Pieces">The number of pieces of a stackable item; otherwise, <c>null</c>.</param>
public sealed record HeldItem(Guid Id, ItemDescription Description, string LoginName, string? CharacterName, ItemPlace Place, byte Slot, int? Pieces);
