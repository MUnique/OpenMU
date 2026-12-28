// <copyright file="FlatDamageBonusTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests the flat bonuses which are added to the physical damage, e.g. by the master skills for a weapon type.
/// </summary>
[TestFixture]
public class FlatDamageBonusTest
{
    private const int BaseDamage = 100_000;
    private const int Bonus = 1_000;

    private static readonly AttributeDefinition[] Bonuses =
    [
        Stats.PhysicalDamageBonusBeforeBuffs,
        Stats.MasterSkillPhysBonusDmg,
        Stats.FinalDamageIncreasePvp,
    ];

    /// <summary>
    /// Tests that the bonus is added once to the damage.
    /// </summary>
    /// <param name="attribute">The attribute of the bonus.</param>
    [TestCaseSource(nameof(Bonuses))]
    public async Task BonusIsAddedAsync(AttributeDefinition attribute)
        => Assert.That(await GetDamageAsync(attribute, false).ConfigureAwait(false), Is.EqualTo(BaseDamage + Bonus));

    /// <summary>
    /// Tests that a weakness of the attacker reduces only the bonus which is added before buffs.
    /// </summary>
    /// <param name="attribute">The attribute of the bonus.</param>
    [TestCaseSource(nameof(Bonuses))]
    public async Task OnlyBonusBeforeBuffsIsReducedByWeaknessAsync(AttributeDefinition attribute)
    {
        var expectedBonus = attribute == Stats.PhysicalDamageBonusBeforeBuffs ? Bonus / 2 : Bonus;

        Assert.That(await GetDamageAsync(attribute, true).ConfigureAwait(false), Is.EqualTo((BaseDamage / 2) + expectedBonus));
    }

    private static async ValueTask<long> GetDamageAsync(AttributeDefinition bonus, bool weakness)
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);
        var attributes = attacker.Attributes!;
        attributes.AddElement(new SimpleElement(1_000_000, AggregateType.AddRaw), Stats.AttackRatePvp);
        attributes.AddElement(new SimpleElement(BaseDamage, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
        attributes.AddElement(new SimpleElement(BaseDamage, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);
        attributes.AddElement(new SimpleElement(Bonus, AggregateType.AddRaw), bonus);
        if (weakness)
        {
            attributes.AddElement(new SimpleElement(0.5f, AggregateType.AddRaw), Stats.WeaknessPhysDmgDecrement);
        }

        var hitInfo = await attacker.CalculateDamageAsync(target, null, false).ConfigureAwait(false);
        return hitInfo.HealthDamage + hitInfo.ShieldDamage;
    }
}
