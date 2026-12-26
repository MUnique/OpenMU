// <copyright file="MasterSkillExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Collections.Concurrent;
using org.mariuszgromada.math.mxparser;

/// <summary>
/// Extension methods regarding master skills.
/// </summary>
public static class MasterSkillExtensions
{
    private const string FormulaManaRateIncrease = "(2 + (((((((level - 30) ^ 3) + 25000) / 499) / 6)))) * 1.5";

    private static readonly ConcurrentDictionary<(string Formula, int MaximumLevel), float[]> ValueResultCache = new();

    /// <summary>
    /// Gets the level which a master skill needs, so that the skills which depend on it can be learned.
    /// </summary>
    public static int MinimumLevelOfRequiredSkill => 10;

    /// <summary>
    /// Calculates the effective value of the specified skill, depending on its formula and level.
    /// </summary>
    /// <param name="skillEntry">The skill entry of the master skill.</param>
    /// <returns>The value of the specified skill, depending on its formula and level.</returns>
    public static float CalculateValue(this SkillEntry skillEntry) => skillEntry.Skill?.MasterDefinition?.CalculateValue(skillEntry.Level) ?? 0;

    /// <summary>
    /// Calculates the display value of the specified skill, depending on its formula and level.
    /// </summary>
    /// <param name="skillEntry">The skill entry of the master skill.</param>
    /// <returns>The value of the specified skill, depending on its formula and level.</returns>
    public static float CalculateDisplayValue(this SkillEntry skillEntry) => skillEntry.Skill?.MasterDefinition?.CalculateDisplayValue(skillEntry.Level) ?? 0;

    /// <summary>
    /// Calculates the next display value of the specified skill, depending on its formula and level.
    /// </summary>
    /// <param name="skillEntry">The skill entry of the master skill.</param>
    /// <returns>The value of the specified skill, depending on its formula and level.</returns>
    public static float CalculateNextDisplayValue(this SkillEntry skillEntry)
    {
        var level = Math.Min(skillEntry.Level + 1, skillEntry.Skill?.MasterDefinition?.MaximumLevel ?? 0);
        return skillEntry.Skill?.MasterDefinition.CalculateDisplayValue(level) ?? 0;
    }

    /// <summary>
    /// Gets the base <see cref="Skill"/> of a <see cref="SkillEntry"/>.
    /// </summary>
    /// <param name="skillEntry">The <see cref="SkillEntry"/>.</param>
    /// <returns>The base <see cref="Skill"/>.</returns>
    public static Skill GetBaseSkill(this SkillEntry skillEntry)
    {
        return skillEntry.Skill!.GetBaseSkill();
    }

    /// <summary>
    /// Gets the base <see cref="Skill"/> of a <see cref="Skill"/>.
    /// </summary>
    /// <param name="skill">The <see cref="Skill"/>.</param>
    /// <returns>The base <see cref="Skill"/>.</returns>
    public static Skill GetBaseSkill(this Skill skill)
    {
        while (skill.MasterDefinition?.ReplacedSkill is { } replacedSkill)
        {
            skill = replacedSkill;
        }

        return skill;
    }

    /// <summary>
    /// Gets the skill's own data of a kind, or else the one of the nearest skill it replaces which has it:
    /// a master skill behaves like the skill it replaces until it has data of that kind itself.
    /// Explosions and rage attacks follow this rule.
    /// </summary>
    /// <typeparam name="T">The type of the data.</typeparam>
    /// <param name="skill">The skill.</param>
    /// <param name="select">Selects the data of a skill, or <c>null</c> if it has none.</param>
    /// <returns>The data, or <c>null</c> if no skill of the chain has it.</returns>
    public static T? OwnOrBase<T>(this Skill skill, Func<Skill, T?> select)
        where T : class
    {
        return select(skill) ?? skill.GetBaseSkills().Select(select).FirstOrDefault(data => data is not null);
    }

    /// <summary>
    /// Determines whether the skill is available in the game: it's active (<see cref="Skill.IsActive"/>),
    /// and so are the skills which it replaces.
    /// </summary>
    /// <param name="skill">The <see cref="Skill"/>.</param>
    /// <returns><c>true</c>, if the skill is available; Otherwise, <c>false</c>.</returns>
    public static bool IsAvailable(this Skill skill)
    {
        return skill.IsActive && skill.GetBaseSkills().All(baseSkill => baseSkill.IsActive);
    }

    /// <summary>
    /// Determines whether the character learned a skill of the previous rank of the same tree,
    /// at the level which is required to learn the skills of the next one.
    /// </summary>
    /// <param name="definition">The definition of the skill which should be learned.</param>
    /// <param name="learnedSkills">The learned skills of the character.</param>
    /// <returns><c>true</c>, if the requirement is fulfilled; Otherwise, <c>false</c>.</returns>
    public static bool HasRequiredRank(this MasterSkillDefinition definition, IEnumerable<SkillEntry> learnedSkills)
    {
        return definition.Rank <= 1
               || learnedSkills.Any(l => l.Skill?.MasterDefinition?.Root is { } root
                                         && l.Skill.IsAvailable()
                                         && root.Equals(definition.Root)
                                         && l.Skill.MasterDefinition.Rank == definition.Rank - 1
                                         && l.Level >= MinimumLevelOfRequiredSkill);
    }

    /// <summary>
    /// Determines whether the character has the skills which are required to learn a master skill.
    /// </summary>
    /// <param name="definition">The definition of the skill which should be learned.</param>
    /// <param name="characterClass">The class of the character.</param>
    /// <param name="learnedSkills">The learned skills of the character.</param>
    /// <param name="hasBaseSkill">The function which determines if the character has a skill which isn't a master skill.</param>
    /// <returns><c>true</c>, if the requirement is fulfilled; Otherwise, <c>false</c>.</returns>
    public static bool HasRequiredSkills(this MasterSkillDefinition definition, CharacterClass characterClass, IEnumerable<SkillEntry> learnedSkills, Func<Skill, bool> hasBaseSkill)
    {
        // A required skill which the character class can't learn would block the skill forever.
        return definition.RequiredMasterSkills is not { } requiredSkills
               || requiredSkills.Where(s => s.QualifiedCharacters.Contains(characterClass)).All(s =>
                   learnedSkills.Any(learned => learned.Skill == s && s.IsAvailable() && learned.Level >= MinimumLevelOfRequiredSkill)
                   || (s.MasterDefinition is null && hasBaseSkill(s)));
    }

    /// <summary>
    /// Gets the base <see cref="Skill"/>s of a <see cref="Skill"/>.
    /// </summary>
    /// <param name="skill">The <see cref="Skill"/>.</param>
    /// <param name="onlyMasterSkills">If set to <c>true</c>, only master skills are returned.</param>
    /// <returns>The base <see cref="Skill"/>.</returns>
    public static IEnumerable<Skill> GetBaseSkills(this Skill skill, bool onlyMasterSkills = false)
    {
        while (skill.MasterDefinition?.ReplacedSkill is { } replacedSkill)
        {
            if (onlyMasterSkills && replacedSkill.MasterDefinition is null)
            {
                yield break;
            }
            else
            {
                skill = replacedSkill;
                yield return skill;
            }
        }
    }

    /// <summary>
    /// Calculates the mana increase rate for a master skill of the specified level.
    /// </summary>
    /// <param name="level">The skill level.</param>
    /// <returns>The value which to multiply the skill's base mana value by.</returns>
    public static float CalculateManaRateValue(int level) => FormulaManaRateIncrease.GetValue(level, 20) / 100;

    private static float CalculateValue(this MasterSkillDefinition? skillDefinition, int level) => skillDefinition?.ValueFormula.GetValue(level, skillDefinition.MaximumLevel) ?? 0;

    private static float CalculateDisplayValue(this MasterSkillDefinition? skillDefinition, int level) => skillDefinition?.DisplayValueFormula.GetValue(level, skillDefinition.MaximumLevel) ?? 0;

    private static float GetValue(this string formula, int level, int maximumLevel)
    {
        if (level <= 0 || level > maximumLevel)
        {
            return 0f;
        }

        var results = ValueResultCache.GetOrAdd((formula, maximumLevel), static key => CalculateValues(key.Formula, key.MaximumLevel));
        return results[level - 1];
    }

    private static float[] CalculateValues(string formula, int maximumLevel)
    {
        var results = new float[maximumLevel];
        var argument = new Argument("level", 0);
        var expression = new Expression(formula);
        expression.addArguments(argument);
        for (int i = 0; i < maximumLevel; i++)
        {
            argument.setArgumentValue(i + 1);
            results[i] = (float)expression.calculate();
        }

        return results;
    }
}