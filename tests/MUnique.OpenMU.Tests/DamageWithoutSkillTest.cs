// <copyright file="DamageWithoutSkillTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the effect of <see cref="Stats.AttackDamageIncreaseWithoutSkill"/>.
/// </summary>
[TestFixture]
public class DamageWithoutSkillTest
{
    private const int BaseDamage = 100_000;

    /// <summary>
    /// Tests that the damage is only increased by attacks without a skill, and only if the attribute has a value.
    /// </summary>
    /// <param name="increase">The value of the attribute.</param>
    /// <param name="useSkill">If set to <c>true</c>, a skill is used.</param>
    /// <param name="expectedFactor">The expected factor of the damage.</param>
    [TestCase(0f, false, 1.0)]
    [TestCase(1.3f, false, 1.3)]
    [TestCase(1.5f, false, 1.5)]
    [TestCase(0f, true, 2.0)]
    [TestCase(1.3f, true, 2.0)]
    public async Task DamageAsync(float increase, bool useSkill, double expectedFactor)
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);
        var attributes = attacker.Attributes!;
        attributes.AddElement(new SimpleElement(1_000_000, AggregateType.AddRaw), Stats.AttackRatePvp);
        attributes.AddElement(new SimpleElement(BaseDamage, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
        attributes.AddElement(new SimpleElement(BaseDamage, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);
        attributes.AddElement(new SimpleElement(increase, AggregateType.AddRaw), Stats.AttackDamageIncreaseWithoutSkill);

        // The damage of skills is multiplied by the skill multiplier of the character, which is 2.
        var skill = useSkill ? new SkillEntry { Skill = new BasicModel.Skill { DamageType = DataModel.Configuration.DamageType.Physical } } : null;
        var hitInfo = await attacker.CalculateDamageAsync(target, skill, false).ConfigureAwait(false);

        Assert.That((double)(hitInfo.HealthDamage + hitInfo.ShieldDamage) / BaseDamage, Is.EqualTo(expectedFactor).Within(0.001));
    }
}
