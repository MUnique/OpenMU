// <copyright file="ChaosCastleExplosionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.MiniGames;

using System.Reflection;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Tests.QuestScenarios;

/// <summary>
/// Tests how far the explosion of a died monster pushes the players in the Chaos Castle, by default and with a configuration.
/// </summary>
[TestFixture]
public class ChaosCastleExplosionTest
{
    private const int Repetitions = 500;

    private static readonly Point Explosion = new(100, 100);

    /// <summary>
    /// Tests that the players are pushed away from the explosion by the values of the original game, which are the
    /// default of the configuration, but not further than the limit of their distance to it.
    /// </summary>
    /// <param name="offsetX">The x offset of the player to the explosion.</param>
    /// <param name="offsetY">The y offset of the player to the explosion.</param>
    /// <param name="maximumPush">The maximum number of coordinates, by which the player is pushed on each axis.</param>
    [TestCase(1, 0, 4)]
    [TestCase(1, 1, 4)]
    [TestCase(2, 2, 3)]
    [TestCase(3, 1, 1)]
    public async Task PushIsLimitedByDefaultAsync(int offsetX, int offsetY, int maximumPush)
    {
        await this.AssertPushIsLimitedAsync(offsetX, offsetY, maximumPush, new ChaosCastleExplosionConfiguration()).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that a server operator can lower the push with the configuration of the plug-in.
    /// </summary>
    /// <param name="offsetX">The x offset of the player to the explosion.</param>
    /// <param name="offsetY">The y offset of the player to the explosion.</param>
    /// <param name="maximumPush">The maximum number of coordinates, by which the player is pushed on each axis.</param>
    [TestCase(1, 0, 2)]
    [TestCase(1, 1, 2)]
    [TestCase(2, 2, 1)]
    [TestCase(3, 1, 1)]
    public async Task PushIsLimitedByConfigurationAsync(int offsetX, int offsetY, int maximumPush)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var configuration = new ChaosCastleExplosionConfiguration
        {
            Push0Min = 0,
            Push0Max = 2,
            Push1Min = 0,
            Push1Max = 2,
            Push2Min = 0,
            Push2Max = 1,
            Push3Min = 0,
            Push3Max = 1,
        };
        player.GameContext.FeaturePlugIns.AddPlugIn(new ChaosCastleExplosionFeaturePlugIn { Configuration = configuration }, true);

        var configured = ChaosCastleExplosionFeaturePlugIn.GetConfiguration(player.GameContext);

        Assert.That(configured, Is.SameAs(configuration));
        await this.AssertPushIsLimitedAsync(offsetX, offsetY, maximumPush, configured, player).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that the configuration without the plug-in is the one of the original game: 50 % and the default pushes.
    /// </summary>
    [Test]
    public void ConfigurationWithoutPlugInIsTheDefault()
    {
        var gameContext = PlayerTestHelper.CreatePlayerAsync().AsTask().GetAwaiter().GetResult().GameContext;

        var configuration = ChaosCastleExplosionFeaturePlugIn.GetConfiguration(gameContext);

        Assert.That(configuration.ExplosionChancePercent, Is.EqualTo(50));
        Assert.That(configuration.GetPush(0), Is.EqualTo((3, 4)));
        Assert.That(configuration.GetPush(1), Is.EqualTo((3, 4)));
        Assert.That(configuration.GetPush(2), Is.EqualTo((2, 3)));
        Assert.That(configuration.GetPush(3), Is.EqualTo((0, 1)));
    }

    /// <summary>
    /// Tests that a maximum lower than its minimum doesn't break the push.
    /// </summary>
    [Test]
    public void PushMaximumIsNeverLowerThanMinimum()
    {
        var configuration = new ChaosCastleExplosionConfiguration { Push2Min = 3, Push2Max = 1 };

        Assert.That(configuration.GetPush(2), Is.EqualTo((3, 3)));
    }

    private async Task AssertPushIsLimitedAsync(int offsetX, int offsetY, int maximumPush, ChaosCastleExplosionConfiguration configuration, Player? existingPlayer = null)
    {
        var player = existingPlayer ?? await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await using var game = CreateGame(player.GameContext);
        player.IsAlive = true;
        player.CurrentMap = game.Map;
        await game.Map.AddAsync(player).ConfigureAwait(false);
        var start = new Point((byte)(Explosion.X + offsetX), (byte)(Explosion.Y + offsetY));
        var explode = typeof(ChaosCastleContext).GetMethod("MovePlayerByExplosionAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var longestPush = 0;
        for (var i = 0; i < Repetitions; i++)
        {
            await player.MoveAsync(start).ConfigureAwait(false);
            await ((ValueTask)explode.Invoke(game, new object[] { player, Explosion, configuration })!).ConfigureAwait(false);

            var pushX = player.Position.X - start.X;
            var pushY = player.Position.Y - start.Y;
            Assert.That(pushX, Is.LessThanOrEqualTo(maximumPush));
            Assert.That(pushY, Is.LessThanOrEqualTo(maximumPush));

            // On an axis on which the player is level with the explosion, the direction is random.
            if (offsetX != 0)
            {
                Assert.That(pushX, Is.GreaterThanOrEqualTo(0));
            }

            if (offsetY != 0)
            {
                Assert.That(pushY, Is.GreaterThanOrEqualTo(0));
            }

            longestPush = Math.Max(longestPush, Math.Max(Math.Abs(pushX), Math.Abs(pushY)));
        }

        Assert.That(longestPush, Is.EqualTo(maximumPush));
    }

    private static ChaosCastleContext CreateGame(IGameContext gameContext)
    {
        var definitionMock = new Mock<MiniGameDefinition>();
        definitionMock.SetupGet(d => d.Rewards).Returns(new List<MiniGameReward>());
        definitionMock.SetupGet(d => d.SpawnWaves).Returns(new List<MiniGameSpawnWave>());
        definitionMock.SetupGet(d => d.ChangeEvents).Returns(new List<MiniGameChangeEvent>());
        definitionMock.SetupGet(d => d.Entrance).Returns(new ExitGate { Map = gameContext.Configuration.Maps.First(m => m.Number == 0) });
        var definition = definitionMock.Object;
        definition.Type = MiniGameType.ChaosCastle;
        definition.EnterDuration = TimeSpan.FromMinutes(1);
        definition.GameDuration = TimeSpan.FromMinutes(5);
        definition.ExitDuration = TimeSpan.FromMinutes(1);

        var mapInitializerMock = new Mock<IMapInitializer>();
        mapInitializerMock.Setup(m => m.CreateGameMap(It.IsAny<GameMapDefinition>()))
            .Returns<GameMapDefinition>(map => new GameMap(map, TimeSpan.FromMinutes(1), 16));
        return new ChaosCastleContext(new MiniGameMapKey(0, 0, string.Empty), definition, gameContext, mapInitializerMock.Object, new SeededRandomizer(42));
    }
}
