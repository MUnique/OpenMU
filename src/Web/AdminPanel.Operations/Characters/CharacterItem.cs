// <copyright file="CharacterItem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using MUnique.OpenMU.Interfaces;

/// <summary>An item of a character or the vault of its account.</summary>
/// <param name="ItemId">The identifier of the item.</param>
/// <param name="DefinitionId">The identifier of the item definition.</param>
/// <param name="Slot">The slot in the storage.</param>
/// <param name="IsEquipped">Whether the item is equipped.</param>
/// <param name="IsInVault">Whether the item is in the vault of the account.</param>
/// <param name="Description">The item and its options.</param>
/// <param name="Specification">The options which can be changed.</param>
/// <param name="KeptOptions">The other options, which stay when the item is changed.</param>
public sealed record CharacterItem(Guid ItemId, Guid DefinitionId, byte Slot, bool IsEquipped, bool IsInVault, ItemDescription Description, ItemSpecification Specification, IReadOnlyList<string> KeptOptions);
