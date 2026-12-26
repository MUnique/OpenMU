// <copyright file="CharacterItemRequest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using System.ComponentModel.DataAnnotations;
using MUnique.OpenMU.Interfaces;

/// <summary>A number of equal items which are added to a character.</summary>
/// <param name="Item">The item.</param>
/// <param name="Count">The number of pieces. Stackable items are put together.</param>
public sealed record CharacterItemRequest(ItemSpecification Item, [property: Range(1, CharacterItemRequest.MaximumCount)] int Count = 1)
{
    /// <summary>The maximum number of pieces.</summary>
    internal const int MaximumCount = 255;
}
