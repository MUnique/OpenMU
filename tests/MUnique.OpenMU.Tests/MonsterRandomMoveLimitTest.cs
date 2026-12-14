// <copyright file="MonsterRandomMoveLimitTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns.InvasionEvents;
using MUnique.OpenMU.Pathfinding;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;

/// <summary>
/// Tests that the random moves of a <see cref="Monster"/> keep it near its spawn area, when they are limited.
/// </summary>
[TestFixture]
public class MonsterRandomMoveLimitTest
{
    private const byte MoveRange = 3;

    /// <summary>
    /// Tests that the random moves aren't limited by default, so that monsters wander freely like in the original game.
    /// </summary>
    [Test]
    public async ValueTask RandomMovesAreNotLimitedByDefaultAsync()
    {
        var monster = await CreateMonsterAsync(100, 100, 100, 100, limitRandomMoves: null).ConfigureAwait(false);
        monster.Position = new Point(110, 100);

        Assert.That(new GameConfiguration().LimitMonsterRandomMovesToSpawnArea, Is.False);
        Assert.That(monster.LimitRandomMovesToSpawnArea, Is.False);
        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(104, 100)), Is.True);
        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(112, 100)), Is.True);
    }

    /// <summary>
    /// Tests that a monster may wander anywhere within its move range around its spawn point.
    /// </summary>
    /// <param name="x">The x coordinate of the target.</param>
    /// <param name="y">The y coordinate of the target.</param>
    [TestCase(100, 100)]
    [TestCase(103, 100)]
    [TestCase(97, 103)]
    public async ValueTask TargetWithinMoveRangeOfSpawnPointIsAllowedAsync(byte x, byte y)
    {
        var monster = await CreateMonsterAsync(100, 100, 100, 100).ConfigureAwait(false);

        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(x, y)), Is.True);
    }

    /// <summary>
    /// Tests that a monster may not wander further than its move range away from its spawn point.
    /// </summary>
    /// <param name="x">The x coordinate of the target.</param>
    /// <param name="y">The y coordinate of the target.</param>
    [TestCase(104, 100)]
    [TestCase(100, 96)]
    [TestCase(110, 110)]
    public async ValueTask TargetBeyondMoveRangeOfSpawnPointIsNotAllowedAsync(byte x, byte y)
    {
        var monster = await CreateMonsterAsync(100, 100, 100, 100).ConfigureAwait(false);

        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(x, y)), Is.False);
    }

    /// <summary>
    /// Tests that the limit is measured from the whole spawn area, not just from a point of it.
    /// </summary>
    [Test]
    public async ValueTask TargetWithinMoveRangeOfSpawnAreaIsAllowedAsync()
    {
        var monster = await CreateMonsterAsync(100, 100, 120, 120).ConfigureAwait(false);

        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(123, 110)), Is.True);
        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(124, 110)), Is.False);
    }

    /// <summary>
    /// Tests that a monster which is already far away from its spawn area,
    /// e.g. after it chased a target, may wander back or sideways (to get around obstacles), but not further away.
    /// </summary>
    [Test]
    public async ValueTask MonsterFarAwayMayNotMoveFurtherAwayAsync()
    {
        var monster = await CreateMonsterAsync(100, 100, 100, 100).ConfigureAwait(false);
        monster.Position = new Point(110, 100);

        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(108, 100)), Is.True);
        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(110, 102)), Is.True);
        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(112, 100)), Is.False);
        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(111, 103)), Is.False);
    }

    /// <summary>
    /// Tests that a summoned monster isn't limited, because it follows its owner.
    /// </summary>
    [Test]
    public async ValueTask SummonedMonsterIsNotLimitedAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var owner = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var monster = await CreateMonsterAsync(100, 100, 100, 100, new SummonedMonsterIntelligence(owner), gameContext).ConfigureAwait(false);

        Assert.That(monster.IsAllowedRandomMoveTarget(new Point(120, 120)), Is.True);
    }

    /// <summary>
    /// Tests that the monsters of an invasion take the limit from the game configuration, like the monsters of the maps.
    /// </summary>
    /// <param name="limit">The configured value of <see cref="GameConfiguration.LimitMonsterRandomMovesToSpawnArea"/>.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask InvasionMonstersFollowTheConfigurationAsync(bool limit)
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        gameContext.Configuration.LimitMonsterRandomMovesToSpawnArea = limit;
        var monsterDefinition = new MonsterDefinition
        {
            Id = Guid.NewGuid(),
            ObjectKind = NpcObjectKind.Monster,
            MoveRange = MoveRange,
        };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 100 });
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false);

        await new TestInvasionPlugIn().CreateMonstersForTestAsync(gameContext, map!, monsterDefinition, new Point(100, 100)).ConfigureAwait(false);

        var monster = map!.GetAttackablesInRange(new Point(100, 100), 0).OfType<Monster>().Single(m => m.Definition == monsterDefinition);
        Assert.That(monster.LimitRandomMovesToSpawnArea, Is.EqualTo(limit));
    }

    /// <summary>
    /// Tests that the map initializer limits the monsters of the maps, but not the ones of mini games and other events.
    /// </summary>
    /// <param name="isEventSpawn">If set to <c>true</c>, the monster is spawned for an event.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask MapInitializerLimitsOnlyMonstersOutsideOfEventsAsync(bool isEventSpawn)
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        gameContext.Configuration.LimitMonsterRandomMovesToSpawnArea = true;
        var monsterDefinition = new MonsterDefinition
        {
            Id = Guid.NewGuid(),
            ObjectKind = NpcObjectKind.Monster,
            MoveRange = MoveRange,
        };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 100 });
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false);
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map!.Definition,
            SpawnTrigger = isEventSpawn ? SpawnTrigger.OnceAtEventStart : SpawnTrigger.Automatic,
            X1 = 100,
            Y1 = 100,
            X2 = 100,
            Y2 = 100,
            Quantity = 1,
        };
        var mapInitializer = new MapInitializer(gameContext.Configuration, NullLogger<MapInitializer>.Instance, NullDropGenerator.Instance, null)
        {
            PlugInManager = gameContext.PlugInManager,
            PathFinderPool = gameContext.PathFinderPool,
        };
        var eventStateProvider = isEventSpawn ? new Mock<IEventStateProvider>().Object : null;

        var npc = await mapInitializer.InitializeSpawnAsync(0, map, spawnArea, eventStateProvider).ConfigureAwait(false);

        Assert.That(npc, Is.InstanceOf<Monster>());
        Assert.That(((Monster)npc!).LimitRandomMovesToSpawnArea, Is.EqualTo(!isEventSpawn));
    }

    private static async ValueTask<Monster> CreateMonsterAsync(byte x1, byte y1, byte x2, byte y2, INpcIntelligence? intelligence = null, IGameContext? gameContext = null, bool? limitRandomMoves = true)
    {
        gameContext ??= GameContextTestHelper.CreateGameContext();
        var monsterDefinition = new MonsterDefinition
        {
            Id = Guid.NewGuid(),
            ObjectKind = NpcObjectKind.Monster,
            MoveRange = MoveRange,
        };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 100 });
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false);
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map!.Definition,
            SpawnTrigger = SpawnTrigger.Automatic,
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Quantity = 1,
        };

        var monster = limitRandomMoves is { } limit
            ? new Monster(spawnArea, monsterDefinition, map, NullDropGenerator.Instance, intelligence ?? new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool) { LimitRandomMovesToSpawnArea = limit }
            : new Monster(spawnArea, monsterDefinition, map, NullDropGenerator.Instance, intelligence ?? new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool);
        monster.Position = new Point(x1, y1);
        return monster;
    }

    /// <summary>
    /// An invasion which exposes the creation of its monsters for the test.
    /// </summary>
    private sealed class TestInvasionPlugIn : BaseInvasionPlugIn<PeriodicInvasionConfiguration>
    {
        public ValueTask CreateMonstersForTestAsync(IGameContext gameContext, GameMap map, MonsterDefinition monsterDefinition, Point position)
            => this.CreateMonstersAsync(gameContext, NullLogger.Instance, map, monsterDefinition, 1, false, position.X, position.Y);
    }
}
