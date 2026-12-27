// <copyright file="SkillPlugInConfigurationTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests that the skill plugins use their configuration, and that its default values are the ones of the original game.
/// </summary>
[TestFixture]
public class SkillPlugInConfigurationTest
{
    private const int MonsterHealth = 1_000_000;

    private static readonly Point PlayerPosition = new(100, 100);

    /// <summary>
    /// Tests that the damage and the number of the nova stages are configurable.
    /// </summary>
    [Test]
    public async Task NovaUsesConfiguredStagesAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.GameContext.Configuration.Skills.Add(CreateSkill(58));
        await player.SkillList!.AddLearnedSkillAsync(CreateSkill(40)).ConfigureAwait(false);
        var nova = new NovaSkillStartPlugin
        {
            Configuration = new NovaSkillConfiguration { StageDamages = [7, 11], StageDelay = TimeSpan.FromMilliseconds(200), HitDelay = TimeSpan.Zero },
        };

        var damages = new List<float>();
        await nova.PerformSkillAsync(player, player, 58).ConfigureAwait(false);
        SpinWait.SpinUntil(
            () =>
            {
                var damage = player.Attributes![Stats.NovaStageDamage];
                if (damage > 0 && !damages.Contains(damage))
                {
                    damages.Add(damage);
                }

                return player.SkillCancelTokenSource is null;
            },
            TimeSpan.FromSeconds(10));

        Assert.That(player.SkillCancelTokenSource, Is.Null, "The nova should end after the configured stages.");
        Assert.That(damages, Is.EqualTo(new[] { 7f, 11f }));
    }

    /// <summary>
    /// Tests that negative delays don't prevent the hits of the nova.
    /// </summary>
    [Test]
    public async Task NovaHitsWithNegativeDelaysAsync()
    {
        var player = await CreatePlayerOnMapAsync().ConfigureAwait(false);
        var monster = await AddMonsterAsync(player, new Point(102, 100)).ConfigureAwait(false);
        player.GameContext.Configuration.Skills.Add(CreateSkill(58));
        var skill = CreateSkill(40);
        skill.Range = 5;
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        var nova = new NovaSkillStartPlugin
        {
            Configuration = new NovaSkillConfiguration { StageDamages = [7], StageDelay = TimeSpan.FromSeconds(-1), HitDelay = TimeSpan.FromSeconds(-1) },
        };

        await nova.PerformSkillAsync(player, player, 58).ConfigureAwait(false);

        Assert.That(() => WasHit(monster), Is.True.After(5000, 20));
    }

    /// <summary>
    /// Tests the default stages of the nova.
    /// </summary>
    [Test]
    public void NovaDefaultStages()
    {
        var configuration = new NovaSkillConfiguration();

        Assert.That(configuration.StageDamages, Is.EqualTo(new[] { 20, 50, 99, 160, 225, 325, 425, 550, 700, 880, 1090, 1320 }));
        Assert.That(configuration.StageDelay, Is.EqualTo(TimeSpan.FromMilliseconds(500)));
        Assert.That(configuration.HitDelay, Is.EqualTo(TimeSpan.FromMilliseconds(500)));
    }

    /// <summary>
    /// Tests the health which is restored by drain life when a monster is hit.
    /// </summary>
    /// <param name="useDefault">If set to <c>true</c>, the default configuration is used.</param>
    /// <param name="energyDivisor">The energy divisor.</param>
    /// <param name="expected">The expected restored health.</param>
    [TestCase(true, 0f, 24f)] // (300 / 15) + (10 / 2.5)
    [TestCase(false, 30f, 14f)]
    [TestCase(false, 0f, 4f)]
    public async Task DrainLifeRestoresConfiguredHealthAsync(bool useDefault, float energyDivisor, float expected)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;
        attributes.AddElement(new SimpleElement(300 - attributes[Stats.TotalEnergy], AggregateType.AddRaw), Stats.TotalEnergy);
        attributes.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.MaximumHealth);
        attributes[Stats.CurrentHealth] = 1;
        var targetAttributes = new Mock<IAttributeSystem>();
        targetAttributes.Setup(a => a[Stats.Level]).Returns(10);
        var target = new Mock<IAttackable>();
        target.Setup(t => t.Attributes).Returns(targetAttributes.Object);
        var plugIn = new DrainLifeSkillPlugIn();
        if (!useDefault)
        {
            plugIn.Configuration = new DrainLifeSkillConfiguration { MonsterEnergyDivisor = energyDivisor };
        }

        await plugIn.AfterTargetGotAttackedAsync(player, target.Object, new SkillEntry { Skill = CreateSkill(214) }, default, new HitInfo(100, 0, DamageAttributes.Undefined)).ConfigureAwait(false);

        Assert.That(attributes[Stats.CurrentHealth], Is.EqualTo(1 + expected).Within(0.001));
    }

    /// <summary>
    /// Tests that the range and the number of additional targets are configurable, and that Phoenix Shot keeps its smaller range by default.
    /// </summary>
    /// <param name="isPhoenixShot">If set to <c>true</c>, phoenix shot is tested instead of dragon roar.</param>
    /// <param name="range">The configured range; <c>null</c> to use the default configuration.</param>
    /// <param name="maximumTargets">The configured maximum number of additional targets.</param>
    /// <param name="expectedHits">The expected number of additionally hit monsters.</param>
    [TestCase(false, null, 0, 3)]
    [TestCase(true, null, 0, 2)]
    [TestCase(false, 5, 7, 5)]
    [TestCase(false, 5, 1, 1)]
    public async Task DragonRoarHitsConfiguredTargetsAsync(bool isPhoenixShot, int? range, int maximumTargets, int expectedHits)
    {
        var player = await CreatePlayerOnMapAsync().ConfigureAwait(false);
        var target = await AddMonsterAsync(player, new Point(110, 100)).ConfigureAwait(false);
        var others = new List<Monster>();
        for (byte distance = 1; distance <= 5; distance++)
        {
            others.Add(await AddMonsterAsync(player, new Point((byte)(110 + distance), 100)).ConfigureAwait(false));
        }

        var plugIn = isPhoenixShot ? new PhoenixShotSkillPlugIn() : new DragonRoarSkillPlugIn();
        if (range is { } configuredRange)
        {
            plugIn.Configuration = new DragonRoarSkillConfiguration { Range = configuredRange, MaximumAdditionalTargets = maximumTargets, GuaranteedAdditionalTargets = 100 };
        }

        await plugIn.AfterTargetGotAttackedAsync(player, target, new SkillEntry { Skill = CreateSkill(264) }, target.Position, null).ConfigureAwait(false);

        Assert.That(others.Count(WasHit), Is.EqualTo(expectedHits));
        Assert.That(WasHit(target), Is.False);
    }

    /// <summary>
    /// Tests that the range of the next chain lightning target is configurable.
    /// </summary>
    /// <param name="range">The configured range; <c>null</c> to use the default configuration.</param>
    /// <param name="jumpDelay">The jump delay in milliseconds. A negative one must not prevent the hits.</param>
    /// <param name="isOtherHit">If set to <c>true</c>, the monster at a distance of 3 is expected to be hit.</param>
    [TestCase(null, 10, false)]
    [TestCase(3, 10, true)]
    [TestCase(3, -10, true)]
    public async Task ChainLightningUsesConfiguredRangeAsync(int? range, int jumpDelay, bool isOtherHit)
    {
        var player = await CreatePlayerOnMapAsync().ConfigureAwait(false);
        var target = await AddMonsterAsync(player, new Point(110, 100)).ConfigureAwait(false);
        var other = await AddMonsterAsync(player, new Point(113, 100)).ConfigureAwait(false);
        var configuration = new ChainLightningSkillConfiguration { JumpDelay = TimeSpan.FromMilliseconds(jumpDelay) };
        if (range is { } configuredRange)
        {
            configuration.JumpRange = configuredRange;
        }

        var plugIn = new ChainLightningSkillPlugIn { Configuration = configuration };
        await plugIn.AfterTargetGotAttackedAsync(player, target, new SkillEntry { Skill = CreateSkill(215) }, target.Position, null).ConfigureAwait(false);
        await Task.Delay(500).ConfigureAwait(false);

        Assert.That(WasHit(other), Is.EqualTo(isOtherHit));
    }

    /// <summary>
    /// Tests the costs which nearby party members pay when electric spike hits, by using the skill.
    /// </summary>
    /// <param name="healthCost">The configured health cost in percent, or <c>null</c> for the default configuration.</param>
    /// <param name="hasTarget">If set to <c>true</c>, a monster is in range.</param>
    /// <param name="useSettings">If set to <c>true</c>, the skill has settings which are not the default ones.</param>
    /// <param name="expectedHealth">The expected remaining health.</param>
    /// <param name="expectedMana">The expected remaining mana.</param>
    [TestCase(null, true, true, 80, 95)]
    [TestCase(null, true, false, 80, 95)]
    [TestCase(50, true, true, 50, 100)]
    [TestCase(100, true, true, 1, 100)]
    [TestCase(null, false, true, 100, 100)]
    public async Task ElectricSpikeCostsOfPartyMembersAsync(int? healthCost, bool hasTarget, bool useSettings, int expectedHealth, int expectedMana)
    {
        var player = await CreatePlayerOnMapAsync().ConfigureAwait(false);
        player.GameContext.PlugInManager.RegisterPlugIn<IAreaSkillPerformedPlugIn, ElectricSpikeSkillPlugIn>();
        if (healthCost is { } configuredCost)
        {
            var plugIn = (ElectricSpikeSkillPlugIn)player.GameContext.PlugInManager.GetStrategy<short, IAreaSkillPerformedPlugIn>(65)!;
            plugIn.Configuration = new ElectricSpikeSkillConfiguration { HealthCostPercent = configuredCost, ManaCostPercent = 0 };
        }

        var member = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        var party = new Party(new PartyManager(5, new NullLogger<Party>()), 5, new NullLogger<Party>());
        await party.AddAsync(player).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);
        await member.AddObserverAsync(player).ConfigureAwait(false);
        player.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.NearbyPartyMemberCount);
        foreach (var maximum in new[] { Stats.MaximumHealth, Stats.MaximumMana })
        {
            member.Attributes!.AddElement(new SimpleElement(1000, AggregateType.AddRaw), maximum);
        }

        member.Attributes![Stats.CurrentHealth] = 100;
        member.Attributes[Stats.CurrentMana] = 100;
        if (hasTarget)
        {
            await AddMonsterAsync(player, new Point(102, 100)).ConfigureAwait(false);
        }

        var skill = CreateSkill(65);
        skill.SkillType = SkillType.AreaSkillAutomaticHits;
        skill.Range = 10;
        skill.AreaSkillSettings = useSettings ? new AreaSkillSettings { MinimumNumberOfHitsPerTarget = 1, MaximumNumberOfHitsPerTarget = 1, HitChancePerDistanceMultiplier = 1, DelayPerOneDistance = TimeSpan.FromMilliseconds(10) } : null;
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);

        await new AreaSkillAttackAction().AttackAsync(player, 0, 65, new Point(102, 100), 0).ConfigureAwait(false);

        Assert.That(member.Attributes[Stats.CurrentHealth], Is.EqualTo(expectedHealth).Within(0.001));
        Assert.That(member.Attributes[Stats.CurrentMana], Is.EqualTo(expectedMana).Within(0.001));
    }

    private static bool WasHit(Monster monster) => monster.Attributes[Stats.CurrentHealth] < MonsterHealth;

    private static async ValueTask<Player> CreatePlayerOnMapAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Position = PlayerPosition;
        foreach (var damage in new[] { Stats.MinimumPhysBaseDmg, Stats.MaximumPhysBaseDmg, Stats.AttackRatePvm })
        {
            player.Attributes!.AddElement(new SimpleElement(1000, AggregateType.AddRaw), damage);
        }

        return player;
    }

    private static async ValueTask<Monster> AddMonsterAsync(Player player, Point position)
    {
        // An own id: definitions are equal by id, and the monster stats are cached per definition across tests.
        var definition = new Persistence.BasicModel.MonsterDefinition { Id = Guid.NewGuid(), ObjectKind = NpcObjectKind.Monster };
        definition.Attributes.Add(new Persistence.BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = MonsterHealth });
        var map = player.CurrentMap!;
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = definition,
            GameMap = map.Definition,
            X1 = position.X,
            Y1 = position.Y,
            X2 = position.X,
            Y2 = position.Y,
            Quantity = 1,
        };
        var monster = new Monster(spawnArea, definition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, player.GameContext.PlugInManager, player.GameContext.PathFinderPool);
        monster.Initialize();
        monster.Attributes[Stats.CurrentHealth] = MonsterHealth;
        await map.AddAsync(monster).ConfigureAwait(false);
        return monster;
    }

    private static Skill CreateSkill(short number)
    {
        var skill = new Mock<Skill>();
        skill.SetupAllProperties();
        skill.Setup(s => s.AttributeRelationships).Returns(new List<AttributeRelationship>());
        skill.Setup(s => s.Requirements).Returns(new List<DataModel.Configuration.Items.AttributeRequirement>());
        skill.Setup(s => s.ConsumeRequirements).Returns(new List<DataModel.Configuration.Items.AttributeRequirement>());
        skill.Object.Number = number;
        skill.Object.DamageType = DamageType.Physical;
        skill.Object.NumberOfHitsPerAttack = 1;
        return skill.Object;
    }
}
