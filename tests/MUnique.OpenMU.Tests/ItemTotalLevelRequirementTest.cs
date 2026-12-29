// <copyright file="ItemTotalLevelRequirementTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests item level requirements against the level, with or without the master level.
/// </summary>
[TestFixture]
public class ItemTotalLevelRequirementTest
{
    /// <summary>
    /// Tests that existing attribute requirements keep their usage and learning behavior by default.
    /// </summary>
    [Test]
    public void AttributeRequirementDefaultsToBoth()
    {
        Assert.That(default(AttributeRequirementTarget), Is.EqualTo(AttributeRequirementTarget.Both));
        Assert.That(new BasicModel.AttributeRequirement().Target, Is.EqualTo(AttributeRequirementTarget.Both));
    }

    /// <summary>
    /// Tests the requirement attribute and the equipment check at the level boundary, with the master level counted
    /// (<see cref="GameConfiguration.ItemLevelRequirementCountsMasterLevel"/>) and without.
    /// </summary>
    /// <param name="level">The normal level.</param>
    /// <param name="masterLevel">The master level.</param>
    /// <param name="requiredLevel">The required level.</param>
    /// <param name="countsMasterLevel">The value of <see cref="GameConfiguration.ItemLevelRequirementCountsMasterLevel"/>.</param>
    /// <param name="expected">Whether the character meets the requirement.</param>
    [TestCase(400, 50, 450, true, true)]
    [TestCase(400, 49, 450, true, false)]
    [TestCase(400, 0, 400, true, true)]
    [TestCase(399, 0, 400, true, false)]
    [TestCase(400, 1200, 1600, true, true)]
    [TestCase(400, 1199, 1600, true, false)]
    [TestCase(400, 50, 450, false, false)]
    [TestCase(400, 49, 449, true, true)]
    [TestCase(400, 49, 449, false, false)]
    [TestCase(400, 0, 400, false, true)]
    [TestCase(10, 300, 300, true, true)]
    [TestCase(10, 300, 300, false, false)]
    public async ValueTask ItemLevelRequirementAsync(int level, int masterLevel, int requiredLevel, bool countsMasterLevel, bool expected)
    {
        var player = await CreatePlayerAsync(level, masterLevel).ConfigureAwait(false);
        var attributes = player.Attributes!;
        var definitionMock = new Mock<ItemDefinition>();
        definitionMock.SetupAllProperties();
        definitionMock.Setup(d => d.QualifiedCharacters).Returns(new List<CharacterClass> { player.SelectedCharacter!.CharacterClass! });
        definitionMock.Setup(d => d.Requirements).Returns(new List<AttributeRequirement>());
        var definition = definitionMock.Object;
        definition.Requirements.Add(new BasicModel.AttributeRequirement { Attribute = Stats.Level, MinimumValue = requiredLevel });
        var item = new BasicModel.Item { Definition = definition };
        var configuration = player.GameContext.Configuration;
        Mock.Get(configuration).Setup(c => c.ItemStatProfiles).Returns(TestItemStatProfiles.Configuration.ItemStatProfiles);
        configuration.ItemLevelRequirementCountsMasterLevel = countsMasterLevel;

        Assert.Multiple(() =>
        {
            Assert.That(attributes[Stats.TotalLevel], Is.EqualTo(level + masterLevel));
            Assert.That(item.GetRequirements(configuration).Single(), Is.EqualTo((countsMasterLevel ? Stats.TotalLevel : Stats.Level, requiredLevel)));
            Assert.That(player.CompliesRequirements(item), Is.EqualTo(expected));
        });
    }

    /// <summary>
    /// Tests that a new game configuration counts the master level.
    /// </summary>
    [Test]
    public void MasterLevelCountsByDefault()
    {
        Assert.That(new BasicModel.GameConfiguration().ItemLevelRequirementCountsMasterLevel, Is.True);
    }

    /// <summary>
    /// Tests that a skill's level requirement, e.g. when learning it from a scroll, still compares the plain level:
    /// a reset character with master levels doesn't meet it.
    /// </summary>
    [Test]
    public async ValueTask SkillLevelRequirementComparesPlainLevelAsync()
    {
        var player = await CreatePlayerAsync(1, 300).ConfigureAwait(false);
        var skill = new BasicModel.Skill();
        skill.Requirements.Add(new BasicModel.AttributeRequirement { Attribute = Stats.Level, MinimumValue = 220 });

        Assert.That(player.CompliesRequirements(skill), Is.False);
    }

    /// <summary>
    /// Tests that skill requirements can be limited to usage, learning, or both.
    /// </summary>
    [TestCase(AttributeRequirementTarget.Usage, false, true)]
    [TestCase(AttributeRequirementTarget.Learning, true, false)]
    [TestCase(AttributeRequirementTarget.Both, false, false)]
    public async ValueTask SkillRequirementTargetAsync(
        AttributeRequirementTarget target,
        bool expectedUsageComplies,
        bool expectedLearningComplies)
    {
        var player = await CreatePlayerAsync(1, 0).ConfigureAwait(false);
        var skill = new BasicModel.Skill();
        skill.Requirements.Add(new BasicModel.AttributeRequirement
        {
            Attribute = Stats.Level,
            MinimumValue = 220,
            Target = target,
        });

        Assert.Multiple(() =>
        {
            Assert.That(player.CompliesRequirements(skill), Is.EqualTo(expectedUsageComplies));
            Assert.That(player.CompliesRequirementsForLearning(skill), Is.EqualTo(expectedLearningComplies));
        });
    }

    /// <summary>
    /// Tests that a bot plans its gear with the level the equip rule holds the requirements against.
    /// </summary>
    /// <param name="countsMasterLevel">The value of <see cref="GameConfiguration.ItemLevelRequirementCountsMasterLevel"/>.</param>
    /// <param name="expected">The expected level.</param>
    [TestCase(true, 310)]
    [TestCase(false, 10)]
    public async ValueTask BotPlansGearWithRequirementLevelAsync(bool countsMasterLevel, int expected)
    {
        var player = await CreatePlayerAsync(10, 300).ConfigureAwait(false);
        player.GameContext.Configuration.ItemLevelRequirementCountsMasterLevel = countsMasterLevel;

        Assert.That(GameLogic.Bots.BotSkillProgressionPlugIn.GetGearRequirementLevel(player), Is.EqualTo(expected));
    }

    private static async ValueTask<Player> CreatePlayerAsync(int level, int masterLevel)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;
        attributes.AddAttributeRelationship(new AttributeRelationship(Stats.TotalLevel, 1, Stats.Level), attributes, AggregateType.AddRaw);
        attributes.AddAttributeRelationship(new AttributeRelationship(Stats.TotalLevel, 1, Stats.MasterLevel), attributes, AggregateType.AddRaw);
        attributes[Stats.Level] = level;
        attributes[Stats.MasterLevel] = masterLevel;
        return player;
    }
}
