// <copyright file="UpdatePotionConsumeHandlerConfigurationsPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates the default configurations of potion consume handlers to their current recovery behavior.
/// </summary>
/// <remarks>
/// Existing databases keep the configuration values they were initialized with. This update changes only
/// configurations which still match the old defaults, preserving values customized by server owners.
/// Complex potion handlers don't persist a configuration; their internal health and shield handlers are
/// configured directly when the complex handler is created.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Name), Description = nameof(PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("CC358C98-7026-44AA-B6A8-4E036FCA8BD4")]
public class UpdatePotionConsumeHandlerConfigurationsPlugIn : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var configurations = new (RecoverConsumeHandlerPlugIn Handler, LegacyRecoverConsumeHandlerConfiguration OldDefault)[]
        {
            (new AppleConsumeHandlerPlugIn(), CreateLegacyHealthDefault(0)),
            (new SmallHealthPotionConsumeHandlerPlugIn(), CreateLegacyHealthDefault(1)),
            (new MediumHealthPotionConsumeHandlerPlugIn(), CreateLegacyHealthDefault(2)),
            (new LargeHealthPotionConsumeHandlerPlugIn(), CreateLegacyHealthDefault(3)),
            (new SmallManaPotionConsumeHandler(), CreateLegacyHealthDefault(1)),
            (new MediumManaPotionConsumeHandler(), CreateLegacyHealthDefault(2)),
            (new LargeManaPotionConsumeHandler(), CreateLegacyHealthDefault(3)),
            (new SmallShieldPotionConsumeHandlerPlugIn(), CreateLegacyShieldDefault(25)),
            (new MediumShieldPotionConsumeHandlerPlugIn(), CreateLegacyShieldDefault(35)),
            (new LargeShieldPotionConsumeHandlerPlugIn(), CreateLegacyShieldDefault(45)),
            (new EliteHealingPotionConsumeHandlerPlugIn(), CreateLegacyEliteDefault(100)),
            (new EliteManaPotionConsumeHandlerPlugIn(), CreateLegacyEliteDefault(100)),
            (new MediumEliteHealingPotionConsumeHandlerPlugIn(), CreateLegacyEliteDefault(65)),
            (new EliteShieldPotionConsumeHandlerPlugIn(), CreateLegacyEliteDefault(65)),
        };

        foreach (var (handler, oldDefault) in configurations)
        {
            if (gameConfiguration.PlugInConfigurations.FirstOrDefault(configuration => configuration.TypeId == handler.GetType().GUID) is { } stored
                && stored.CustomConfiguration is { } json
                && DeserializeLegacyConfiguration(json) is { } current
                && Matches(current, oldDefault))
            {
                stored.SetConfiguration(handler.CreateDefaultConfig(), null);
            }
        }

        return ValueTask.CompletedTask;
    }

    private static LegacyRecoverConsumeHandlerConfiguration? DeserializeLegacyConfiguration(string json)
    {
        var parsed = JsonNode.Parse(json) ?? throw new JsonException("The potion handler configuration is empty.");
        var normalized = RemoveReferenceMetadata(parsed);
        var temporaryConfiguration = new PlugInConfiguration { CustomConfiguration = normalized.ToJsonString() };
        return temporaryConfiguration.GetConfiguration<LegacyRecoverConsumeHandlerConfiguration>(null);
    }

    private static JsonNode RemoveReferenceMetadata(JsonNode node)
    {
        if (node is JsonObject jsonObject)
        {
            if (jsonObject.TryGetPropertyValue("$values", out var values) && values is not null)
            {
                return RemoveReferenceMetadata(values);
            }

            var normalizedObject = new JsonObject();
            foreach (var (key, value) in jsonObject)
            {
                if (key != "$id")
                {
                    normalizedObject.Add(key, value is null ? null : RemoveReferenceMetadata(value));
                }
            }

            return normalizedObject;
        }

        if (node is JsonArray jsonArray)
        {
            var normalizedArray = new JsonArray();
            foreach (var value in jsonArray)
            {
                normalizedArray.Add(value is null ? null : RemoveReferenceMetadata(value));
            }

            return normalizedArray;
        }

        return node.DeepClone();
    }

    private static LegacyRecoverConsumeHandlerConfiguration CreateLegacyHealthDefault(int multiplier)
    {
        return new LegacyRecoverConsumeHandlerConfiguration
        {
            TotalRecoverPercentage = multiplier * 10,
            AdditionalRecoverMinusCharacterLevel = (multiplier + 1) * 50,
            RecoverDelayReductionByPotionLevel = 1.0 / 16.0,
            RecoverPercentageIncreaseByPotionLevel = 1,
            CooldownTime = TimeSpan.FromSeconds(0.5),
            RecoverSteps = CreateLegacySteps(),
        };
    }

    private static LegacyRecoverConsumeHandlerConfiguration CreateLegacyShieldDefault(double recoverPercentage)
    {
        return new LegacyRecoverConsumeHandlerConfiguration
        {
            TotalRecoverPercentage = recoverPercentage,
            RecoverDelayReductionByPotionLevel = 1.0 / 16.0,
            RecoverPercentageIncreaseByPotionLevel = 1,
            CooldownTime = TimeSpan.FromSeconds(0.5),
            RecoverSteps = CreateLegacySteps(),
        };
    }

    private static LegacyRecoverConsumeHandlerConfiguration CreateLegacyEliteDefault(double recoverPercentage)
    {
        return new LegacyRecoverConsumeHandlerConfiguration
        {
            TotalRecoverPercentage = recoverPercentage,
            CooldownTime = TimeSpan.FromSeconds(0.5),
        };
    }

    private static List<LegacyRecoverStep> CreateLegacySteps()
    {
        return
        [
            new LegacyRecoverStep { Delay = TimeSpan.FromMilliseconds(200), RecoverPercentage = 20 },
            new LegacyRecoverStep { Delay = TimeSpan.FromMilliseconds(600), RecoverPercentage = 60 },
            new LegacyRecoverStep { Delay = TimeSpan.FromMilliseconds(200), RecoverPercentage = 20 },
        ];
    }

    private static bool Matches(LegacyRecoverConsumeHandlerConfiguration current, LegacyRecoverConsumeHandlerConfiguration expected)
    {
        return current.TotalRecoverPercentage == expected.TotalRecoverPercentage
               && current.AdditionalRecoverMinusCharacterLevel == expected.AdditionalRecoverMinusCharacterLevel
               && current.RecoverDelayReductionByPotionLevel == expected.RecoverDelayReductionByPotionLevel
               && current.RecoverPercentageIncreaseByPotionLevel == expected.RecoverPercentageIncreaseByPotionLevel
               && current.CooldownTime == expected.CooldownTime
               && current.RecoverSteps is not null
               && current.RecoverSteps.SequenceEqual(expected.RecoverSteps);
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

    private sealed class LegacyRecoverStep : IEquatable<LegacyRecoverStep>
    {
        public TimeSpan Delay { get; set; }

        public int RecoverPercentage { get; set; }

        public bool Equals(LegacyRecoverStep? other)
        {
            return other is not null
                   && this.Delay == other.Delay
                   && this.RecoverPercentage == other.RecoverPercentage;
        }

        public override bool Equals(object? obj)
        {
            return obj is LegacyRecoverStep other && this.Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(this.Delay, this.RecoverPercentage);
        }
    }
}
