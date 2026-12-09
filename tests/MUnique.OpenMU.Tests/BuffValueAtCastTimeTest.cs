// <copyright file="BuffValueAtCastTimeTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests that a buff keeps the value it was cast with, even when the stats of its caster change afterwards.
/// </summary>
[TestFixture]
public class BuffValueAtCastTimeTest
{
    private const float BaseValue = 3;
    private const float EnergyDivisor = 7;

    /// <summary>
    /// Tests that the buff of another player doesn't follow the caster's energy after the cast.
    /// </summary>
    [Test]
    public async ValueTask BuffOfTargetKeepsValueOfCastAsync()
    {
        var caster = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        caster.Attributes![Stats.BaseEnergy] = 700;
        var skillEntry = CreateBuffSkillEntry();
        var bonusBeforeCast = target.Attributes![Stats.GreaterDamageBonus];

        await target.ApplyMagicEffectAsync(caster, skillEntry).ConfigureAwait(false);
        var castBonus = target.Attributes[Stats.GreaterDamageBonus] - bonusBeforeCast;

        caster.Attributes[Stats.BaseEnergy] = 770;

        Assert.That(castBonus, Is.EqualTo(BaseValue + (700 / EnergyDivisor)).Within(0.01f));
        Assert.That(target.Attributes[Stats.GreaterDamageBonus] - bonusBeforeCast, Is.EqualTo(castBonus).Within(0.01f));
    }

    /// <summary>
    /// Tests that casting the buff again takes the caster's current stats.
    /// </summary>
    [Test]
    public async ValueTask RecastTakesCurrentValueAsync()
    {
        var caster = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        caster.Attributes![Stats.BaseEnergy] = 700;
        var skillEntry = CreateBuffSkillEntry();
        var bonusBeforeCast = target.Attributes![Stats.GreaterDamageBonus];
        await target.ApplyMagicEffectAsync(caster, skillEntry).ConfigureAwait(false);

        caster.Attributes[Stats.BaseEnergy] = 770;
        await target.ApplyMagicEffectAsync(caster, skillEntry).ConfigureAwait(false);

        Assert.That(target.Attributes[Stats.GreaterDamageBonus] - bonusBeforeCast, Is.EqualTo(BaseValue + (770 / EnergyDivisor)).Within(0.01f));
    }

    private static SkillEntry CreateBuffSkillEntry()
    {
        var boost = new Persistence.BasicModel.PowerUpDefinitionValue();
        boost.ConstantValue.Value = BaseValue;
        boost.RelatedValues.Add(new Persistence.BasicModel.AttributeRelationship
        {
            InputAttribute = Stats.BaseEnergy,
            InputOperand = 1 / EnergyDivisor,
            InputOperator = InputOperator.Multiply,
        });
        var duration = new Persistence.BasicModel.PowerUpDefinitionValue();
        duration.ConstantValue.Value = 60;
        var effect = new Persistence.BasicModel.MagicEffectDefinition { Number = 1 };
        effect.PowerUpDefinitions.Add(new Persistence.BasicModel.PowerUpDefinition { TargetAttribute = Stats.GreaterDamageBonus, Boost = boost });
        effect.Duration = duration;
        var skill = new Persistence.BasicModel.Skill { Number = 28, MagicEffectDef = effect };
        return new Persistence.BasicModel.SkillEntry { Skill = skill };
    }
}
