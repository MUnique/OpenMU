// <copyright file="SecondClassQualification.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.CharacterClasses;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Makes the items and skills of a first character class usable by its second class.
/// </summary>
/// <remarks>
/// The item and skill initializers of version 0.75 and 0.95d qualify just the first classes, because they were
/// written before these versions had second classes. In the game, a second class can use everything its first class can use.
/// </remarks>
internal static class SecondClassQualification
{
    /// <summary>
    /// Adds the next generation class of each qualified character class to the items and skills of the configuration.
    /// Character classes which are already qualified stay as they are.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Apply(GameConfiguration gameConfiguration)
    {
        var evolutions = gameConfiguration.CharacterClasses
            .Where(c => c.NextGenerationClass is not null)
            .ToDictionary(c => c, c => c.NextGenerationClass!);
        if (evolutions.Count == 0)
        {
            return;
        }

        foreach (var item in gameConfiguration.Items)
        {
            AddEvolutions(item.QualifiedCharacters, evolutions);
        }

        foreach (var skill in gameConfiguration.Skills)
        {
            AddEvolutions(skill.QualifiedCharacters, evolutions);
        }
    }

    private static void AddEvolutions(ICollection<CharacterClass> qualifiedCharacters, IReadOnlyDictionary<CharacterClass, CharacterClass> evolutions)
    {
        foreach (var characterClass in qualifiedCharacters.ToList())
        {
            if (evolutions.TryGetValue(characterClass, out var nextClass)
                && !qualifiedCharacters.Contains(nextClass))
            {
                qualifiedCharacters.Add(nextClass);
            }
        }
    }
}
