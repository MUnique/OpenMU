// <copyright file="StunEffectTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence.InMemory;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the stun effect, which is found by its <see cref="Stats.IsStunned"/> power up, and for its consequences.
/// </summary>
[TestFixture]
public class StunEffectTest
{
    private const short CustomEffectNumber = 99;

    /// <summary>
    /// Tests that the stun effect of the initial data is the one which the client knows.
    /// </summary>
    [Test]
    public async Task InitialDataHasStunEffectAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        Assert.That(configuration.GetStunEffect()?.Number, Is.EqualTo(61));
    }

    /// <summary>
    /// Tests that the target is stunned with the effect of the configuration, whatever number it has.
    /// </summary>
    /// <param name="hasEffect">If set to <c>true</c>, the configuration has a stun effect.</param>
    /// <param name="seconds">The duration in seconds.</param>
    /// <param name="isStunned">If set to <c>true</c>, the target should be stunned.</param>
    [TestCase(true, 5, true)]
    [TestCase(true, 0, false)]
    [TestCase(true, -1, false)]
    [TestCase(false, 5, false)]
    public async Task AppliesStunEffectAsync(bool hasEffect, int seconds, bool isStunned)
    {
        var player = await CreatePlayerAsync(hasEffect).ConfigureAwait(false);

        var result = await player.ApplyStunEffectAsync(player.GameContext.Configuration, TimeSpan.FromSeconds(seconds)).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(isStunned));
        AssertStun(player, isStunned ? seconds : null);
    }

    /// <summary>
    /// Tests that the mace mastery stuns for the configured duration.
    /// </summary>
    /// <param name="configuredSeconds">The configured duration in seconds, or <c>null</c> for the default configuration.</param>
    /// <param name="expectedSeconds">The expected duration in seconds.</param>
    [TestCase(null, 2)]
    [TestCase(7, 7)]
    public async Task MaceMasteryStunDurationAsync(int? configuredSeconds, int expectedSeconds)
    {
        var target = await CreatePlayerAsync(true).ConfigureAwait(false);
        var attacker = await PlayerTestHelper.CreatePlayerAsync(target.GameContext).ConfigureAwait(false);
        attacker.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.MaceMasteryStunChance);
        var plugIn = new MaceMasteryStunPlugIn();
        if (configuredSeconds is { } seconds)
        {
            plugIn.Configuration = new MaceMasteryStunConfiguration { StunDuration = TimeSpan.FromSeconds(seconds) };
        }

        await plugIn.AttackerHitTargetAsync(attacker, target, default, null).ConfigureAwait(false);

        AssertStun(target, expectedSeconds);
    }

    /// <summary>
    /// Tests that the requiem skill stuns for the configured duration, and that a missing effect isn't an error.
    /// </summary>
    /// <param name="hasEffect">If set to <c>true</c>, the configuration has a stun effect.</param>
    /// <param name="configuredSeconds">The configured duration in seconds, or <c>null</c> for the default configuration.</param>
    /// <param name="expectedSeconds">The expected duration in seconds, or <c>null</c> if the target should not be stunned.</param>
    [TestCase(true, null, 3)]
    [TestCase(true, 7, 7)]
    [TestCase(false, null, null)]
    public async Task RequiemStunDurationAsync(bool hasEffect, int? configuredSeconds, int? expectedSeconds)
    {
        var target = await CreatePlayerAsync(hasEffect).ConfigureAwait(false);
        var attacker = await PlayerTestHelper.CreatePlayerAsync(target.GameContext).ConfigureAwait(false);
        attacker.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.MasteryStunChance);
        var plugIn = new RequiemSkillPlugIn();
        if (configuredSeconds is { } seconds)
        {
            plugIn.Configuration = new RequiemSkillConfiguration { StunDuration = TimeSpan.FromSeconds(seconds) };
        }

        await plugIn.AfterTargetGotAttackedAsync(attacker, target, new SkillEntry(), target.Position, null).ConfigureAwait(false);

        AssertStun(target, expectedSeconds);
    }

    /// <summary>
    /// Tests that a player who can't move can't use the teleport skill either.
    /// </summary>
    /// <param name="attributeName">The name of the attribute which is set, or <c>null</c>.</param>
    /// <param name="isTeleported">If set to <c>true</c>, the teleport is expected to happen.</param>
    [TestCase(null, true)]
    [TestCase(nameof(Stats.IsIced), true)]
    [TestCase(nameof(Stats.IsFrozen), false)]
    [TestCase(nameof(Stats.IsStunned), false)]
    [TestCase(nameof(Stats.IsAsleep), false)]
    public async Task TeleportSkillIsPreventedAsync(string? attributeName, bool isTeleported)
    {
        const int cost = 10;
        var player = await CreatePlayerAsync(false).ConfigureAwait(false);
        var target = new Point(103, 100);
        player.Position = new Point(100, 100);
        player.CurrentMap!.Terrain.WalkMap[target.X, target.Y] = true;
        player.CurrentMap.Terrain.SafezoneMap[target.X, target.Y] = false;
        player.CurrentMap.Terrain.SafezoneMap[100, 100] = false;
        var skill = new BasicModel.Skill { Number = 6, Range = 10 };
        skill.ConsumeRequirements.Add(new BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = cost });
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = cost;
        if (attributeName is not null)
        {
            var attribute = (AttributeDefinition)typeof(Stats).GetProperty(attributeName)!.GetValue(null)!;
            player.Attributes.AddElement(new SimpleElement(1, AggregateType.AddRaw), attribute);
        }

        await new WizardTeleportAction().TryTeleportWithSkillAsync(player, target).ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(isTeleported ? 0 : cost));
    }

    private static async ValueTask<Player> CreatePlayerAsync(bool hasStunEffect)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var effects = new List<MagicEffectDefinition>();
        Mock.Get(player.GameContext.Configuration).Setup(c => c.MagicEffects).Returns(effects);
        if (hasStunEffect)
        {
            var effect = new BasicModel.MagicEffectDefinition { Id = Guid.NewGuid(), Number = CustomEffectNumber };
            effect.PowerUpDefinitions.Add(new BasicModel.PowerUpDefinition
            {
                TargetAttribute = Stats.IsStunned,
                Boost = new BasicModel.PowerUpDefinitionValue { ConstantValue = { Value = 1 } },
            });
            effects.Add(effect);
        }

        return player;
    }

    private static void AssertStun(Player player, int? seconds)
    {
        Assert.That(player.Attributes![Stats.IsStunned], Is.EqualTo(seconds is null ? 0 : 1));
        Assert.That(player.MagicEffectList.GetActiveEffectsSnapshot().Select(e => (e.Id, e.Duration.TotalSeconds)), Is.EqualTo(seconds is null ? [] : new[] { (CustomEffectNumber, (double)seconds) }));
    }
}
