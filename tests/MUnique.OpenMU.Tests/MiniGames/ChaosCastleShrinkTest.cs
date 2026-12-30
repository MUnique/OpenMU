// <copyright file="ChaosCastleShrinkTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.MiniGames;

using System.Reflection;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.MiniGames;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests what happens to the monsters of the Chaos Castle, when the ground gets smaller.
/// </summary>
[TestFixture]
public class ChaosCastleShrinkTest
{
    private static readonly Point WalkStart = new(27, 90);

    /// <summary>
    /// The outer ring of the castle, which falls first. The monster of the tests walks into its left side.
    /// </summary>
    private static readonly (byte StartX, byte StartY, byte EndX, byte EndY)[] FirstRing =
    [
        (23, 75, 44, 76),
        (43, 77, 44, 108),
        (23, 107, 42, 108),
        (23, 77, 24, 106),
    ];

    /// <summary>
    /// Tests that a monster which was already on its way to a tile which falls, doesn't stay there without ground.
    /// The players can't target it there, so the game couldn't be won anymore.
    /// </summary>
    [Test]
    public async Task WalkingMonsterReturnsToTheGroundAsync()
    {
        var (game, monster) = await StartGameWithMonsterAsync().ConfigureAwait(false);
        await using var gameDisposing = game;
        await WalkIntoFirstRingAsync(monster).ConfigureAwait(false);

        await DropFirstRingAsync(game).ConfigureAwait(false);
        Assert.That(IsOnGround(game, monster), Is.True, "The monster must not have reached the ring yet.");

        await WaitForAsync(() => !IsOnGround(game, monster)).ConfigureAwait(false);
        Assert.That(IsOnGround(game, monster), Is.False, "The monster must have walked into the ring.");

        await WaitForAsync(() => !monster.IsWalking && IsOnGround(game, monster)).ConfigureAwait(false);
        Assert.That(IsOnGround(game, monster), Is.True);
    }

    /// <summary>
    /// Tests that a monster on the remaining ground stays where it is.
    /// </summary>
    [Test]
    public async Task MonsterOnTheGroundIsNotMovedAsync()
    {
        var (game, monster) = await StartGameWithMonsterAsync().ConfigureAwait(false);
        await using var gameDisposing = game;

        await DropFirstRingAsync(game).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromSeconds(2.5)).ConfigureAwait(false);

        Assert.That(monster.Position, Is.EqualTo(WalkStart));
    }

    private static bool IsOnGround(ChaosCastleContext game, Monster monster)
    {
        var position = monster.Position;
        return game.Map.Terrain.WalkMap[position.X, position.Y];
    }

    private static async ValueTask WalkIntoFirstRingAsync(Monster monster)
    {
        var steps = Enumerable.Range(1, 4)
            .Select(i => new WalkingStep
            {
                From = new Point((byte)(WalkStart.X - i + 1), WalkStart.Y),
                To = new Point((byte)(WalkStart.X - i), WalkStart.Y),
                Direction = Direction.West,
            })
            .ToArray();
        await monster.WalkToAsync(steps[^1].To, steps).ConfigureAwait(false);
    }

    private static async ValueTask DropFirstRingAsync(ChaosCastleContext game)
    {
        var changeEvent = new BasicModel.MiniGameChangeEvent { Index = 1 };
        foreach (var (startX, startY, endX, endY) in FirstRing)
        {
            changeEvent.TerrainChanges.Add(new BasicModel.MiniGameTerrainChange
            {
                TerrainAttribute = TerrainAttributeType.NoGround,
                SetTerrainAttribute = true,
                StartX = startX,
                StartY = startY,
                EndX = endX,
                EndY = endY,
            });

            for (int x = startX; x <= endX; x++)
            {
                for (int y = startY; y <= endY; y++)
                {
                    game.Map.Terrain.ApplyTerrainAttribute((byte)x, (byte)y, TerrainAttributeType.NoGround, true);
                }
            }
        }

        await InvokeAsync(game, "OnTerrainChangedAsync", changeEvent).ConfigureAwait(false);
    }

    private static async ValueTask<(ChaosCastleContext Game, Monster Monster)> StartGameWithMonsterAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.IsAlive = true;
        var gameContext = player.GameContext;

        // A unique id, because the attributes of monster definitions are cached by their id.
        var monsterDefinition = new BasicModel.MonsterDefinition
        {
            Id = Guid.NewGuid(),
            ObjectKind = NpcObjectKind.Monster,
            MoveDelay = TimeSpan.FromMilliseconds(300),
        };
        monsterDefinition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 100 });
        var mapDefinition = new BasicModel.GameMapDefinition { Number = 18 };
        var spawnArea = new BasicModel.MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = mapDefinition,
            X1 = WalkStart.X,
            X2 = WalkStart.X,
            Y1 = WalkStart.Y,
            Y2 = WalkStart.Y,
            Quantity = 1,
        };
        mapDefinition.MonsterSpawns.Add(spawnArea);

        Monster? monster = null;
        var mapInitializer = new Mock<IMapInitializer>();
        mapInitializer.Setup(m => m.CreateGameMap(It.IsAny<GameMapDefinition>()))
            .Returns<GameMapDefinition>(map => new GameMap(map, TimeSpan.FromMinutes(1), 16));
        mapInitializer.Setup(m => m.InitializeSpawnAsync(It.IsAny<int>(), It.IsAny<GameMap>(), spawnArea, It.IsAny<IEventStateProvider?>(), It.IsAny<IDropGenerator?>()))
            .Returns<int, GameMap, MonsterSpawnArea, IEventStateProvider?, IDropGenerator?>(async (_, map, area, _, dropGenerator) =>
            {
                monster = new Monster(area, monsterDefinition, map, dropGenerator!, new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool);
                monster.Initialize();
                await map.AddAsync(monster).ConfigureAwait(false);
                return monster;
            });

        var definition = new BasicModel.MiniGameDefinition
        {
            Type = MiniGameType.ChaosCastle,
            Entrance = new BasicModel.ExitGate { Map = mapDefinition },
            MaximumPlayerCount = 70,
            EnterDuration = TimeSpan.FromHours(1),
            GameDuration = TimeSpan.FromMinutes(5),
            ExitDuration = TimeSpan.FromMinutes(1),
        };
        var game = new ChaosCastleContext(new MiniGameMapKey(0, 0, string.Empty), definition, gameContext, mapInitializer.Object);
        Assert.That(await game.TryEnterAsync(player).ConfigureAwait(false), Is.EqualTo(EnterResult.Success));
        await InvokeAsync(game, "OnGameStartAsync", new List<Player> { player }).ConfigureAwait(false);
        Assert.That(monster, Is.Not.Null);
        return (game, monster!);
    }

    private static ValueTask InvokeAsync(ChaosCastleContext game, string methodName, object argument)
    {
        var method = typeof(ChaosCastleContext).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (ValueTask)method.Invoke(game, [argument])!;
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20).ConfigureAwait(false);
        }
    }
}
