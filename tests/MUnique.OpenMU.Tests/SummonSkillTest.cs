// <copyright file="SummonSkillTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests the summon skills of the <see cref="TargetedSkillDefaultPlugin"/>.
/// </summary>
[TestFixture]
public class SummonSkillTest
{
    /// <summary>
    /// Tests that a summon skill creates the monster which is configured at the skill, regardless of the skill number.
    /// </summary>
    /// <param name="hasMonster">If set to <c>true</c>, the skill has a configured monster.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async Task SummonsConfiguredMonsterAsync(bool hasMonster)
    {
        const short skillNumber = 999;
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Position = new Point(100, 100);
        var monster = new Persistence.BasicModel.MonsterDefinition { Id = Guid.NewGuid(), Number = 12345, ObjectKind = NpcObjectKind.Monster };
        monster.Attributes.Add(new Persistence.BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 100 });
        var skill = new Mock<Skill>();
        skill.SetupAllProperties();
        skill.Setup(s => s.Requirements).Returns(new List<AttributeRequirement>());
        skill.Setup(s => s.ConsumeRequirements).Returns(new List<AttributeRequirement>());
        skill.Object.Number = skillNumber;
        skill.Object.SkillType = SkillType.SummonMonster;
        skill.Object.SummonedMonster = hasMonster ? monster : null;
        await player.SkillList!.AddLearnedSkillAsync(skill.Object).ConfigureAwait(false);

        await new TargetedSkillDefaultPlugin().PerformSkillAsync(player, player, (ushort)skillNumber).ConfigureAwait(false);

        Assert.That(player.Summon?.Item1.Definition, Is.SameAs(hasMonster ? monster : null));
    }
}
