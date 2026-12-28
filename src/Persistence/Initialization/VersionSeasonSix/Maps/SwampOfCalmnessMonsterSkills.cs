// <copyright file="SwampOfCalmnessMonsterSkills.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The special skills of the monsters of the Swamp of Calmness.
/// </summary>
/// <remarks>
/// The numbers of the skills are the ones which the game client knows for the monster.
/// </remarks>
internal static class SwampOfCalmnessMonsterSkills
{
    private static readonly (short MonsterNumber, short SkillNumber)[] Skills =
    [
        (557, 72), // Sapi Queen
        (558, 73), // Ice Napin
        (559, 74), // Shadow Master
    ];

    /// <summary>
    /// Adds the skills to the monsters. Monsters which already have skills are left unchanged.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Apply(IContext context, GameConfiguration gameConfiguration) => gameConfiguration.AddMonsterSkills(context, Skills);
}
