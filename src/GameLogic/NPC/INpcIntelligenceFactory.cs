// <copyright file="INpcIntelligenceFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.NPC;

/// <summary>
/// Creates the npc intelligences of an assembly by their type name, see <see cref="DataModel.Configuration.MonsterDefinition.IntelligenceTypeName"/>.
/// </summary>
/// <remarks>
/// An assembly adds its npc intelligences by a partial class which implements this interface, and whose partial method
/// is marked with the <see cref="Annotations.TypeNameFactoryAttribute"/>. A code generator implements the method and registers the class:
/// <code>
/// public sealed partial class MyNpcIntelligenceFactory : INpcIntelligenceFactory
/// {
///     [TypeNameFactory]
///     public partial INpcIntelligence? Create(string typeName, GameMap map);
/// }
/// </code>
/// </remarks>
public interface INpcIntelligenceFactory
{
    /// <summary>
    /// Creates the npc intelligence of the specified type.
    /// </summary>
    /// <param name="typeName">The full name of the type of the npc intelligence.</param>
    /// <param name="map">The map, which is passed to the constructor, if it requires it.</param>
    /// <returns>The created npc intelligence; <c>null</c>, if the type is unknown.</returns>
    INpcIntelligence? Create(string typeName, GameMap map);
}
