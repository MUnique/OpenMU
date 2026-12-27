// <copyright file="ExternalNpcIntelligenceFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.TypeNameFactories;

using MUnique.OpenMU.Annotations;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;

/// <summary>
/// The factory for the npc intelligences of this assembly.
/// </summary>
public sealed partial class ExternalNpcIntelligenceFactory : INpcIntelligenceFactory
{
    /// <inheritdoc />
    [TypeNameFactory]
    public partial INpcIntelligence? Create(string typeName, GameMap map);
}
