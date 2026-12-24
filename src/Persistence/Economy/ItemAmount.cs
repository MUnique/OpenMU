// <copyright file="ItemAmount.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>The amount of items of a definition and level in all inventories and vaults.</summary>
/// <param name="DefinitionId">The identifier of the item definition.</param>
/// <param name="Level">The item level.</param>
/// <param name="Items">The number of items.</param>
/// <param name="Durability">The sum of the durabilities, which is the number of pieces of stackable items.</param>
public sealed record ItemAmount(Guid DefinitionId, byte Level, long Items, double Durability);
