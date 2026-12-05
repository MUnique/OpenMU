// <copyright file="MossMerchantScheduleTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Globalization;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests the schedule of the moss merchant: the time windows of the <see cref="MossMerchantConfiguration"/>
/// and the spawning and removing by the <see cref="MossMerchantPlugIn"/>.
/// </summary>
[TestFixture]
public class MossMerchantScheduleTest
{
    private const byte MapNumber = 0;
    private const byte SpawnX = 22;
    private const byte SpawnY = 225;

    private static readonly TimeSpan CurrentAppearanceAge = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan FarFuture = TimeSpan.FromHours(2);
    private static readonly TimeSpan WindowTolerance = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Tests that the default configuration contains the times 02:15, 08:15, 14:15 and 20:15.
    /// </summary>
    [Test]
    public void DefaultTimetableIsEveryEightHoursStartingAtTwoFifteen()
    {
        var configuration = (MossMerchantConfiguration)new MossMerchantPlugIn().CreateDefaultConfig();

        Assert.That(configuration.Timetable, Is.EqualTo(new[] { new TimeOnly(2, 15), new TimeOnly(8, 15), new TimeOnly(14, 15), new TimeOnly(20, 15) }));
        Assert.That(configuration.TaskDuration, Is.EqualTo(MossMerchantConfiguration.DefaultDuration));
        Assert.That(configuration.MerchantNumber, Is.EqualTo(MossMerchantConfiguration.DefaultMerchantNumber));
    }

    /// <summary>
    /// Tests the time windows of the default configuration.
    /// </summary>
    /// <param name="now">The current time of the day.</param>
    /// <param name="expectedEnd">The expected end of the appearance, or <c>null</c> if the merchant is not there.</param>
    [TestCase("07:59:59", null)]
    [TestCase("08:14:59", null)]
    [TestCase("08:15:00", "08:45:00")]
    [TestCase("08:29:59", "08:45:00")]
    [TestCase("08:30:00", "08:45:00")]
    [TestCase("08:45:00", null)]
    [TestCase("20:15:00", "20:45:00")]
    [TestCase("23:59:59", null)]
    [TestCase("03:00:00", null)]
    public void ActiveWindowFollowsTimetable(string now, string? expectedEnd)
    {
        var configuration = (MossMerchantConfiguration)new MossMerchantPlugIn().CreateDefaultConfig();
        var utcNow = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc).Add(TimeOnly.Parse(now).ToTimeSpan());

        var end = configuration.GetActiveWindowEndUtc(utcNow, TimeZoneInfo.Utc);

        Assert.That(end, Is.EqualTo(expectedEnd is null ? default(DateTime?) : utcNow.Date.Add(TimeOnly.Parse(expectedEnd).ToTimeSpan())));
    }

    /// <summary>
    /// Tests that an appearance which lasts over midnight is still active after midnight.
    /// </summary>
    [Test]
    public void AppearanceCanLastOverMidnight()
    {
        var configuration = new MossMerchantConfiguration { TaskDuration = TimeSpan.FromHours(5) };
        configuration.Timetable.Add(new TimeOnly(20, 0));
        var utcNow = new DateTime(2026, 1, 16, 0, 30, 0, DateTimeKind.Utc);

        var end = configuration.GetActiveWindowEndUtc(utcNow, TimeZoneInfo.Utc);

        Assert.That(end, Is.EqualTo(new DateTime(2026, 1, 16, 1, 0, 0, DateTimeKind.Utc)));
    }

    /// <summary>
    /// Tests that the timetable is interpreted in the time zone of the server.
    /// </summary>
    [Test]
    public void TimetableIsInterpretedInServerTimeZone()
    {
        var serverTimeZone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(2), "test", "test");
        var configuration = (MossMerchantConfiguration)new MossMerchantPlugIn().CreateDefaultConfig();

        // 08:15 server local time is 06:15 UTC; the appearance lasts until 06:45 UTC.
        var beforeStart = configuration.GetActiveWindowEndUtc(new DateTime(2026, 1, 15, 6, 10, 0, DateTimeKind.Utc), serverTimeZone);
        var atLocalStart = configuration.GetActiveWindowEndUtc(new DateTime(2026, 1, 15, 6, 15, 0, DateTimeKind.Utc), serverTimeZone);
        var atUtcStart = configuration.GetActiveWindowEndUtc(new DateTime(2026, 1, 15, 8, 10, 0, DateTimeKind.Utc), serverTimeZone);

        Assert.That(beforeStart, Is.Null);
        Assert.That(atLocalStart, Is.EqualTo(new DateTime(2026, 1, 15, 6, 45, 0, DateTimeKind.Utc)));
        Assert.That(atUtcStart, Is.Null);
    }

    /// <summary>
    /// Tests that an empty timetable never lets the merchant appear.
    /// </summary>
    [Test]
    public void EmptyTimetableHasNoWindow()
    {
        var configuration = new MossMerchantConfiguration();

        Assert.That(configuration.GetActiveWindowEndUtc(DateTime.UtcNow, TimeZoneInfo.Utc), Is.Null);
    }

    /// <summary>
    /// Tests that a timetable entry which falls into a spring-forward DST gap does not throw
    /// and shifts forward by the length of the gap.
    /// </summary>
    [Test]
    public void DstSpringForwardGapDoesNotThrow()
    {
        var eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var configuration = (MossMerchantConfiguration)new MossMerchantPlugIn().CreateDefaultConfig();
        configuration.Timetable = new List<TimeOnly> { new TimeOnly(2, 0) };

        // 2026-03-08 02:00 EST does not exist in America/New_York (clocks jump 02:00 -> 03:00 EDT, i.e., 07:00 UTC).
        var utcDuringShiftedWindow = new DateTime(2026, 3, 8, 7, 10, 0, DateTimeKind.Utc);
        var end = configuration.GetActiveWindowEndUtc(utcDuringShiftedWindow, eastern);

        Assert.That(end, Is.EqualTo(new DateTime(2026, 3, 8, 7, 30, 0, DateTimeKind.Utc)));
    }

    /// <summary>
    /// Tests that a game server which starts in the middle of an appearance spawns the merchant
    /// and lets it stay until the end of that appearance.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask ServerStartInsideAppearanceSpawnsMerchantUntilEndOfAppearanceAsync()
    {
        var (plugIn, gameContext, configuration, _) = await CreateScenarioAsync(CurrentAppearanceAge, withSpawn: true).ConfigureAwait(false);

        await RunUntilStartedAsync(plugIn, gameContext).ConfigureAwait(false);

        var state = plugIn.GetState(gameContext);
        Assert.That(state.State, Is.EqualTo(PeriodicTaskState.Started));
        var merchant = state.Merchants.Single();
        Assert.That(merchant.Definition.Number, Is.EqualTo(configuration.MerchantNumber));
        Assert.That(merchant.CurrentMap.Definition.Number, Is.EqualTo((short)MapNumber));
        Assert.That(merchant.Position, Is.EqualTo(new Point(SpawnX, SpawnY)));
        var expectedEnd = configuration.GetActiveWindowEndUtc(DateTime.UtcNow, gameContext.ServerTimeZone)!.Value;
        Assert.That(state.NextRunUtc, Is.EqualTo(expectedEnd).Within(WindowTolerance));
    }

    /// <summary>
    /// Tests that the merchant is removed when the appearance ends.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask MerchantIsRemovedWhenAppearanceEndsAsync()
    {
        var (plugIn, gameContext, _, _) = await CreateScenarioAsync(CurrentAppearanceAge, withSpawn: true).ConfigureAwait(false);
        await RunUntilStartedAsync(plugIn, gameContext).ConfigureAwait(false);
        var state = plugIn.GetState(gameContext);
        var merchant = state.Merchants.Single();

        state.NextRunUtc = DateTime.UtcNow.AddSeconds(-1);
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);

        Assert.That(state.State, Is.EqualTo(PeriodicTaskState.NotStarted));
        Assert.That(state.Merchants, Is.Empty);
        Assert.That(merchant.IsDisposed, Is.True);
    }

    /// <summary>
    /// Tests that no merchant appears outside of an appearance.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask NoMerchantOutsideOfAppearanceAsync()
    {
        var (plugIn, gameContext, _, _) = await CreateScenarioAsync(-FarFuture, withSpawn: true).ConfigureAwait(false);

        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);

        var state = plugIn.GetState(gameContext);
        Assert.That(state.State, Is.EqualTo(PeriodicTaskState.NotStarted));
        Assert.That(state.Merchants, Is.Empty);
    }

    /// <summary>
    /// Tests that nothing is spawned, and nothing fails, if the map data has no spawn for the merchant.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask NoSpawnInMapDataSpawnsNothingAsync()
    {
        var (plugIn, gameContext, _, _) = await CreateScenarioAsync(CurrentAppearanceAge, withSpawn: false).ConfigureAwait(false);

        await RunUntilStartedAsync(plugIn, gameContext).ConfigureAwait(false);

        Assert.That(plugIn.GetState(gameContext).Merchants, Is.Empty);
    }

    /// <summary>
    /// Tests that the default configuration contains the start and end message of the merchant.
    /// </summary>
    [Test]
    public void DefaultConfigurationContainsMessages()
    {
        var configuration = (MossMerchantConfiguration)new MossMerchantPlugIn().CreateDefaultConfig();

        Assert.That(configuration.StartMessage.ValueInNeutralLanguage, Is.EqualTo("The Moss Merchant has appeared!"));
        Assert.That(configuration.EndMessage.ValueInNeutralLanguage, Is.EqualTo("The Moss Merchant has departed!"));
    }

    /// <summary>
    /// Tests that all players are told when the merchant appears and when he departs.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask AppearanceAndDepartureAreAnnouncedAsync()
    {
        var (plugIn, gameContext, _, player) = await CreateScenarioAsync(CurrentAppearanceAge, withSpawn: true).ConfigureAwait(false);
        await RegisterPlayerAsync(gameContext, player).ConfigureAwait(false);

        await RunUntilStartedAsync(plugIn, gameContext).ConfigureAwait(false);
        VerifyAnnouncement(player, "The Moss Merchant has appeared!", Times.Once());
        VerifyAnnouncement(player, "The Moss Merchant has departed!", Times.Never());

        plugIn.GetState(gameContext).NextRunUtc = DateTime.UtcNow.AddSeconds(-1);
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);

        VerifyAnnouncement(player, "The Moss Merchant has appeared!", Times.Once());
        VerifyAnnouncement(player, "The Moss Merchant has departed!", Times.Once());
    }

    /// <summary>
    /// Tests that nothing is announced if the merchant could not be spawned.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask NothingIsAnnouncedWithoutMerchantAsync()
    {
        var (plugIn, gameContext, _, player) = await CreateScenarioAsync(CurrentAppearanceAge, withSpawn: false).ConfigureAwait(false);
        await RegisterPlayerAsync(gameContext, player).ConfigureAwait(false);

        await RunUntilStartedAsync(plugIn, gameContext).ConfigureAwait(false);
        plugIn.GetState(gameContext).NextRunUtc = DateTime.UtcNow.AddSeconds(-1);
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!).Verify(p => p.ShowMessageAsync(It.IsAny<string>(), MessageType.GoldenCenter), Times.Never);
    }

    /// <summary>
    /// Tests that a configured message is used, and that the default is used if the message is empty.
    /// </summary>
    /// <param name="configuredMessage">The configured start message.</param>
    /// <param name="expectedMessage">The expected announcement.</param>
    /// <returns>The task.</returns>
    [TestCase("Welcome, gambler!", "Welcome, gambler!")]
    [TestCase("", "The Moss Merchant has appeared!")]
    public async ValueTask ConfiguredStartMessageIsUsedAsync(string configuredMessage, string expectedMessage)
    {
        var (plugIn, gameContext, configuration, player) = await CreateScenarioAsync(CurrentAppearanceAge, withSpawn: true).ConfigureAwait(false);
        configuration.StartMessage = configuredMessage;
        await RegisterPlayerAsync(gameContext, player).ConfigureAwait(false);

        await RunUntilStartedAsync(plugIn, gameContext).ConfigureAwait(false);

        VerifyAnnouncement(player, expectedMessage, Times.Once());
    }

    private static async ValueTask RunUntilStartedAsync(TestSchedulePlugIn plugIn, GameContext gameContext)
    {
        // The first run prepares the appearance, the second one starts it.
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);
    }

    private static async ValueTask RegisterPlayerAsync(GameContext gameContext, Player player)
    {
        player.Culture = CultureInfo.InvariantCulture;
        await gameContext.AddPlayerAsync(player).ConfigureAwait(false);
    }

    private static void VerifyAnnouncement(Player player, string message, Times times)
    {
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!).Verify(p => p.ShowMessageAsync(message, MessageType.GoldenCenter), times);
    }

    /// <summary>
    /// Creates a game context with the merchant and, optionally, its spawn, and a schedule with an appearance which started
    /// <paramref name="appearanceAge"/> ago; a negative value lets it start in the future.
    /// </summary>
    private static async ValueTask<(TestSchedulePlugIn PlugIn, GameContext GameContext, MossMerchantConfiguration Configuration, Player Player)> CreateScenarioAsync(TimeSpan appearanceAge, bool withSpawn)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = (GameContext)player.GameContext;
        var definition = new MonsterDefinition { Number = MossMerchantConfiguration.DefaultMerchantNumber };
        Mock.Get(gameContext.Configuration).Setup(c => c.Monsters).Returns(new List<MonsterDefinition> { definition });
        if (withSpawn)
        {
            var mapDefinition = gameContext.Configuration.Maps.Single(map => map.Number == MapNumber);
            mapDefinition.MonsterSpawns.Add(new MonsterSpawnArea
            {
                GameMap = mapDefinition,
                MonsterDefinition = definition,
                SpawnTrigger = SpawnTrigger.ManuallyForEvent,
                Quantity = 1,
                X1 = SpawnX,
                X2 = SpawnX,
                Y1 = SpawnY,
                Y2 = SpawnY,
            });
        }

        var configuration = (MossMerchantConfiguration)new MossMerchantPlugIn().CreateDefaultConfig();
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, gameContext.ServerTimeZone);
        configuration.Timetable = new List<TimeOnly> { TimeOnly.FromDateTime(nowLocal).Add(-appearanceAge) };
        return (new TestSchedulePlugIn { Configuration = configuration }, gameContext, configuration, player);
    }

    private sealed class TestSchedulePlugIn : MossMerchantPlugIn
    {
        public MossMerchantState GetState(IGameContext gameContext) => this.GetStateByGameContext(gameContext);
    }
}