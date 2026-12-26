// <copyright file="MiniGameTestRunTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Runtime.InteropServices;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.PlayerActions.MiniGames;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Tests for the game master's private test runs of mini game events,
/// see <see cref="StartMiniGameTestRunAction"/> and <see cref="TestEventChatCommandPlugIn"/>.
/// </summary>
[TestFixture]
public class MiniGameTestRunTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly List<MiniGameContext> _gamesToDispose = new();

    /// <summary>
    /// Disposes the games, so that their background loops don't leak into other tests.
    /// </summary>
    [TearDown]
    public async Task TearDownAsync()
    {
        foreach (var game in this._gamesToDispose)
        {
            await game.DisposeAsync().ConfigureAwait(false);
        }

        this._gamesToDispose.Clear();
    }

    /// <summary>
    /// Tests the parsing of the delay argument: minutes by default or with 'm', seconds with 's'.
    /// </summary>
    /// <param name="value">The argument value.</param>
    /// <param name="expectedSeconds">The expected delay in seconds, or -1 if the value is invalid.</param>
    [TestCase(null, 120)]
    [TestCase("", 120)]
    [TestCase("2", 120)]
    [TestCase("5m", 300)]
    [TestCase("90s", 90)]
    [TestCase("60", 3600)]
    [TestCase("61", -1)]
    [TestCase("-1", -1)]
    [TestCase("soon", -1)]
    public void ParsesDelay(string? value, int expectedSeconds)
    {
        var valid = TestEventChatCommandPlugIn.TryParseDelay(value, out var delay);

        Assert.That(valid, Is.EqualTo(expectedSeconds >= 0));
        if (valid)
        {
            Assert.That(delay, Is.EqualTo(TimeSpan.FromSeconds(expectedSeconds)));
        }
    }

    /// <summary>
    /// Tests that the entering phase ends one countdown before the requested start,
    /// and that both phases keep their minimum duration.
    /// </summary>
    /// <param name="requestedSeconds">The requested time until the start.</param>
    /// <param name="expectedEnterSeconds">The expected entering phase.</param>
    [TestCase(120, 90)]
    [TestCase(60, 30)]
    [TestCase(10, 30)]
    [TestCase(7200, 3570)]
    public void EnterDurationEndsOneCountdownBeforeTheStart(int requestedSeconds, int expectedEnterSeconds)
    {
        Assert.That(
            StartMiniGameTestRunAction.GetEnterDuration(TimeSpan.FromSeconds(requestedSeconds)),
            Is.EqualTo(TimeSpan.FromSeconds(expectedEnterSeconds)));
    }

    /// <summary>
    /// Tests that the level which matches the character is selected, that an explicit level
    /// overrides the level ranges, and that nothing is selected if no level matches.
    /// </summary>
    /// <param name="characterLevel">The character level.</param>
    /// <param name="requestedLevel">The requested event level, 0 for none.</param>
    /// <param name="expectedLevel">The expected event level, 0 for none.</param>
    [TestCase(100, 0, 1)]
    [TestCase(150, 0, 2)]
    [TestCase(150, 1, 1)]
    [TestCase(10, 0, 0)]
    [TestCase(150, 9, 0)]
    public async Task SelectsEventLevelAsync(int characterLevel, int requestedLevel, int expectedLevel)
    {
        var player = await CreateGameMasterAsync(characterLevel).ConfigureAwait(false);

        var definition = StartMiniGameTestRunAction.SelectDefinition(player, MiniGameType.DevilSquare, requestedLevel > 0 ? (byte)requestedLevel : null);

        Assert.That(definition?.GameLevel ?? 0, Is.EqualTo(expectedLevel));
    }

    /// <summary>
    /// Tests that an unknown event level is refused with a message which names the event.
    /// </summary>
    [Test]
    public async Task UnknownEventLevelIsRefusedAsync()
    {
        var player = await CreateGameMasterAsync(150).ConfigureAwait(false);

        var entered = await new StartMiniGameTestRunAction().TryStartAsync(player, MiniGameType.DevilSquare, 9, TimeSpan.FromMinutes(2)).ConfigureAwait(false);

        Assert.That(entered, Is.False);
        Assert.That(player.CurrentMiniGame, Is.Null);
        var messages = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!);
        messages.Verify(m => m.ShowMessageAsync(It.Is<string>(text => text.Contains("Devil Square has no available level 9")), MessageType.BlueNormal), Times.Once);
    }

    /// <summary>
    /// Tests that the game master enters a private, unannounced test run of the matching
    /// level and is told its level range and start.
    /// </summary>
    [Test]
    public async Task GameMasterEntersPrivateTestRunAsync()
    {
        var player = await CreateGameMasterAsync(150).ConfigureAwait(false);
        var announcements = new RecordingPlugIn();
        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IMiniGameEntranceOpenedPlugIn>(announcements);
        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IMiniGameStartedPlugIn>(announcements);

        var entered = await new StartMiniGameTestRunAction().TryStartAsync(player, MiniGameType.DevilSquare, null, TimeSpan.FromMinutes(2)).ConfigureAwait(false);

        Assert.That(entered, Is.True);
        var game = player.CurrentMiniGame!;
        this._gamesToDispose.Add(game);
        Assert.That(game, Is.InstanceOf<DevilSquareContext>());
        Assert.That(game.Definition, Is.InstanceOf<GameMasterTestRunDefinition>());
        Assert.That(game.Definition.GameLevel, Is.EqualTo(2));
        Assert.That(game.Definition.MapCreationPolicy, Is.EqualTo(MiniGameMapCreationPolicy.OnePerPlayer));
        Assert.That(game.EnterEndsAtUtc - DateTime.UtcNow, Is.InRange(TimeSpan.FromSeconds(80), TimeSpan.FromSeconds(90)));

        // Other players don't find the game: it's not the shared game of the level.
        var source = ((GameMasterTestRunDefinition)game.Definition).Source;
        Assert.That(player.GameContext.MiniGames.TryGetRunningMiniGame(source, null), Is.Null);

        // The test run doesn't count as a running event for the scheduled and forced starts.
        Assert.That(new DevilSquareStartPlugIn().IsEventActive(player.GameContext), Is.False);

        var messages = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!);
        messages.Verify(m => m.ShowMessageAsync(It.Is<string>(text => text.Contains("131-180") && text.Contains("2:00")), MessageType.BlueNormal), Times.Once);

        // The client loads the event map, then the event starts with the game master alone.
        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        Assert.That(player.CurrentMap, Is.SameAs(game.Map));
        await SkipUntilPlayingAsync(game).ConfigureAwait(false);
        Assert.That(announcements.Calls, Is.Empty);
    }

    /// <summary>
    /// Tests that a game master can't start a test run while being in an event.
    /// </summary>
    [Test]
    public async Task GameMasterInEventCantStartTestRunAsync()
    {
        var player = await CreateGameMasterAsync(150).ConfigureAwait(false);
        var action = new StartMiniGameTestRunAction();
        Assert.That(await action.TryStartAsync(player, MiniGameType.DevilSquare, null, TimeSpan.FromMinutes(2)).ConfigureAwait(false), Is.True);
        var game = player.CurrentMiniGame!;
        this._gamesToDispose.Add(game);

        Assert.That(await action.TryStartAsync(player, MiniGameType.DevilSquare, 1, TimeSpan.FromMinutes(2)).ConfigureAwait(false), Is.False);
        Assert.That(player.CurrentMiniGame, Is.SameAs(game));
    }

    private static async ValueTask<Player> CreateGameMasterAsync(int level)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.GameContext.PlugInManager.RegisterPlugIn<IMiniGameContextFactoryPlugIn, DevilSquareContextFactoryPlugIn>();
        player.Attributes![Stats.Level] = level;
        player.SelectedCharacter!.Name = "GameMaster";
        player.IsAlive = true;
        var configuration = player.GameContext.Configuration;
        var map = configuration.Maps.First(m => m.Number == 0);
        map.IsActive = true;
        var definitions = new List<MiniGameDefinition>
        {
            CreateDefinition(map, 1, 15, 130),
            CreateDefinition(map, 2, 131, 180),
        };
        Mock.Get(configuration).Setup(c => c.MiniGameDefinitions).Returns(definitions);
        return player;
    }

    private static MiniGameDefinition CreateDefinition(GameMapDefinition map, byte level, int minimumLevel, int maximumLevel)
    {
        var definitionMock = new Mock<MiniGameDefinition>();
        definitionMock.SetupGet(d => d.Rewards).Returns(new List<MiniGameReward>());
        definitionMock.SetupGet(d => d.SpawnWaves).Returns(new List<MiniGameSpawnWave>());
        definitionMock.SetupGet(d => d.ChangeEvents).Returns(new List<MiniGameChangeEvent>());
        definitionMock.SetupGet(d => d.Entrance).Returns(new ExitGate { Map = map });
        var definition = definitionMock.Object;
        definition.Name = $"Devil Square {level}";
        definition.Type = MiniGameType.DevilSquare;
        definition.GameLevel = level;
        definition.MapCreationPolicy = MiniGameMapCreationPolicy.Shared;
        definition.EnterDuration = TimeSpan.FromMinutes(5);
        definition.GameDuration = TimeSpan.FromMinutes(5);
        definition.ExitDuration = TimeSpan.FromMinutes(1);
        definition.MaximumPlayerCount = 10;
        definition.MinimumPlayerCount = 2;
        definition.MinimumCharacterLevel = minimumLevel;
        definition.MaximumCharacterLevel = maximumLevel;
        definition.MinimumSpecialCharacterLevel = minimumLevel;
        definition.MaximumSpecialCharacterLevel = maximumLevel;
        return definition;
    }

    private static async Task SkipUntilPlayingAsync(MiniGameContext game)
    {
        var deadline = DateTime.UtcNow.Add(Timeout);
        while (game.State != MiniGameState.Playing && DateTime.UtcNow < deadline)
        {
            game.SkipCurrentWait();
            await Task.Delay(20).ConfigureAwait(false);
        }

        Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
    }

    /// <summary>
    /// Records the announcements of mini games.
    /// </summary>
    [Guid("5D8E7C11-2B9A-4F0E-8C34-9A1F6B2E7D05")]
    private sealed class RecordingPlugIn : IMiniGameEntranceOpenedPlugIn, IMiniGameStartedPlugIn
    {
        public List<string> Calls { get; } = new();

        public ValueTask MiniGameEntranceOpenedAsync(MiniGameContext miniGame)
        {
            this.Calls.Add($"Opened {miniGame.Definition.GameLevel}");
            return ValueTask.CompletedTask;
        }

        public ValueTask MiniGameStartedAsync(MiniGameContext miniGame, IReadOnlyCollection<Player> players)
        {
            this.Calls.Add($"Started {miniGame.Definition.GameLevel} with {players.Count}");
            return ValueTask.CompletedTask;
        }
    }
}
