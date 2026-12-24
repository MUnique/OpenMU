// <copyright file="AncientSetPiece.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>A piece of an ancient set and where a character has it.</summary>
/// <param name="Group">The item group.</param>
/// <param name="Number">The item number.</param>
/// <param name="AncientSet">The discriminator of the set for this item.</param>
/// <param name="Name">The name of the item.</param>
/// <param name="Equipped">The number of equipped copies.</param>
/// <param name="InInventory">The number of copies in the inventory.</param>
/// <param name="InVault">The number of copies in the vault of the account.</param>
public sealed record AncientSetPiece(byte Group, short Number, byte AncientSet, string Name, int Equipped, int InInventory, int InVault);
