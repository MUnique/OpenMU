// <copyright file="DamageAbsorptionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests splitting the damage of a hit between shield and health.
/// </summary>
[TestFixture]
public class DamageAbsorptionTests
{
    /// <summary>
    /// The shield absorbs its part, the health takes only the rest.
    /// </summary>
    [Test]
    public void ShieldAbsorbsItsPart()
    {
        var split = DamageAbsorption.Split(new HitInfo(10, 40, DamageAttributes.Undefined), 100);

        Assert.Multiple(() =>
        {
            Assert.That(split.ShieldDamage, Is.EqualTo(40f));
            Assert.That(split.HealthDamage, Is.EqualTo(10f));
            Assert.That(split.ShieldBroke, Is.False);
        });
    }

    /// <summary>
    /// The part which the shield can't absorb reaches the health.
    /// </summary>
    [Test]
    public void OverflowReachesHealth()
    {
        var split = DamageAbsorption.Split(new HitInfo(10, 40, DamageAttributes.Undefined), 25);

        Assert.Multiple(() =>
        {
            Assert.That(split.ShieldDamage, Is.EqualTo(25f));
            Assert.That(split.HealthDamage, Is.EqualTo(25f));
            Assert.That(split.ShieldBroke, Is.True);
        });
    }

    /// <summary>
    /// Without a shield, the whole hit reaches the health and nothing breaks.
    /// </summary>
    [Test]
    public void WithoutShieldEverythingReachesHealth()
    {
        var split = DamageAbsorption.Split(new HitInfo(10, 40, DamageAttributes.Undefined), 0);

        Assert.Multiple(() =>
        {
            Assert.That(split.ShieldDamage, Is.Zero);
            Assert.That(split.HealthDamage, Is.EqualTo(50f));
            Assert.That(split.ShieldBroke, Is.False);
        });
    }

    /// <summary>
    /// The overflow is truncated to whole points, as the original hit handling did.
    /// </summary>
    [Test]
    public void FractionalOverflowIsTruncated()
    {
        var split = DamageAbsorption.Split(new HitInfo(10, 40, DamageAttributes.Undefined), 25.7f);

        Assert.Multiple(() =>
        {
            Assert.That(split.ShieldDamage, Is.EqualTo(25.7f));
            Assert.That(split.HealthDamage, Is.EqualTo(24f));
            Assert.That(split.ShieldBroke, Is.True);
        });
    }

    /// <summary>
    /// The remaining shield is truncated to whole points, as the original hit handling did.
    /// </summary>
    [Test]
    public void FractionalRemainingShieldIsTruncated()
    {
        var split = DamageAbsorption.Split(new HitInfo(10, 40, DamageAttributes.Undefined), 40.5f);

        Assert.Multiple(() =>
        {
            Assert.That(split.ShieldDamage, Is.EqualTo(40.5f));
            Assert.That(split.HealthDamage, Is.EqualTo(10f));
            Assert.That(split.ShieldBroke, Is.False);
        });
    }
}
