// <copyright file="AutoResetFeatureTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Resets;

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
        await feature.CheckAsync(player).ConfigureAwait(false);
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

    private static async ValueTask<(Player Player, AutoResetFeaturePlugIn Feature, ResetConfiguration Configuration)> CreateAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.Id = Guid.NewGuid();
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        player.Attributes![Stats.Level] = 400;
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
