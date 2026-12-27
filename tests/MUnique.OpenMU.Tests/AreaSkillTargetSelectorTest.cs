// <copyright file="AreaSkillTargetSelectorTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the area skill query center selection.
/// </summary>
[TestFixture]
internal class AreaSkillTargetSelectorTest
{
    /// <summary>
    /// Tests that a frustum skill is queried around the caster, not the aimed point.
    /// </summary>
    [Test]
    public void FrustumSkill_QueryCenteredOnCaster()
    {
        var skill = new Skill
        {
            Range = 6,
            AreaSkillSettings = new AreaSkillSettings { UseFrustumFilter = true, FrustumDistance = 6f },
        };

        var (center, range) = AreaSkillTargetSelector.GetQueryCenterAndRange(new Point(10, 10), new Point(13, 10), skill);

        Assert.Multiple(() =>
        {
            Assert.That(center, Is.EqualTo(new Point(10, 10)));
            Assert.That(range, Is.EqualTo(6));
        });
    }

    /// <summary>
    /// Tests that a target area skill is queried around the aimed point.
    /// </summary>
    [Test]
    public void TargetAreaSkill_QueryCenteredOnAimedPoint()
    {
        var skill = new Skill
        {
            Range = 7,
            AreaSkillSettings = new AreaSkillSettings { UseTargetAreaFilter = true, TargetAreaDiameter = 2f },
        };

        var (center, range) = AreaSkillTargetSelector.GetQueryCenterAndRange(new Point(10, 10), new Point(14, 12), skill);

        Assert.Multiple(() =>
        {
            Assert.That(center, Is.EqualTo(new Point(14, 12)));
            Assert.That(range, Is.EqualTo(7));
        });
    }

    /// <summary>
    /// Tests that an unshaped skill is queried around the caster, so the aimed
    /// point cannot extend its reach.
    /// </summary>
    [Test]
    public void UnshapedSkill_QueryCenteredOnCaster()
    {
        var skill = new Skill { Range = 2, AreaSkillSettings = new AreaSkillSettings() };

        var (center, range) = AreaSkillTargetSelector.GetQueryCenterAndRange(new Point(10, 10), new Point(14, 12), skill);

        Assert.Multiple(() =>
        {
            Assert.That(center, Is.EqualTo(new Point(10, 10)));
            Assert.That(range, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// Tests that the effect range wins over the skill range when it is set.
    /// </summary>
    [Test]
    public void EffectRangeSet_EffectRangeWins()
    {
        var skill = new Skill
        {
            Range = 6,
            AreaSkillSettings = new AreaSkillSettings { EffectRange = 2 },
        };

        var (_, range) = AreaSkillTargetSelector.GetQueryCenterAndRange(new Point(10, 10), new Point(14, 12), skill);

        Assert.That(range, Is.EqualTo(2));
    }

    /// <summary>
    /// Tests that a direction angle is rounded to the nearest rotation byte instead of
    /// being truncated: truncation drops up to one full step (about 1.4 degrees), which
    /// can push a diagonally adjacent target out of a side projectile lane.
    /// </summary>
    [Test]
    public void ConvertAngleToRotation_RoundsInsteadOfTruncating()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AreaSkillTargetSelector.ConvertAngleToRotation(0f), Is.EqualTo(0));
            Assert.That(AreaSkillTargetSelector.ConvertAngleToRotation(1f), Is.EqualTo(1), "truncation would give 0");
            Assert.That(AreaSkillTargetSelector.ConvertAngleToRotation(90f), Is.EqualTo(64), "63.75 rounds up, truncation gives 63");
            Assert.That(AreaSkillTargetSelector.ConvertAngleToRotation(359.9f), Is.EqualTo(255));
        });
    }

    /// <summary>
    /// Tests that when <see cref="GameConfiguration.AreaSkillHitsPlayer"/> is <c>false</c>,
    /// area skills can hit the active duel opponent, but not spectators or non-dueling players.
    /// </summary>
    [Test]
    public async Task WhereAttackableByDefault_AreaSkillHitsPlayerFalse_AllowsDuelOpponentOnlyAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = requester.GameContext;
        var opponent = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var spectator = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var bystander = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);

        gameContext.Configuration.AreaSkillHitsPlayer = false;
        Mock.Get(gameContext.Configuration).Setup(c => c.MagicEffects).Returns(new List<MagicEffectDefinition>());

        var duelRoom = new DuelRoom(new BasicModel.DuelArea { Index = 0 }, requester, opponent)
        {
            State = DuelState.DuelStarted,
        };
        requester.DuelRoom = duelRoom;
        opponent.DuelRoom = duelRoom;
        await duelRoom.TryAddSpectatorAsync(spectator).ConfigureAwait(false);

        var skill = new Skill { SkillType = SkillType.AreaSkillAutomaticHits };
        var targets = AreaSkillTargetSelector.WhereAttackableByDefault(
            [requester, opponent, spectator, bystander],
            requester,
            skill).ToList();

        Assert.That(targets, Is.EquivalentTo(new[] { opponent }));
    }

    /// <summary>
    /// Tests that when <see cref="GameConfiguration.AreaSkillHitsPlayer"/> is <c>false</c>,
    /// area skills can hit the active guild-war opponent, but not allies and bystanders.
    /// </summary>
    [Test]
    public async Task WhereAttackableByDefault_AreaSkillHitsPlayerFalse_AllowsGuildWarOpponentOnlyAsync()
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = attacker.GameContext;
        var guildWarOpponent = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var guildWarAlly = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var bystander = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);

        gameContext.Configuration.AreaSkillHitsPlayer = false;

        // Like in the game, each team has its own context, and both share the score.
        var score = new GuildWarScore();
        var guildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.First, attacker)
        {
            State = GuildWarState.Started,
        };
        attacker.GuildWarContext = guildWarContext;
        guildWarAlly.GuildWarContext = guildWarContext;
        guildWarOpponent.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.Second, null)
        {
            State = GuildWarState.Started,
        };

        var skill = new Skill { SkillType = SkillType.AreaSkillAutomaticHits };
        var targets = AreaSkillTargetSelector.WhereAttackableByDefault(
            [attacker, guildWarOpponent, guildWarAlly, bystander],
            attacker,
            skill).ToList();

        Assert.That(targets, Is.EquivalentTo(new[] { guildWarOpponent }));
    }

    /// <summary>
    /// Tests that the explosion of a skill hits the enemies of a started guild war, but not the allies.
    /// </summary>
    /// <param name="state">The state of the guild war.</param>
    /// <param name="targetTeam">The team of the target. The attacker is in the first team.</param>
    /// <param name="expected">If set to <c>true</c>, the target is expected to be hit.</param>
    [TestCase(GuildWarState.Started, GuildWarTeam.Second, true)]
    [TestCase(GuildWarState.Started, GuildWarTeam.First, false)]
    [TestCase(GuildWarState.Requested, GuildWarTeam.Second, false)]
    public async Task ExplosionHitsOnlyGuildWarEnemiesAsync(GuildWarState state, GuildWarTeam targetTeam, bool expected)
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);
        var score = new GuildWarScore();
        attacker.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.First, attacker) { State = state };
        target.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, targetTeam, null) { State = state };

        Assert.That(SkillExplosion.IsExplosionTarget(attacker, target), Is.EqualTo(expected));
    }
}
