// <copyright file="AidaMonsterSkills.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The special skills of the monsters of Aida.
/// </summary>
/// <remarks>
/// The numbers of the skills are the ones which the game client knows for the monster.
/// </remarks>
internal static class AidaMonsterSkills
{
    private static readonly (short MonsterNumber, short SkillNumber)[] Skills =
    [
        (309, 2), // Hell Maine, storms
        (309, 3), // Hell Maine, laser
        (551, 68), // Bloody Golem
        (552, 69), // Bloody Witch Queen
    ];

    /// <summary>
    /// Adds the skills to the monsters. Monsters which already have skills are left unchanged.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Apply(IContext context, GameConfiguration gameConfiguration) => gameConfiguration.AddMonsterSkills(context, Skills);
}
