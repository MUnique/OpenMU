// <copyright file="JewelAmount.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

/// <summary>The number of pieces of a jewel in all inventories and vaults.</summary>
/// <param name="Group">The group of the jewel.</param>
/// <param name="Number">The number of the jewel.</param>
/// <param name="Name">The name.</param>
/// <param name="Pieces">The number of pieces, including the ones in packed jewels.</param>
public sealed record JewelAmount(byte Group, short Number, string Name, long Pieces);
