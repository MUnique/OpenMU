// <copyright file="SocketSpecification.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>A seed sphere which is mounted in a socket of an item.</summary>
/// <param name="Element">The number of the element, e.g. 0 for fire.</param>
/// <param name="Number">The number of the option of the element.</param>
/// <param name="Level">The level of the seed sphere.</param>
public sealed record SocketSpecification(byte Element, byte Number, byte Level = 1);
