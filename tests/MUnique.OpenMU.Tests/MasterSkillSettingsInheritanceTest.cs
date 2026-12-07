// <copyright file="MasterSkillSettingsInheritanceTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests that a master skill uses the settings of the nearest skill it replaces which has its own.
/// </summary>
[TestFixture]
internal class MasterSkillSettingsInheritanceTest
{
    private Skill _ragefulBlow = null!;
    private Skill _ragefulBlowStreng = null!;
    private Skill _ragefulBlowMastery = null!;

    /// <summary>
    /// Sets up the chain Rageful Blow Mastery, which replaces Rageful Blow Strengthener, which replaces Rageful Blow.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._ragefulBlow = new Skill { Number = 42, ExplosionSettings = new SkillExplosionSettings { Chance = 0.1 } };
        this._ragefulBlowStreng = new Skill { Number = 331, MasterDefinition = new MasterSkillDefinition { ReplacedSkill = this._ragefulBlow } };
        this._ragefulBlowMastery = new Skill { Number = 333, MasterDefinition = new MasterSkillDefinition { ReplacedSkill = this._ragefulBlowStreng } };
    }

    /// <summary>
    /// Tests that the top skill uses the customized middle skill's settings, not the root's.
    /// </summary>
    [Test]
    public void CustomizedMiddleSkillWins()
    {
        this._ragefulBlowStreng.ExplosionSettings = new SkillExplosionSettings { Chance = 0.5 };

        Assert.That(this._ragefulBlowMastery.OwnOrBase(s => s.ExplosionSettings), Is.SameAs(this._ragefulBlowStreng.ExplosionSettings));
    }

    /// <summary>
    /// Tests that the root's settings apply when no master skill of the chain has its own.
    /// </summary>
    [Test]
    public void RootSettingsApplyWithoutOverride()
    {
        Assert.That(this._ragefulBlowMastery.OwnOrBase(s => s.ExplosionSettings), Is.SameAs(this._ragefulBlow.ExplosionSettings));
    }

    /// <summary>
    /// Tests that a master skill switches an inherited explosion off with own settings of chance 0.
    /// </summary>
    [Test]
    public void OwnSettingsWithZeroChanceSwitchOff()
    {
        this._ragefulBlowMastery.ExplosionSettings = new SkillExplosionSettings { Chance = 0 };

        Assert.That(this._ragefulBlowMastery.OwnOrBase(s => s.ExplosionSettings)!.Chance, Is.Zero);
    }
}
