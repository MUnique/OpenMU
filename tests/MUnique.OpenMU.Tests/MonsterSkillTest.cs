// <copyright file="MonsterSkillTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Diagnostics;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.GameServer.RemoteView.World;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Tests.QuestScenarios;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the <see cref="MonsterDefinition.Skills"/>, which monsters use instead of their normal attack.
/// </summary>
[TestFixture]
public class MonsterSkillTest
{
    private const short SkillNumber = 29;

    private static readonly Point MonsterPosition = new(100, 100);

    private IGameContext _gameContext = null!;

    /// <summary>
    /// Creates a new game context for each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._gameContext = GameContextTestHelper.CreateGameContext();
        this._gameContext.Configuration.MinimumHitChance = 1.0;
    }

    /// <summary>
    /// Tests that the skill is chosen by its chance, and that the chances of several skills add up.
    /// </summary>
    /// <param name="firstChance">The chance of the first skill.</param>
    /// <param name="secondChance">The chance of the second skill.</param>
    /// <param name="expected">The number of the skill which is always chosen, or <c>null</c> for a normal attack.</param>
    [TestCase(0, 0, null)]
    [TestCase(-10, 0, null)]
    [TestCase(100, 0, 1)]
    [TestCase(0, 100, 2)]
    [TestCase(-10, 100, 2)]
    [TestCase(100, 100, 1)]
    public async Task ChoosesSkillByChanceAsync(int firstChance, int secondChance, int? expected)
    {
        var monster = await this.CreateMonsterAsync(
            new BasicModel.MonsterSkill { Number = 1, ChancePercent = firstChance },
            new BasicModel.MonsterSkill { Number = 2, ChancePercent = secondChance }).ConfigureAwait(false);

        for (var i = 0; i < 200; i++)
        {
            Assert.That(monster.ChooseSkill()?.Number, Is.EqualTo(expected));
        }
    }

    /// <summary>
    /// Tests that both skills and the normal attack are used, when the chances of the skills don't add up to 100 percent.
    /// </summary>
    [Test]
    public async Task UsesAllSkillsAndNormalAttackAsync()
    {
        var randomizer = new ScriptedRandomizer().EnqueueIntegers(29, 30, 59, 60, 99);
        var monster = await this.CreateMonsterAsync(
            new NullMonsterIntelligence(),
            randomizer,
            new BasicModel.MonsterSkill { Number = 1, ChancePercent = 30 },
            new BasicModel.MonsterSkill { Number = 2, ChancePercent = 30 }).ConfigureAwait(false);

        var chosen = Enumerable.Range(0, 5).Select(_ => monster.ChooseSkill()?.Number);

        Assert.That(chosen, Is.EqualTo(new short?[] { 1, 2, 2, null, null }));
    }

    /// <summary>
    /// Tests that the default intelligence uses the skill instead of the normal attack.
    /// </summary>
    /// <param name="chance">The chance of the skill.</param>
    [TestCase(100)]
    [TestCase(0)]
    public async Task IntelligenceUsesSkillInsteadOfNormalAttackAsync(int chance)
    {
        var intelligence = new BasicMonsterIntelligence();
        var monster = await this.CreateMonsterAsync(intelligence, new BasicModel.MonsterSkill { Number = SkillNumber, ChancePercent = chance }).ConfigureAwait(false);
        var player = await this.CreatePlayerAsync(new Point(102, 100)).ConfigureAwait(false);
        var skillView = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMonsterSkillAnimationPlugIn>()!);
        var attackView = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowAnimationPlugIn>()!);

        intelligence.Start();
        try
        {
            var stopwatch = Stopwatch.StartNew();
            while (skillView.Invocations.Count + attackView.Invocations.Count == 0 && stopwatch.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(10).ConfigureAwait(false);
            }
        }
        finally
        {
            intelligence.Pause();
        }

        var isSkill = chance > 0;
        skillView.Verify(v => v.ShowMonsterSkillAnimationAsync(monster, player, SkillNumber), isSkill ? Times.AtLeastOnce() : Times.Never());
        attackView.Verify(v => v.ShowMonsterAttackAnimationAsync(monster, player, It.IsAny<Direction>()), isSkill ? Times.Never() : Times.AtLeastOnce());
    }

    /// <summary>
    /// Tests which players are hit by the skill, depending on its area.
    /// </summary>
    /// <param name="radius">The radius of the area.</param>
    /// <param name="isAroundMonster">If set to <c>true</c>, the area is around the monster.</param>
    /// <param name="isNearTargetHit">If set to <c>true</c>, the player next to the target is expected to be hit.</param>
    /// <param name="isNearMonsterHit">If set to <c>true</c>, the player next to the monster is expected to be hit.</param>
    [TestCase(0, false, false, false)]
    [TestCase(2, false, true, false)]
    [TestCase(2, true, false, true)]
    public async Task HitsPlayersInAreaAsync(byte radius, bool isAroundMonster, bool isNearTargetHit, bool isNearMonsterHit)
    {
        var skill = new BasicModel.MonsterSkill { Number = SkillNumber, Radius = radius, IsAroundMonster = isAroundMonster };
        var monster = await this.CreateMonsterAsync(skill).ConfigureAwait(false);
        var target = await this.CreatePlayerAsync(new Point(106, 100)).ConfigureAwait(false);
        var nearTarget = await this.CreatePlayerAsync(new Point(107, 100)).ConfigureAwait(false);
        var nearMonster = await this.CreatePlayerAsync(new Point(99, 100)).ConfigureAwait(false);

        await monster.AttackWithSkillAsync(target, skill).ConfigureAwait(false);

        AssertHit(target, true);
        AssertHit(nearTarget, isNearTargetHit);
        AssertHit(nearMonster, isNearMonsterHit);
    }

    /// <summary>
    /// Tests that an area skill doesn't hit invisible players, e.g. hidden game masters and duel spectators.
    /// </summary>
    [Test]
    public async Task DoesNotHitInvisiblePlayersInAreaAsync()
    {
        var skill = new BasicModel.MonsterSkill { Number = SkillNumber, Radius = 2 };
        var monster = await this.CreateMonsterAsync(skill).ConfigureAwait(false);
        var target = await this.CreatePlayerAsync(new Point(106, 100)).ConfigureAwait(false);
        var invisible = await this.CreatePlayerAsync(new Point(107, 100)).ConfigureAwait(false);
        invisible.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.IsInvisible);

        await monster.AttackWithSkillAsync(target, skill).ConfigureAwait(false);

        AssertHit(target, true);
        AssertHit(invisible, false);
    }

    /// <summary>
    /// Tests that an area skill of a summoned monster hits neither its owner nor other players.
    /// </summary>
    [Test]
    public async Task SummonedMonsterOnlyHitsTargetAsync()
    {
        var skill = new BasicModel.MonsterSkill { Number = SkillNumber, Radius = 5 };
        var owner = await this.CreatePlayerAsync(new Point(101, 100)).ConfigureAwait(false);
        var summon = await this.CreateMonsterAsync(new SummonedMonsterIntelligence(owner), skill).ConfigureAwait(false);
        var target = await this.CreateMonsterAsync().ConfigureAwait(false);

        await summon.AttackWithSkillAsync(target, skill).ConfigureAwait(false);

        AssertHit(owner, false);
    }

    /// <summary>
    /// Tests that the magic effect is applied by its chance, with the duration of the skill or of the effect.
    /// </summary>
    /// <param name="isStun">If set to <c>true</c>, the effect is a stun; otherwise, it decreases the defense.</param>
    /// <param name="chance">The chance to apply the effect.</param>
    /// <param name="skillSeconds">The duration of the skill, or <c>null</c>.</param>
    /// <param name="expectedSeconds">The expected duration of the effect, or <c>null</c> when it's not applied.</param>
    [TestCase(true, 100, 4, 4)]
    [TestCase(true, 100, null, 7)]
    [TestCase(true, 0, 4, null)]
    [TestCase(false, 100, 4, 4)]
    [TestCase(false, 100, null, 7)]
    [TestCase(false, 0, 4, null)]
    public async Task AppliesMagicEffectAsync(bool isStun, int chance, int? skillSeconds, int? expectedSeconds)
    {
        var attribute = isStun ? Stats.IsStunned : Stats.DefenseBase;
        var effect = new BasicModel.MagicEffectDefinition { Number = 99, Duration = CreateValue(7) };
        effect.PowerUpDefinitions.Add(new BasicModel.PowerUpDefinition { TargetAttribute = attribute, Boost = CreateValue(1) });
        var skill = new BasicModel.MonsterSkill
        {
            Number = SkillNumber,
            MagicEffect = effect,
            MagicEffectChancePercent = chance,
            MagicEffectDuration = skillSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null,
        };
        var monster = await this.CreateMonsterAsync(skill).ConfigureAwait(false);
        var player = await this.CreatePlayerAsync(new Point(102, 100)).ConfigureAwait(false);

        await monster.AttackWithSkillAsync(player, skill).ConfigureAwait(false);

        var applied = player.MagicEffectList.GetActiveEffectsSnapshot().SingleOrDefault();
        Assert.That(applied?.Duration.TotalSeconds, Is.EqualTo(expectedSeconds));
        Assert.That(player.Attributes![Stats.IsStunned], Is.EqualTo(isStun && expectedSeconds is not null ? 1 : 0));
    }

    /// <summary>
    /// Tests that hit players are pushed away from the monster by the chance of the skill.
    /// </summary>
    /// <param name="chance">The chance to push.</param>
    /// <param name="expectedX">The expected x-coordinate of the player.</param>
    [TestCase(100, 105)]
    [TestCase(0, 102)]
    public async Task PushesPlayerAwayAsync(int chance, byte expectedX)
    {
        var skill = new BasicModel.MonsterSkill { Number = SkillNumber, PushDistance = 3, PushChancePercent = chance };
        var monster = await this.CreateMonsterAsync(skill).ConfigureAwait(false);
        var player = await this.CreatePlayerAsync(new Point(102, 100)).ConfigureAwait(false);

        await monster.AttackWithSkillAsync(player, skill).ConfigureAwait(false);

        Assert.That(player.Position, Is.EqualTo(new Point(expectedX, 100)));
    }

    /// <summary>
    /// Tests the packet which is sent to the client.
    /// </summary>
    [Test]
    public async Task SkillAnimationPacketAsync()
    {
        var (player, output) = PlayerTestHelper.CreateRemotePlayer();
        var view = new ShowMonsterSkillAnimationPlugIn(player);
        var monster = Mock.Of<IAttacker>(m => m.Id == 0x1234);
        var target = Mock.Of<IAttackable>(t => t.Id == 0x0567);

        await view.ShowMonsterSkillAnimationAsync(monster, target, SkillNumber).ConfigureAwait(false);

        var data = output.ToArray().AsMemory();
        Assert.That(data.Length, Is.EqualTo(MonsterSkillAnimation.Length));
        var packet = (MonsterSkillAnimation)data;
        Assert.That(packet.SkillNumber, Is.EqualTo(SkillNumber));
        Assert.That(packet.AttackerId, Is.EqualTo(0x1234));
        Assert.That(packet.TargetId, Is.EqualTo(0x0567), "The client searches the target by the id as it is, so the flag of a successful skill must not be set.");
    }

    private static BasicModel.PowerUpDefinitionValue CreateValue(float value)
    {
        var result = new BasicModel.PowerUpDefinitionValue();
        result.ConstantValue.Value = value;
        return result;
    }

    private static void AssertHit(Player player, bool isHit)
    {
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowHitPlugIn>()!)
            .Verify(v => v.ShowHitAsync(player, It.IsAny<HitInfo>()), isHit ? Times.Once() : Times.Never());
    }

    private ValueTask<Monster> CreateMonsterAsync(params BasicModel.MonsterSkill[] skills)
        => this.CreateMonsterAsync(new NullMonsterIntelligence(), new SeededRandomizer(42), skills);

    private ValueTask<Monster> CreateMonsterAsync(INpcIntelligence intelligence, params BasicModel.MonsterSkill[] skills)
        => this.CreateMonsterAsync(intelligence, new SeededRandomizer(42), skills);

    private async ValueTask<Monster> CreateMonsterAsync(INpcIntelligence intelligence, IRandomizer randomizer, params BasicModel.MonsterSkill[] skills)
    {
        var map = await this._gameContext.GetMapAsync(0).ConfigureAwait(false);
        var definition = new BasicModel.MonsterDefinition
        {
            Id = Guid.NewGuid(),
            ObjectKind = NpcObjectKind.Monster,
            AttackRange = 6,
            ViewRange = 7,
            AttackDelay = TimeSpan.FromMilliseconds(20),
        };
        definition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 100 });
        foreach (var skill in skills)
        {
            definition.Skills.Add(skill);
        }

        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = definition,
            GameMap = map!.Definition,
            X1 = MonsterPosition.X,
            Y1 = MonsterPosition.Y,
            X2 = MonsterPosition.X,
            Y2 = MonsterPosition.Y,
            Quantity = 1,
        };

        var monster = new Monster(spawnArea, definition, map, NullDropGenerator.Instance, intelligence, this._gameContext.PlugInManager, this._gameContext.PathFinderPool, randomizer: randomizer);
        monster.Initialize();
        await map.AddAsync(monster).ConfigureAwait(false);
        return monster;
    }

    private async ValueTask<Player> CreatePlayerAsync(Point position)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        player.IsAlive = true;
        player.Attributes![Stats.CurrentHealth] = player.Attributes[Stats.MaximumHealth];
        player.Position = position;
        await player.CurrentMap!.AddAsync(player).ConfigureAwait(false);
        return player;
    }
}
