// <copyright file="SkillDamageBonusTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests how <see cref="Stats.SkillDamageBonus"/> is added to the damage of an attack.
/// </summary>
[TestFixture]
public class SkillDamageBonusTests
{
    private const int Bonus = 10_000;

    /// <summary>
    /// Verifies that the bonus is added once to the damage of a skill, unless it's a fenrir skill.
    /// </summary>
    /// <param name="curseDamage">The curse base damage, which is greater than 0 for summoners.</param>
    /// <param name="damageType">The damage type of the skill.</param>
    /// <param name="expectedBonuses">The expected number of added bonuses.</param>
    [TestCase(0, DamageType.Physical, 1)]
    [TestCase(0, DamageType.Fenrir, 0)]
    [TestCase(10, DamageType.Curse, 1)]
    [TestCase(10, DamageType.Fenrir, 0)]
    public async Task BonusOfSkillAsync(int curseDamage, DamageType damageType, int expectedBonuses)
    {
        var skill = new Mock<Skill>();
        skill.SetupAllProperties();
        skill.Setup(s => s.AttributeRelationships).Returns(new List<AttributeRelationship>());
        skill.Setup(s => s.Requirements).Returns(new List<AttributeRequirement>());
        skill.Setup(s => s.ConsumeRequirements).Returns(new List<AttributeRequirement>());
        skill.Object.DamageType = damageType;

        var damage = await GetDamageAsync(curseDamage, new SkillEntry { Skill = skill.Object }).ConfigureAwait(false);

        // The damage of skills is multiplied by the skill multiplier of the character, which is 2.
        Assert.That(damage / (2 * Bonus), Is.EqualTo(expectedBonuses));
    }

    /// <summary>
    /// Verifies that the bonus isn't added to the damage of an attack without a skill.
    /// </summary>
    /// <param name="curseDamage">The curse base damage, which is greater than 0 for summoners.</param>
    [TestCase(0)]
    [TestCase(10)]
    public async Task NoBonusWithoutSkillAsync(int curseDamage)
    {
        var damage = await GetDamageAsync(curseDamage, null).ConfigureAwait(false);

        Assert.That(damage, Is.LessThan(Bonus));
    }

    private static async ValueTask<long> GetDamageAsync(int curseDamage, SkillEntry? skill)
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);
        var attributes = attacker.Attributes!;
        attributes.AddElement(new SimpleElement(100, AggregateType.AddRaw), Stats.AttackRatePvp);
        attributes.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.CurseAttackDamageIncrease);
        attributes.AddElement(new SimpleElement(Bonus, AggregateType.AddRaw), Stats.SkillDamageBonus);
        attributes.AddElement(new SimpleElement(curseDamage, AggregateType.AddRaw), Stats.MinimumCurseBaseDmg);
        attributes.AddElement(new SimpleElement(curseDamage, AggregateType.AddRaw), Stats.MaximumCurseBaseDmg);

        var hitInfo = await attacker.CalculateDamageAsync(target, skill, false).ConfigureAwait(false);
        return (long)hitInfo.HealthDamage + hitInfo.ShieldDamage;
    }
}
