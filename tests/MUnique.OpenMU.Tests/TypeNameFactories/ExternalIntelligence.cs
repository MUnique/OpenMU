// <copyright file="ExternalIntelligence.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.TypeNameFactories;

using MUnique.OpenMU.Annotations;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;

/// <summary>
/// An intelligence outside of the game logic assembly, which has former names.
/// </summary>
/// <param name="map">The map.</param>
[FormerTypeName("MUnique.OpenMU.GameLogic.NPC.OldIntelligence")]
[FormerTypeName("MUnique.OpenMU.GameLogic.NPC.EvenOlderIntelligence")]
public sealed class ExternalIntelligence(GameMap map) : BasicMonsterIntelligence
{
    /// <summary>
    /// Gets the map.
    /// </summary>
    public GameMap Map { get; } = map;
}
