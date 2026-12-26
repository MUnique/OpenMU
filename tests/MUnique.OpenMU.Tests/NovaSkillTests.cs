// <copyright file="NovaSkillTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Tests the <see cref="NovaSkillStartPlugin"/>.
/// </summary>
[TestFixture]
public class NovaSkillTests
{
    private const ushort NovaStartSkillNumber = 58;
    private const short NovaEndSkillNumber = 40;

    /// <summary>
    /// Verifies that the next nova can be started after one which ended without an attack,
    /// because the player died in the meantime.
    /// </summary>
    [Test]
    public async Task NovaCanBeStartedAgainAfterDeathAsync()
    {
        var player = await CreatePlayerAsync().ConfigureAwait(false);
        var nova = new NovaSkillStartPlugin();
        await nova.PerformSkillAsync(player, player, NovaStartSkillNumber).ConfigureAwait(false);
        player.IsAlive = false;
        StopNova(player);
        player.IsAlive = true;

        await nova.PerformSkillAsync(player, player, NovaStartSkillNumber).ConfigureAwait(false);

        Assert.That(player.SkillCancelTokenSource, Is.Not.Null);
        StopNova(player);
    }

    /// <summary>
    /// Verifies that a nova which is still hitting its targets doesn't end the next one.
    /// </summary>
    [Test]
    public async Task EndOfNovaKeepsTheNextOneAsync()
    {
        var player = await CreatePlayerAsync().ConfigureAwait(false);
        var nova = new NovaSkillStartPlugin();
        await nova.PerformSkillAsync(player, player, NovaStartSkillNumber).ConfigureAwait(false);
        StopNova(player);
        await nova.PerformSkillAsync(player, player, NovaStartSkillNumber).ConfigureAwait(false);
        var nextNova = player.SkillCancelTokenSource;

        // The targets are hit after 500 ms.
        await Task.Delay(1000).ConfigureAwait(false);

        Assert.That(nextNova, Is.Not.Null);
        Assert.That(player.SkillCancelTokenSource, Is.SameAs(nextNova));
        StopNova(player);
    }

    private static void StopNova(Player player)
    {
        player.SkillCancelTokenSource!.CancelWithExtraTarget(null);
        Assert.That(() => player.SkillCancelTokenSource, Is.Null.After(5000, 10), "The nova didn't release its token source.");
    }

    private static async ValueTask<Player> CreatePlayerAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.GameContext.Configuration.Skills.Add(CreateSkill((short)NovaStartSkillNumber));
        await player.SkillList!.AddLearnedSkillAsync(CreateSkill(NovaEndSkillNumber)).ConfigureAwait(false);
        return player;
    }

    private static Skill CreateSkill(short number)
    {
        var skill = new Mock<Skill>();
        skill.SetupAllProperties();
        skill.Setup(s => s.AttributeRelationships).Returns(new List<AttributeRelationship>());
        skill.Setup(s => s.Requirements).Returns(new List<AttributeRequirement>());
        skill.Setup(s => s.ConsumeRequirements).Returns(new List<AttributeRequirement>());
        skill.Object.Number = number;
        return skill.Object;
    }
}
