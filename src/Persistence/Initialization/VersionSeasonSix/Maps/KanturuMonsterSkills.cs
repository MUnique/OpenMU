// <copyright file="KanturuMonsterSkills.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The special skills of the monsters of the Kanturu maps and the Kanturu event.
/// </summary>
/// <remarks>
/// The numbers of the skills are the ones which the game client knows for the monster.
/// Skill 20 of Nightmare isn't included, because the client shows a summoning for it, but the event
/// summons the monsters by the health of Nightmare, independent of its attacks.
/// </remarks>
internal static class KanturuMonsterSkills
{
    /// <summary>
    /// The chance of each skill of Nightmare. It has more skills than the other monsters,
    /// so the chance is lower to keep some normal attacks.
    /// </summary>
    private const int NightmareChancePercent = 20;

    private static readonly (short MonsterNumber, short SkillNumber)[] Skills =
    [
        (355, 14), // Kentauros
        (358, 15), // Persona
        (359, 16), // Twin Tale
        (360, 17), // Dreadfear
        (362, 23), // Maya (Hand Left)
        (362, 24), // Maya (Hand Left)
        (363, 23), // Maya (Hand Right)
        (363, 24), // Maya (Hand Right)
        (553, 70), // Berserker Warrior
        (554, 14), // Kentauros Warrior
        (556, 71), // Genocider Warrior
    ];

    private static readonly (short MonsterNumber, short SkillNumber)[] NightmareSkills =
    [
        (361, 18),
        (361, 19),
        (361, 21),
    ];

    /// <summary>
    /// Adds the skills to the monsters which exist already. Monsters which already have skills are left unchanged.
    /// So it can be called by each of the maps, after it created its monsters.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Apply(IContext context, GameConfiguration gameConfiguration)
    {
        gameConfiguration.AddMonsterSkills(context, Skills);
        gameConfiguration.AddMonsterSkills(context, NightmareSkills, NightmareChancePercent);
    }
}
