// <copyright file="RaklionMonsterSkills.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The special skills of the monsters of Raklion.
/// </summary>
/// <remarks>
/// The numbers of the skills are the ones for which the game client shows the second attack animation of the monster.
/// The iron knight itself isn't included, because it uses its stab through its own intelligence.
/// </remarks>
internal static class RaklionMonsterSkills
{
    private static readonly (short MonsterNumber, short SkillNumber)[] Skills =
    [
        (454, 29), // Ice Walker
        (455, 30), // Giant Mammoth
        (456, 31), // Ice Giant
        (457, 32), // Coolutin
        (562, 75), // Dark Mammoth
        (563, 76), // Dark Giant
        (564, 32), // Dark Coolutin
        (565, 77), // Dark Iron Knight
    ];

    /// <summary>
    /// Adds the skills to the monsters. Monsters which already have skills are left unchanged.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Apply(IContext context, GameConfiguration gameConfiguration) => gameConfiguration.AddMonsterSkills(context, Skills);
}
