// <copyright file="AutoResetFeatureTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.Resets;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the opt-in reset workflow with the standard reset feature.
/// </summary>
[TestFixture]
public class AutoResetFeatureTest
{
    /// <summary>Checks that a player must explicitly enroll and that a target stops further resets.</summary>
    [Test]
    public async Task OptInAndTargetAsync()
    {
        var (player, feature, _) = await CreateAsync().ConfigureAwait(false);
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes![Stats.Resets], Is.Zero);
        await new AutoResetChatCommandPlugIn().HandleCommandAsync(player, "/autoreset on 1").ConfigureAwait(false);
        var statsView = Mock.Get(player.ViewPlugIns.GetPlugIn<IUpdateCharacterStatsPlugIn>()!);
        statsView.Invocations.Clear();
        await feature.CheckAsync(player).ConfigureAwait(false);
        statsView.Verify(view => view.UpdateCharacterStatsAsync(), Times.Never);
        Assert.That(player.Attributes[Stats.Resets], Is.EqualTo(1));
        Assert.That(player.Money, Is.EqualTo(500));
        player.Attributes[Stats.Level] = 400;
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.Resets], Is.EqualTo(1));
        Assert.That(player.Money, Is.EqualTo(500));
    }

    /// <summary>Verifies a valid preset spends existing reset rewards, not extra points.</summary>
    [Test]
    public async Task PresetUsesResetRewardAsync()
    {
        var (player, feature, _) = await CreateAsync().ConfigureAwait(false);
        var command = new AutoResetChatCommandPlugIn();
        await command.HandleCommandAsync(player, "/autoreset preset 100 50 25 25").ConfigureAwait(false);
        Assert.That(feature.Find(player)?.Preset?.Total, Is.EqualTo(200));
        await command.HandleCommandAsync(player, "/autoreset on 2").ConfigureAwait(false);
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes![Stats.Resets], Is.EqualTo(1));
        Assert.That(player.Attributes[Stats.BaseStrength], Is.EqualTo(128));
        Assert.That(player.SelectedCharacter!.LevelUpPoints, Is.EqualTo(600));
        player.Attributes[Stats.Level] = 400;
        feature.Find(player)!.RetryAt = DateTime.MinValue;
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.Resets], Is.EqualTo(2));
        Assert.That(player.Attributes[Stats.BaseStrength], Is.EqualTo(128));
        Assert.That(player.SelectedCharacter.LevelUpPoints, Is.EqualTo(1400));
    }

    /// <summary>Checks that insufficient funds do not increase the reset count.</summary>
    [Test]
    public async Task InsufficientZenAsync()
    {
        var (player, feature, _) = await CreateAsync().ConfigureAwait(false);
        player.Money = 100;
        await new AutoResetChatCommandPlugIn().HandleCommandAsync(player, "/autoreset on").ConfigureAwait(false);
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes![Stats.Resets], Is.Zero);
        Assert.That(player.Money, Is.EqualTo(100));
        Assert.That(feature.Find(player)?.PendingSave, Is.False);
    }

    /// <summary>Checks that an invalid preset is not enrolled and stop does not clear the preset.</summary>
    [Test]
    public async Task InvalidPresetAndExplicitStopAsync()
    {
        var (player, feature, _) = await CreateAsync().ConfigureAwait(false);
        var command = new AutoResetChatCommandPlugIn();
        await command.HandleCommandAsync(player, "/autoreset preset 9999 0 0 0").ConfigureAwait(false);
        Assert.That(feature.Find(player), Is.Null);
        await command.HandleCommandAsync(player, "/autoreset preset 0 10 0 0").ConfigureAwait(false);
        await command.HandleCommandAsync(player, "/autoreset on").ConfigureAwait(false);
        await command.HandleCommandAsync(player, "/autoreset off").ConfigureAwait(false);
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes![Stats.Resets], Is.Zero);
        Assert.That(feature.Find(player)?.Preset?.Total, Is.EqualTo(10));
        await command.HandleCommandAsync(player, "/autoreset preset clear").ConfigureAwait(false);
        Assert.That(feature.Find(player)?.Preset, Is.Null);
    }

    /// <summary>Checks configuration prerequisites and the native reset level tiers.</summary>
    [Test]
    public void AutoResetConfigurationUsesNativeTiers()
    {
        var configuration = new ResetConfiguration
        {
            MoveHome = false,
            LogOut = false,
            LevelAfterReset = 300,
            RequiredLevel = 400,
            RequiredLevelTiers = [new ResetConfiguration.ResetLevelTier { MinimumResetCount = 1, RequiredLevel = 200 }],
        };
        Assert.That(AutoResetFeaturePlugIn.CanAutoReset(configuration, 0), Is.False);
        configuration.LevelAfterReset = 10;
        Assert.That(AutoResetFeaturePlugIn.CanAutoReset(configuration, 0), Is.True);
        configuration.LogOut = true;
        Assert.That(AutoResetFeaturePlugIn.CanAutoReset(configuration, 0), Is.False);
    }

    /// <summary>Checks that an unsuccessful save stops automation until a successful progress save, without retrying the fees.</summary>
    /// <param name="throws">Whether the first save throws instead of returning false.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task FailedSaveRecoversWithoutRestartAsync(bool throws)
    {
        var player = await CreatePlayerWithMockedContextAsync().ConfigureAwait(false);
        var (configuredPlayer, feature, _) = await CreateAsync(player).ConfigureAwait(false);
        var context = Mock.Get(configuredPlayer.PersistenceContext);
        var save = context.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()));
        if (throws)
        {
            save.Throws(new InvalidOperationException("Test save failure"));
        }
        else
        {
            save.Returns(new ValueTask<bool>(false));
        }

        var command = new AutoResetChatCommandPlugIn();
        await command.HandleCommandAsync(player, "/autoreset preset 100 50 25 25").ConfigureAwait(false);
        await command.HandleCommandAsync(player, "/autoreset on 3").ConfigureAwait(false);
        var levelView = Mock.Get(player.ViewPlugIns.GetPlugIn<IUpdateLevelPlugIn>()!);
        var baseStatsView = Mock.Get(player.ViewPlugIns.GetPlugIn<IUpdateCharacterBaseStatsPlugIn>()!);
        var statsView = Mock.Get(player.ViewPlugIns.GetPlugIn<IUpdateCharacterStatsPlugIn>()!);
        levelView.Invocations.Clear();
        baseStatsView.Invocations.Clear();
        statsView.Invocations.Clear();
        if (throws)
        {
            Assert.ThrowsAsync<InvalidOperationException>(async () => await feature.CheckAsync(player).ConfigureAwait(false));
        }
        else
        {
            await feature.CheckAsync(player).ConfigureAwait(false);
        }

        var entry = feature.Find(player)!;
        Assert.That(entry.PendingSave, Is.True);
        Assert.That(entry.Target, Is.Zero);
        Assert.That(player.Attributes![Stats.Resets], Is.EqualTo(1));
        Assert.That(player.Money, Is.EqualTo(500));
        Assert.That(player.SelectedCharacter!.LevelUpPoints, Is.EqualTo(600));
        Assert.That(player.Level, Is.EqualTo(1));
        levelView.Verify(view => view.UpdateLevelAsync(), Times.Once);
        baseStatsView.Verify(view => view.UpdateCharacterBaseStatsAsync(), Times.Once);
        statsView.Verify(view => view.UpdateCharacterStatsAsync(), Times.Never);

        // Neither the timer, a new opt-in, nor a manual reset may repeat the payment.
        player.Attributes[Stats.Level] = 400;
        entry.RetryAt = DateTime.MinValue;
        await feature.CheckAsync(player).ConfigureAwait(false);
        await command.HandleCommandAsync(player, "/autoreset on 3").ConfigureAwait(false);
        await new ResetCharacterAction(player).ResetCharacterAsync().ConfigureAwait(false);
        Assert.That(entry.Target, Is.Zero);
        Assert.That(player.Attributes[Stats.Resets], Is.EqualTo(1));
        Assert.That(player.Money, Is.EqualTo(500));
        context.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);

        // A later failed progress save must not unlock the character.
        context.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(new ValueTask<bool>(false));
        Assert.That(await player.SaveProgressAsync().ConfigureAwait(false), Is.False);
        Assert.That(entry.PendingSave, Is.True);

        // A successful progress save, as used by the periodic saver, releases the guard only.
        context.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(new ValueTask<bool>(true));
        Assert.That(await player.SaveProgressAsync().ConfigureAwait(false), Is.True);
        Assert.That(entry.PendingSave, Is.False);
        Assert.That(entry.Target, Is.Zero);
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Money, Is.EqualTo(500));

        await new ResetCharacterAction(player).ResetCharacterAsync().ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.Resets], Is.EqualTo(2));
        Assert.That(player.Money, Is.Zero);
        Assert.That(player.SelectedCharacter.LevelUpPoints, Is.EqualTo(1400));
        Assert.That(player.Attributes[Stats.BaseStrength], Is.EqualTo(128));
        Assert.That(entry.PendingSave, Is.False);
        Assert.That(entry.Target, Is.Zero);
    }

    /// <summary>Checks that an exception during fee validation does not set the pending save guard.</summary>
    [Test]
    public async Task ExceptionBeforeMutationDoesNotLockResetAsync()
    {
        var (player, feature, _) = await CreateAsync().ConfigureAwait(false);
        var command = new AutoResetChatCommandPlugIn();
        await command.HandleCommandAsync(player, "/autoreset on 2").ConfigureAwait(false);
        var inventory = Mock.Get(player.SelectedCharacter!.Inventory!);
        inventory.SetupGet(i => i.Money).Throws(new InvalidOperationException("Test validation failure"));

        Assert.ThrowsAsync<InvalidOperationException>(async () => await feature.CheckAsync(player).ConfigureAwait(false));
        var entry = feature.Find(player)!;
        Assert.That(entry.PendingSave, Is.False);
        Assert.That(entry.Target, Is.Zero);
        Assert.That(player.Attributes![Stats.Resets], Is.Zero);

        inventory.SetupProperty(i => i.Money, 1000);
        await new ResetCharacterAction(player).ResetCharacterAsync().ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.Resets], Is.EqualTo(1));
        Assert.That(player.Money, Is.EqualTo(500));
    }

    /// <summary>Checks that preset-only manual resets still update the client or honor configured logout when saving fails.</summary>
    /// <param name="logOut">Whether to return to character selection.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ManualResetWithPresetCompletesTransitionWhenSaveFailsAsync(bool logOut)
    {
        var player = await CreatePlayerWithMockedContextAsync().ConfigureAwait(false);
        var (_, feature, configuration) = await CreateAsync(player).ConfigureAwait(false);
        configuration.LogOut = logOut;
        var character = player.SelectedCharacter!;
        var context = Mock.Get(player.PersistenceContext);
        context.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(new ValueTask<bool>(false));
        await new AutoResetChatCommandPlugIn().HandleCommandAsync(player, "/autoreset preset 100 50 25 25").ConfigureAwait(false);
        var enrollment = feature.Find(player)!;
        var levelView = Mock.Get(player.ViewPlugIns.GetPlugIn<IUpdateLevelPlugIn>()!);
        var logoutView = Mock.Get(player.ViewPlugIns.GetPlugIn<ILogoutPlugIn>()!);
        levelView.Invocations.Clear();
        logoutView.Invocations.Clear();

        await new ResetCharacterAction(player).ResetCharacterAsync().ConfigureAwait(false);

        Assert.That(character.LevelUpPoints, Is.EqualTo(600));
        Assert.That(character.Inventory!.Money, Is.EqualTo(500));
        Assert.That(enrollment.PendingSave, Is.True);
        Assert.That(enrollment.Target, Is.Zero);
        if (logOut)
        {
            Assert.That(player.SelectedCharacter, Is.Null);
            logoutView.Verify(view => view.LogoutAsync(LogoutType.BackToCharacterSelection), Times.Once);
        }
        else
        {
            Assert.That(player.Level, Is.EqualTo(1));
            levelView.Verify(view => view.UpdateLevelAsync(), Times.Once);
        }
    }

    /// <summary>Verifies that an automatic reset waits until the player leaves the mini-game.</summary>
    [Test]
    public async Task AutoResetWaitsForMiniGameAsync()
    {
        var (player, feature, _) = await CreateAsync().ConfigureAwait(false);
        var mapDefinition = new BasicModel.GameMapDefinition { Number = 0 };
        var definition = new BasicModel.MiniGameDefinition
        {
            Entrance = new BasicModel.ExitGate { Map = mapDefinition },
            EnterDuration = TimeSpan.FromHours(1),
        };
        var initializer = new Mock<IMapInitializer>();
        initializer.Setup(value => value.CreateGameMap(It.IsAny<GameMapDefinition>()))
            .Returns<GameMapDefinition>(map => new GameMap(map, TimeSpan.FromMinutes(1), 16));
        await using var miniGame = new MiniGameContext(new MiniGameMapKey(0, 0, string.Empty), definition, player.GameContext, initializer.Object);
        await new AutoResetChatCommandPlugIn().HandleCommandAsync(player, "/autoreset on 2").ConfigureAwait(false);
        player.CurrentMiniGame = miniGame;
        await AssertTemporarilyBlockedAsync(player, feature).ConfigureAwait(false);
        player.CurrentMiniGame = null;
        await AssertResumedAsync(player, feature).ConfigureAwait(false);
    }

    /// <summary>Verifies that an automatic reset waits until the player leaves the duel.</summary>
    [Test]
    public async Task AutoResetWaitsForDuelAsync()
    {
        var (player, feature, _) = await CreateAsync().ConfigureAwait(false);
        var opponent = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        await using var duel = new DuelRoom(null, player, opponent) { State = DuelState.DuelStarted };
        await new AutoResetChatCommandPlugIn().HandleCommandAsync(player, "/autoreset on 2").ConfigureAwait(false);
        player.DuelRoom = duel;
        await AssertTemporarilyBlockedAsync(player, feature).ConfigureAwait(false);
        player.DuelRoom = null;
        await AssertResumedAsync(player, feature).ConfigureAwait(false);
    }

    /// <summary>Verifies that a dead character can reset only after respawning.</summary>
    [Test]
    public async Task AutoResetWaitsForRespawnAsync()
    {
        var (player, feature, _) = await CreateAsync().ConfigureAwait(false);
        await new AutoResetChatCommandPlugIn().HandleCommandAsync(player, "/autoreset on 2").ConfigureAwait(false);
        player.IsAlive = false;
        await AssertTemporarilyBlockedAsync(player, feature).ConfigureAwait(false);
        player.IsAlive = true;
        await AssertResumedAsync(player, feature).ConfigureAwait(false);
    }

    private static async ValueTask AssertTemporarilyBlockedAsync(Player player, AutoResetFeaturePlugIn feature)
    {
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes![Stats.Resets], Is.Zero);
        Assert.That(player.Money, Is.EqualTo(1000));
        Assert.That(player.Level, Is.EqualTo(400));
        Assert.That(feature.Find(player)?.Target, Is.EqualTo(2));
        Assert.That(feature.Find(player)?.PendingSave, Is.False);
    }

    private static async ValueTask AssertResumedAsync(Player player, AutoResetFeaturePlugIn feature)
    {
        await feature.CheckAsync(player).ConfigureAwait(false);
        Assert.That(player.Attributes![Stats.Resets], Is.EqualTo(1));
        Assert.That(player.Money, Is.EqualTo(500));
        Assert.That(player.Level, Is.EqualTo(1));
        Assert.That(feature.Find(player)?.Target, Is.EqualTo(2));
    }

    private static async ValueTask<Player> CreatePlayerWithMockedContextAsync()
    {
        var gameConfiguration = PlayerTestHelper.CreateGameConfiguration();
        var mapInitializer = new MapInitializer(gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var contextProvider = new Mock<IPersistenceContextProvider> { DefaultValue = DefaultValue.Mock };
        var gameContext = new GameContext(gameConfiguration, contextProvider.Object, mapInitializer, new NullLoggerFactory(), new PlugInManager(null, new NullLoggerFactory(), null, null), NullDropGenerator.Instance, new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;
        return await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
    }

    private static async ValueTask<(Player Player, AutoResetFeaturePlugIn Feature, ResetConfiguration Configuration)> CreateAsync(Player? player = null)
    {
        player ??= await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.Id = Guid.NewGuid();
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        player.Attributes![Stats.Level] = 400;
        player.IsAlive = true;
        player.Money = 1000;
        var configuration = new ResetConfiguration
        {
            MoveHome = false,
            LogOut = false,
            ResetStats = true,
            ReplacePointsPerReset = true,
            RequiredMoney = 500,
            MultiplyRequiredMoneyByResetCount = false,
            RequiredLevel = 400,
            LevelAfterReset = 1,
            PointsTiers = [new ResetConfiguration.ResetPointTier { MinimumResetCount = 1, PointsGranted = 800 }],
        };
        player.GameContext.FeaturePlugIns.AddPlugIn(new ResetFeaturePlugIn { Configuration = configuration }, true);
        var feature = new AutoResetFeaturePlugIn();
        player.GameContext.FeaturePlugIns.AddPlugIn(feature, true);
        return (player, feature, configuration);
    }
}
