// <copyright file="TestCharacterState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

/// <summary>
/// The state of a character when it enters the game, as far as the packets of all client versions contain it.
/// </summary>
/// <param name="MapId">The number of the map.</param>
/// <param name="X">The x-coordinate.</param>
/// <param name="Y">The y-coordinate.</param>
/// <param name="Strength">The strength.</param>
/// <param name="Money">The money.</param>
internal sealed record TestCharacterState(ushort MapId, byte X, byte Y, ushort Strength, uint Money);
