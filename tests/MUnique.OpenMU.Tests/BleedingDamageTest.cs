// <copyright file="BleedingDamageTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the damage of the <see cref="BleedingMagicEffect"/>.
/// </summary>
[TestFixture]
public class BleedingDamageTest
{
    /// <summary>
    /// Tests that the damage per second is the configured share of the damage of the hit, whatever number the effect has.
    /// </summary>
    /// <param name="constant">The constant value of the power up.</param>
    /// <param name="casterMultiplier">The multiplier of the caster, or 0 if the effect doesn't depend on it.</param>
    /// <param name="expectedDamage">The expected damage per second of a hit with a damage of 100.</param>
    [TestCase(0.6f, 0f, 60)]
    [TestCase(0.25f, 0f, 25)]
    [TestCase(0f, 0.75f, 75)]
    public async Task DamageIsConfiguredShareOfHitAsync(float constant, float casterMultiplier, int expectedDamage)
    {
        const int health = 1000;
        var caster = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        target.Attributes!.AddElement(new SimpleElement(health, AggregateType.AddRaw), Stats.MaximumHealth);
        target.Attributes[Stats.CurrentHealth] = health;
        var boost = new BasicModel.PowerUpDefinitionValue { ConstantValue = { Value = constant } };
        if (casterMultiplier > 0)
        {
            caster.Attributes!.AddElement(new SimpleElement(casterMultiplier, AggregateType.AddRaw), Stats.BleedingDamageMultiplier);
            boost.RelatedValues.Add(new BasicModel.AttributeRelationship { InputAttribute = Stats.BleedingDamageMultiplier, InputOperand = 1, InputOperator = InputOperator.Multiply });
        }

        var effect = new BasicModel.MagicEffectDefinition { Id = Guid.NewGuid(), Number = 99, Duration = new BasicModel.PowerUpDefinitionValue { ConstantValue = { Value = 5 } } };
        effect.PowerUpDefinitions.Add(new BasicModel.PowerUpDefinition { TargetAttribute = Stats.IsBleeding, Boost = boost });
        var skillEntry = new BasicModel.SkillEntry { Skill = new BasicModel.Skill { Number = 1, MagicEffectDef = effect } };

        await target.ApplyMagicEffectAsync(caster, skillEntry, new HitInfo(100, 0, DamageAttributes.Undefined)).ConfigureAwait(false);

        Assert.That(() => health - target.Attributes[Stats.CurrentHealth], Is.EqualTo(expectedDamage).After(3000, 20));
        await target.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
    }
}
