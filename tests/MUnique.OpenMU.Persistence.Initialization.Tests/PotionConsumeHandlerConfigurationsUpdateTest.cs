// <copyright file="PotionConsumeHandlerConfigurationsUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Text.Json;
using System.Text.Json.Serialization;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the update of default potion recovery configurations.
/// </summary>
[TestFixture]
internal class PotionConsumeHandlerConfigurationsUpdateTest
{
    /// <summary>
    /// Tests that the update plugins target each supported database version.
    /// </summary>
    [Test]
    public void UpdatesTargetAllSupportedDatabaseVersions()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new UpdatePotionConsumeHandlerConfigurationsPlugIn075().DataInitializationKey, Is.EqualTo(Version075.DataInitialization.Id));
            Assert.That(new UpdatePotionConsumeHandlerConfigurationsPlugIn095D().DataInitializationKey, Is.EqualTo(Version095d.DataInitialization.Id));
            Assert.That(new UpdatePotionConsumeHandlerConfigurationsPlugInSeason6().DataInitializationKey, Is.EqualTo(VersionSeasonSix.DataInitialization.Id));
        });
    }

    /// <summary>
    /// Tests that fresh databases contain the new potion recovery defaults.
    /// </summary>
    [Test]
    public async Task NewDatabaseHasUpdatedDefaultsAsync()
    {
        var (context, gameConfiguration) = await TestGameConfiguration.CreateSeason6Async().ConfigureAwait(false);
        using var _ = context;

        using var apple = JsonDocument.Parse(GetConfiguration<AppleConsumeHandlerPlugIn>(gameConfiguration).CustomConfiguration!);
        using var healthPotion = JsonDocument.Parse(GetConfiguration<SmallHealthPotionConsumeHandlerPlugIn>(gameConfiguration).CustomConfiguration!);
        using var shieldPotion = JsonDocument.Parse(GetConfiguration<SmallShieldPotionConsumeHandlerPlugIn>(gameConfiguration).CustomConfiguration!);

        Assert.Multiple(() =>
        {
            Assert.That(GetCollection(apple.RootElement, nameof(RecoverConsumeHandlerConfiguration.RecoverSteps)).GetArrayLength(), Is.Zero);
            Assert.That(GetCollection(apple.RootElement, nameof(RecoverConsumeHandlerConfiguration.RecoverStepsForItemLevelOne)).GetArrayLength(), Is.Zero);
            Assert.That(healthPotion.RootElement.GetProperty(nameof(RecoverConsumeHandlerConfiguration.TotalRecoverPercentage)).GetDouble(), Is.EqualTo(20));
            Assert.That(healthPotion.RootElement.GetProperty(nameof(RecoverConsumeHandlerConfiguration.RecoverPercentageIncreaseByPotionLevel)).GetDouble(), Is.EqualTo(5));
            Assert.That(GetCollection(healthPotion.RootElement, nameof(RecoverConsumeHandlerConfiguration.RecoverStepsForItemLevelOne)).GetArrayLength(), Is.EqualTo(2));
            Assert.That(shieldPotion.RootElement.GetProperty(nameof(RecoverConsumeHandlerConfiguration.RecoverPercentageIncreaseByPotionLevel)).GetDouble(), Is.Zero);
        });
    }

    /// <summary>
    /// Tests that existing legacy defaults are updated, customized configurations are kept,
    /// and reapplying the update changes nothing.
    /// </summary>
    [Test]
    public async Task UpdateReplacesOnlyLegacyDefaultsAsync()
    {
        var (context, gameConfiguration) = await TestGameConfiguration.CreateSeason6Async().ConfigureAwait(false);
        using var _ = context;

        var entries = CreateLegacyConfigurations();
        foreach (var (handler, legacyDefault) in entries)
        {
            GetConfiguration(gameConfiguration, handler).SetConfiguration(legacyDefault, ReferenceHandler.Preserve);
        }

        var customizedHandler = entries.Single(entry => entry.Handler is LargeManaPotionConsumeHandler).Handler;
        var customizedConfiguration = GetConfiguration(gameConfiguration, customizedHandler);
        var customLegacyDefault = entries.Single(entry => ReferenceEquals(entry.Handler, customizedHandler)).LegacyDefault;
        customLegacyDefault.TotalRecoverPercentage++;
        customizedConfiguration.SetConfiguration(customLegacyDefault, ReferenceHandler.Preserve);
        var customizedJson = customizedConfiguration.CustomConfiguration;

        var update = new UpdatePotionConsumeHandlerConfigurationsPlugInSeason6();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        var afterFirstUpdate = entries
            .Select(entry => (entry.Handler.GetType().GUID, GetConfiguration(gameConfiguration, entry.Handler).CustomConfiguration))
            .ToList();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        foreach (var (handler, legacyDefault) in entries)
        {
            var stored = GetConfiguration(gameConfiguration, handler);
            if (ReferenceEquals(legacyDefault, customLegacyDefault))
            {
                Assert.That(stored.CustomConfiguration, Is.EqualTo(customizedJson));
                continue;
            }

            var actual = stored.GetConfiguration<RecoverConsumeHandlerConfiguration>(ReferenceHandler.Preserve)!;
            var expected = (RecoverConsumeHandlerConfiguration)handler.CreateDefaultConfig();
            AssertConfiguration(actual, expected);
        }

        Assert.That(
            entries.Select(entry => (entry.Handler.GetType().GUID, GetConfiguration(gameConfiguration, entry.Handler).CustomConfiguration)),
            Is.EqualTo(afterFirstUpdate));
    }

    private static void AssertConfiguration(RecoverConsumeHandlerConfiguration actual, RecoverConsumeHandlerConfiguration expected)
    {
        Assert.Multiple(() =>
        {
            Assert.That(actual.TotalRecoverPercentage, Is.EqualTo(expected.TotalRecoverPercentage));
            Assert.That(actual.RecoverPercentageIncreaseByPotionLevel, Is.EqualTo(expected.RecoverPercentageIncreaseByPotionLevel));
            Assert.That(actual.CooldownTime, Is.EqualTo(expected.CooldownTime));
            Assert.That(actual.RecoverSteps.Select(step => (step.Delay, step.RecoverPercentage)), Is.EqualTo(expected.RecoverSteps.Select(step => (step.Delay, step.RecoverPercentage))));
            Assert.That(actual.RecoverStepsForItemLevelOne.Select(step => (step.Delay, step.RecoverPercentage)), Is.EqualTo(expected.RecoverStepsForItemLevelOne.Select(step => (step.Delay, step.RecoverPercentage))));
        });
    }

    private static List<(RecoverConsumeHandlerPlugIn Handler, LegacyRecoverConsumeHandlerConfiguration LegacyDefault)> CreateLegacyConfigurations()
    {
        return
        [
            (new AppleConsumeHandlerPlugIn(), LegacyHealthDefault(0)),
            (new SmallHealthPotionConsumeHandlerPlugIn(), LegacyHealthDefault(1)),
            (new MediumHealthPotionConsumeHandlerPlugIn(), LegacyHealthDefault(2)),
            (new LargeHealthPotionConsumeHandlerPlugIn(), LegacyHealthDefault(3)),
            (new SmallManaPotionConsumeHandler(), LegacyHealthDefault(1)),
            (new MediumManaPotionConsumeHandler(), LegacyHealthDefault(2)),
            (new LargeManaPotionConsumeHandler(), LegacyHealthDefault(3)),
            (new SmallShieldPotionConsumeHandlerPlugIn(), LegacyShieldDefault(25)),
            (new MediumShieldPotionConsumeHandlerPlugIn(), LegacyShieldDefault(35)),
            (new LargeShieldPotionConsumeHandlerPlugIn(), LegacyShieldDefault(45)),
            (new EliteHealingPotionConsumeHandlerPlugIn(), LegacyEliteDefault(100)),
            (new EliteManaPotionConsumeHandlerPlugIn(), LegacyEliteDefault(100)),
            (new MediumEliteHealingPotionConsumeHandlerPlugIn(), LegacyEliteDefault(65)),
            (new EliteShieldPotionConsumeHandlerPlugIn(), LegacyEliteDefault(65)),
        ];
    }

    private static LegacyRecoverConsumeHandlerConfiguration LegacyHealthDefault(int multiplier)
    {
        return new LegacyRecoverConsumeHandlerConfiguration
        {
            TotalRecoverPercentage = multiplier * 10,
            AdditionalRecoverMinusCharacterLevel = (multiplier + 1) * 50,
            RecoverDelayReductionByPotionLevel = 1.0 / 16.0,
            RecoverPercentageIncreaseByPotionLevel = 1,
            CooldownTime = TimeSpan.FromSeconds(0.5),
            RecoverSteps = LegacySteps(),
        };
    }

    private static LegacyRecoverConsumeHandlerConfiguration LegacyShieldDefault(double recoverPercentage)
    {
        return new LegacyRecoverConsumeHandlerConfiguration
        {
            TotalRecoverPercentage = recoverPercentage,
            RecoverDelayReductionByPotionLevel = 1.0 / 16.0,
            RecoverPercentageIncreaseByPotionLevel = 1,
            CooldownTime = TimeSpan.FromSeconds(0.5),
            RecoverSteps = LegacySteps(),
        };
    }

    private static LegacyRecoverConsumeHandlerConfiguration LegacyEliteDefault(double recoverPercentage)
    {
        return new LegacyRecoverConsumeHandlerConfiguration
        {
            TotalRecoverPercentage = recoverPercentage,
            CooldownTime = TimeSpan.FromSeconds(0.5),
        };
    }

    private static List<LegacyRecoverStep> LegacySteps()
    {
        return
        [
            new LegacyRecoverStep { Delay = TimeSpan.FromMilliseconds(200), RecoverPercentage = 20 },
            new LegacyRecoverStep { Delay = TimeSpan.FromMilliseconds(600), RecoverPercentage = 60 },
            new LegacyRecoverStep { Delay = TimeSpan.FromMilliseconds(200), RecoverPercentage = 20 },
        ];
    }

    private static PlugInConfiguration GetConfiguration(GameConfiguration gameConfiguration, RecoverConsumeHandlerPlugIn handler)
    {
        return gameConfiguration.PlugInConfigurations.Single(configuration => configuration.TypeId == handler.GetType().GUID);
    }

    private static PlugInConfiguration GetConfiguration<THandler>(GameConfiguration gameConfiguration)
        where THandler : RecoverConsumeHandlerPlugIn
    {
        return gameConfiguration.PlugInConfigurations.Single(configuration => configuration.TypeId == typeof(THandler).GUID);
    }

    private static JsonElement GetCollection(JsonElement configuration, string name)
    {
        var collection = configuration.GetProperty(name);
        return collection.ValueKind == JsonValueKind.Object ? collection.GetProperty("$values") : collection;
    }

    private sealed class LegacyRecoverConsumeHandlerConfiguration
    {
        public double TotalRecoverPercentage { get; set; }

        public double RecoverPercentageIncreaseByPotionLevel { get; set; }

        public double RecoverDelayReductionByPotionLevel { get; set; }

        public int AdditionalRecoverMinusCharacterLevel { get; set; }

        public TimeSpan CooldownTime { get; set; }

        public List<LegacyRecoverStep> RecoverSteps { get; set; } = [];
    }

    private sealed class LegacyRecoverStep
    {
        public TimeSpan Delay { get; set; }

        public int RecoverPercentage { get; set; }
    }
}
