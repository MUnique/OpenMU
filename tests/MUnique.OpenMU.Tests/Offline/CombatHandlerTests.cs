// <copyright file="CombatHandlerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Offline;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameServer.RemoteView.MuHelper;
using MUnique.OpenMU.Pathfinding;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;

/// <summary>
/// Tests for <see cref="CombatHandler"/>.
/// </summary>
[TestFixture]
public class CombatHandlerTests
{
    private IGameContext _gameContext = null!;
    private readonly Point _origin = new(100, 100);

    /// <summary>
    /// Sets up a fresh game context before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._gameContext = GameContextTestHelper.CreateGameContext();
    }

    /// <summary>
    /// Tests that <see cref="CombatHandler.PerformAttackAsync"/> moves closer to the target if out of range.
    /// </summary>
    [Test]
    public async ValueTask PerformAttackAsync_MovesCloserToTargetAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;

        var monster = await this.CreateMonsterAsync(new Point(105, 105)).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);

        var config = new MuHelperSettings { HuntingRange = 10 };
        player.HuntingOrigin = this._origin;
        var movementHandler = new MovementHandler(player, config);

        var handler = new CombatHandler(player, config, movementHandler);

        // Act
        // The first call only acquires the target and turns towards it: a fresh target gets a small
        // randomized human-like reaction delay (up to 900 ms) before the bot engages, so we call
        // again after the delay has certainly elapsed.
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await Task.Delay(1000).ConfigureAwait(false);
        await handler.PerformAttackAsync().ConfigureAwait(false);

        // Assert
        // Should have initiated a walk closer to the monster
        Assert.That(player.IsWalking, Is.True);
    }

    /// <summary>
    /// Tests that <see cref="CombatHandler.PerformAttackAsync"/> does not pick a monster summoned by a
    /// player as its target: it belongs to its owner, and hitting it grants the owner self-defense
    /// against the attacker.
    /// </summary>
    [Test]
    public async ValueTask PerformAttackAsync_IgnoresSummonedMonsterAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;

        var owner = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var summon = await this.CreateMonsterAsync(new Point(105, 105), new SummonedMonsterIntelligence(owner)).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(summon).ConfigureAwait(false);

        var config = new MuHelperSettings { HuntingRange = 10 };
        player.HuntingOrigin = this._origin;
        var movementHandler = new MovementHandler(player, config);

        var handler = new CombatHandler(player, config, movementHandler);

        // Act
        // Same timing as in PerformAttackAsync_MovesCloserToTargetAsync, which walks towards a regular
        // monster at the same spot.
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await Task.Delay(1000).ConfigureAwait(false);
        await handler.PerformAttackAsync().ConfigureAwait(false);

        // Assert
        Assert.That(summon.SummonedBy, Is.SameAs(owner));
        Assert.That(player.IsWalking, Is.False);
        Assert.That(summon.Attributes[Stats.CurrentHealth], Is.EqualTo(100));
    }

    /// <summary>
    /// Tests that <see cref="CombatHandler.PerformDrainLifeRecoveryAsync"/> uses Drain Life when HP is low.
    /// </summary>
    [Test]
    public async ValueTask PerformDrainLifeRecoveryAsync_UsesDrainLifeWhenLowHpAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;
        player.Attributes![Stats.CurrentHealth] = 10; // Low HP
        player.Attributes[Stats.MaximumHealth] = 100;

        // Place monster slightly away from player so GetDirectionTo doesn't return Undefined
        var monsterPosition = new Point((byte)(this._origin.X + 1), this._origin.Y);
        var monster = await this.CreateMonsterAsync(monsterPosition).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);

        var config = new MuHelperSettings
        {
            UseDrainLife = true,
            HealThresholdPercent = 50,
            HuntingRange = 10
        };

        // Add Drain Life skill to player
        var drainSkill = new TestSkill
        {
            Number = 214,
        };
        await player.SkillList!.AddLearnedSkillAsync(drainSkill).ConfigureAwait(false);

        player.HuntingOrigin = this._origin;
        var movementHandler = new MovementHandler(player, config);

        var handler = new CombatHandler(player, config, movementHandler);

        // Act
        await handler.PerformDrainLifeRecoveryAsync().ConfigureAwait(false);

        // Assert
        // We verify that rotation was updated, which happens during ExecuteAttackAsync
        Assert.That(player.Rotation, Is.Not.EqualTo(default(Direction)));
    }

    /// <summary>
    /// Tests that <see cref="CombatHandler.IsSafeTarget"/> lets a fresh level-1 character engage a
    /// monster a few levels above it: without the level headroom every monster is above the fresh
    /// bot's effective level, so it could never acquire a target and just wandered.
    /// </summary>
    [Test]
    public async ValueTask IsSafeTarget_LevelOnePlayer_MayEngageLevelSixMonster()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.Level] = 1;
        await player.SkillList!.AddLearnedSkillAsync(new TestSkill { AttackDamage = 20 }).ConfigureAwait(false);

        var monster = await this.CreateMonsterAsync(default, 6, 2, 2, 5, 300, 28).ConfigureAwait(false);

        Assert.That(CombatHandler.IsSafeTarget(player, monster.Definition), Is.True);
    }

    /// <summary>
    /// Tests that the level headroom of <see cref="CombatHandler.IsSafeTarget"/> does not open the
    /// floodgates: a level-1 character still rejects a monster far above its tier.
    /// </summary>
    [Test]
    public async ValueTask IsSafeTarget_LevelOnePlayer_RejectsLevelThirtyMonster()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.Level] = 1;

        var monster = await this.CreateMonsterAsync(default, 30, 2, 2, 5, 300, 28).ConfigureAwait(false);

        Assert.That(CombatHandler.IsSafeTarget(player, monster.Definition), Is.False);
    }

    /// <summary>
    /// Tests that a configured skill whose requirements aren't fulfilled, e.g. a castle siege skill outside of
    /// the siege, is neither used nor keeps the player from the basic attack when this fallback is configured.
    /// </summary>
    /// <param name="useCombo">If set to <c>true</c>, the skills are configured as combo.</param>
    /// <param name="fallbackBasicAttack">If set to <c>true</c>, the basic attack is configured as fallback.</param>
    /// <param name="skillType">The type of the skills.</param>
    [TestCase(false, true, SkillType.DirectHit)]
    [TestCase(false, false, SkillType.DirectHit)]
    [TestCase(false, false, SkillType.AreaSkillAutomaticHits)]
    [TestCase(true, true, SkillType.DirectHit)]
    [TestCase(true, false, SkillType.AreaSkillAutomaticHits)]
    public async ValueTask PerformAttackAsync_SkillWithUnfulfilledRequirementAsync(bool useCombo, bool fallbackBasicAttack, SkillType skillType)
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;
        var monster = await this.CreateMonsterAsync(new Point((byte)(this._origin.X + 1), this._origin.Y)).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);
        var initialHealth = monster.Attributes[Stats.CurrentHealth];
        short[] skillNumbers = [44, 67, 74];
        foreach (var number in skillNumbers)
        {
            var skill = new TestSkill { Number = number, SkillType = skillType, DamageType = DamageType.Physical, AttackDamage = 50 };
            skill.Requirements.Add(new AttributeRequirement { Attribute = Stats.IsSiegeOccupant, MinimumValue = 1 });
            await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        }

        var config = new MuHelperSettings
        {
            HuntingRange = 10,
            BasicSkillId = skillNumbers[0],
            ActivationSkill1Id = skillNumbers[1],
            ActivationSkill2Id = skillNumbers[2],
            UseCombo = useCombo,
            FallbackBasicAttack = fallbackBasicAttack,
        };
        player.HuntingOrigin = this._origin;
        var handler = new CombatHandler(player, config, new MovementHandler(player, config));

        // Act
        // The basic attacks can miss.
        for (var i = 0; i < 200 && monster.Attributes[Stats.CurrentHealth] >= initialHealth; i++)
        {
            await handler.PerformAttackAsync().ConfigureAwait(false);
        }

        // Assert
        Assert.That(monster.Attributes[Stats.CurrentHealth], fallbackBasicAttack ? Is.LessThan(initialHealth) : Is.EqualTo(initialHealth));
    }

    /// <summary>
    /// Tests that the range of a skill whose requirements aren't fulfilled isn't used for the basic attack which replaces it.
    /// </summary>
    /// <param name="useCombo">If set to <c>true</c>, the skills are configured as combo.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask PerformAttackAsync_IgnoresRangeOfSkillWithUnfulfilledRequirementAsync(bool useCombo)
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;
        var monster = await this.CreateMonsterAsync(new Point((byte)(this._origin.X + 5), this._origin.Y)).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);
        var initialHealth = monster.Attributes[Stats.CurrentHealth];
        short[] skillNumbers = [45, 73, 74];
        foreach (var number in skillNumbers)
        {
            var skill = new TestSkill { Number = number, Range = 6 };
            skill.Requirements.Add(new AttributeRequirement { Attribute = Stats.IsSiegeOccupant, MinimumValue = 1 });
            await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        }

        var config = new MuHelperSettings
        {
            HuntingRange = 10,
            BasicSkillId = skillNumbers[0],
            ActivationSkill1Id = skillNumbers[1],
            ActivationSkill2Id = skillNumbers[2],
            UseCombo = useCombo,
            FallbackBasicAttack = true,
        };
        player.HuntingOrigin = this._origin;
        var handler = new CombatHandler(player, config, new MovementHandler(player, config));

        // Act
        await handler.PerformAttackAsync().ConfigureAwait(false);

        // Assert
        Assert.That(player.IsWalking, Is.True);
        Assert.That(monster.Attributes[Stats.CurrentHealth], Is.EqualTo(initialHealth));
    }

    private async ValueTask<OfflinePlayer> CreateOfflinePlayerAsync()
    {
        return await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
    }

    private async ValueTask<Monster> CreateMonsterAsync(Point position, INpcIntelligence? intelligence = null)
    {
        return await this.CreateMonsterAsync(position, 6, minDamage: 2, maxDamage: 2, defense: 5, health: 300, attackRate: 28, intelligence).ConfigureAwait(false);
    }

    private async ValueTask<Monster> CreateMonsterAsync(Point position, int level, float minDamage, float maxDamage, float defense, float health, float attackRate, INpcIntelligence? intelligence = null)
    {
        var monsterDefinition = new MonsterDefinition
        {
            Id = Guid.NewGuid(),
            ObjectKind = NpcObjectKind.Monster,
        };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.Level, Value = level });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MinimumPhysBaseDmg, Value = minDamage });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumPhysBaseDmg, Value = maxDamage });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.DefenseBase, Value = defense });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = health });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.AttackRatePvm, Value = attackRate });

        var map = await this._gameContext.GetMapAsync(0).ConfigureAwait(false)!;
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map!.Definition,
            X1 = position.X,
            Y1 = position.Y,
            X2 = position.X,
            Y2 = position.Y,
            Quantity = 1,
        };

        var monster = new Monster(
            spawnArea,
            monsterDefinition,
            map,
            NullDropGenerator.Instance,
            intelligence ?? new Mock<INpcIntelligence>().Object,
            this._gameContext.PlugInManager,
            this._gameContext.PathFinderPool);

        monster.Initialize();
        monster.Attributes[Stats.CurrentHealth] = 100;

        return monster;
    }

    private class TestSkill : Skill
    {
        public TestSkill()
        {
            this.Requirements = new List<AttributeRequirement>();
            this.ConsumeRequirements = new List<AttributeRequirement>();
            this.Range = 1;
            this.SkillType = SkillType.DirectHit;
            this.DamageType = DamageType.Curse;
        }
    }
}
