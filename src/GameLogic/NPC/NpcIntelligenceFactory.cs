// <copyright file="NpcIntelligenceFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.NPC;

using MUnique.OpenMU.Annotations;

/// <summary>
/// Creates the npc intelligences by their type name, see <see cref="DataModel.Configuration.MonsterDefinition.IntelligenceTypeName"/>.
/// </summary>
internal static partial class NpcIntelligenceFactory
{
    /// <summary>
    /// Creates the npc intelligence of the specified type, which is searched in this assembly first,
    /// and then in the assemblies which registered an <see cref="INpcIntelligenceFactory"/>.
    /// </summary>
    /// <param name="typeName">The full name of the type of the npc intelligence.</param>
    /// <param name="map">The map, which is passed to the constructor, if it requires it.</param>
    /// <param name="logger">The logger for faulty factories of other assemblies.</param>
    /// <returns>The created npc intelligence; <c>null</c>, if the type is unknown.</returns>
    public static INpcIntelligence? Create(string typeName, GameMap map, ILogger? logger = null)
    {
        return CreateOfThisAssembly(typeName, map)
               ?? TypeNameFactoryRegistry.GetFactories<INpcIntelligenceFactory>(logger)
                   .Select(factory => factory.Create(typeName, map))
                   .FirstOrDefault(created => created is not null);
    }

    /// <summary>
    /// Creates the npc intelligence of the specified type of this assembly, which is implemented by a code generator.
    /// </summary>
    /// <param name="typeName">The full name of the type of the intelligence.</param>
    /// <param name="map">The map, which is passed to the constructor, if it requires it.</param>
    /// <returns>The created intelligence; <c>null</c>, if the type is unknown.</returns>
    [TypeNameFactory]
    private static partial INpcIntelligence? CreateOfThisAssembly(string typeName, GameMap map);
}
