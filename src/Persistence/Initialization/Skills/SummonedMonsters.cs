// <copyright file="SummonedMonsters.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Skills;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Assigns the monsters to the skills which summon them.
/// </summary>
internal static class SummonedMonsters
{
    private static readonly IReadOnlyDictionary<SkillNumber, short> MonsterNumbers = new Dictionary<SkillNumber, short>
    {
        { SkillNumber.SummonGoblin, 26 },
        { SkillNumber.SummonStoneGolem, 32 },
        { SkillNumber.SummonAssassin, 21 },
        { SkillNumber.SummonEliteYeti, 20 },
        { SkillNumber.SummonDarkKnight, 10 },
        { SkillNumber.SummonBali, 150 },
        { SkillNumber.SummonSoldier, 151 },
    };

    /// <summary>
    /// Sets the <see cref="Skill.SummonedMonster"/> of the skills which don't have one yet.
    /// The monsters have to be created before.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Apply(GameConfiguration gameConfiguration)
    {
        foreach (var skill in gameConfiguration.Skills.Where(s => s.SummonedMonster is null))
        {
            if (MonsterNumbers.TryGetValue((SkillNumber)skill.Number, out var monsterNumber))
            {
                skill.SummonedMonster = gameConfiguration.Monsters.FirstOrDefault(m => m.Number == monsterNumber);
            }
        }
    }
}
