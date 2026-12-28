// <copyright file="MonsterSkillExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Extensions to add the special skills to the monsters of a <see cref="GameConfiguration"/>.
/// </summary>
internal static class MonsterSkillExtensions
{
    /// <summary>
    /// The default chance of a skill. How often the skills are used in the original game is unknown,
    /// so it's the same default chance as the one of the stab of the iron knight.
    /// </summary>
    private const int DefaultChancePercent = 30;

    /// <summary>
    /// Adds the skills to the monsters. Monsters which already have skills are left unchanged.
    /// </summary>
    /// <remarks>
    /// What the skills do in the original game is unknown, so they hit the target with the damage of a normal attack.
    /// </remarks>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="context">The context.</param>
    /// <param name="skills">The numbers of the monsters and their skills.</param>
    /// <param name="chancePercent">The chance of each skill in percent.</param>
    public static void AddMonsterSkills(this GameConfiguration gameConfiguration, IContext context, IEnumerable<(short MonsterNumber, short SkillNumber)> skills, int chancePercent = DefaultChancePercent)
    {
        foreach (var monsterSkills in skills.GroupBy(s => s.MonsterNumber, s => s.SkillNumber))
        {
            if (gameConfiguration.Monsters.FirstOrDefault(m => m.Number == monsterSkills.Key) is not { Skills.Count: 0 } monster)
            {
                continue;
            }

            foreach (var skillNumber in monsterSkills)
            {
                var skill = context.CreateNew<MonsterSkill>();
                skill.SetGuid(monster.Number, skillNumber);
                skill.Number = skillNumber;
                skill.ChancePercent = chancePercent;
                monster.Skills.Add(skill);
            }
        }
    }
}
