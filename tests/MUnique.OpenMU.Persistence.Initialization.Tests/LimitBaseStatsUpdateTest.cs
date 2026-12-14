// <copyright file="LimitBaseStatsUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the base stats are limited to 65000 in new databases, and that the update limits them in existing ones.
/// </summary>
[TestFixture]
internal class LimitBaseStatsUpdateTest
{
    private const float ExpectedMaximum = 65000;

    private static readonly AttributeDefinition[] BaseStats =
    [
        Stats.BaseStrength,
        Stats.BaseAgility,
        Stats.BaseVitality,
        Stats.BaseEnergy,
        Stats.BaseLeadership,
    ];

    /// <summary>
    /// Tests that a new database limits the base stats.
    /// </summary>
    /// <param name="version">The game version of the data initialization.</param>
    /// <returns>The async task.</returns>
    [TestCase("075")]
    [TestCase("095d")]
    [TestCase("Season6")]
    public async ValueTask NewDatabaseLimitsBaseStatsAsync(string version)
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync(version).ConfigureAwait(false);
        using var _ = context;

        AssertLimited(gameConfiguration);
    }

    /// <summary>
    /// Tests that the update limits the base stats of a database which was created without a maximum,
    /// and that applying it twice keeps the result.
    /// </summary>
    /// <param name="version">The game version of the data initialization and the update.</param>
    /// <returns>The async task.</returns>
    [TestCase("075")]
    [TestCase("095d")]
    [TestCase("Season6")]
    public async ValueTask UpdateLimitsBaseStatsAsync(string version)
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync(version).ConfigureAwait(false);
        using var _ = context;
        foreach (var attribute in GetBaseStats(gameConfiguration))
        {
            attribute.MaximumValue = null;
        }

        var update = CreateUpdate(version);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        AssertLimited(gameConfiguration);

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        AssertLimited(gameConfiguration);
    }

    /// <summary>
    /// Tests that the update keeps a maximum which an owner configured below the limit,
    /// and lowers one which is above it.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async ValueTask UpdateKeepsLowerMaximumAsync()
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync("Season6").ConfigureAwait(false);
        using var _ = context;
        var strength = gameConfiguration.Attributes.Single(a => a == Stats.BaseStrength);
        var agility = gameConfiguration.Attributes.Single(a => a == Stats.BaseAgility);
        strength.MaximumValue = 32767;
        agility.MaximumValue = 100000;

        await new LimitBaseStatsUpdatePlugInSeasonSix().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(strength.MaximumValue, Is.EqualTo(32767));
        Assert.That(agility.MaximumValue, Is.EqualTo(ExpectedMaximum));
    }

    private static IEnumerable<AttributeDefinition> GetBaseStats(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Attributes.Where(BaseStats.Contains);
    }

    private static void AssertLimited(GameConfiguration gameConfiguration)
    {
        var attributes = GetBaseStats(gameConfiguration).ToList();
        Assert.That(attributes, Has.Count.EqualTo(BaseStats.Length));
        Assert.That(attributes.Select(a => a.MaximumValue), Is.All.EqualTo(ExpectedMaximum));
    }

    private static UpdatePlugInBase CreateUpdate(string version)
    {
        return version switch
        {
            "075" => new LimitBaseStatsUpdatePlugIn075(),
            "095d" => new LimitBaseStatsUpdatePlugIn095d(),
            "Season6" => new LimitBaseStatsUpdatePlugInSeasonSix(),
            _ => throw new ArgumentException($"Unknown version {version}", nameof(version)),
        };
    }

    private static async ValueTask<(IContext Context, GameConfiguration GameConfiguration)> CreateConfigurationAsync(string version)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        DataInitializationBase dataInitialization = version switch
        {
            "075" => new Version075.DataInitialization(contextProvider, new NullLoggerFactory()),
            "095d" => new Version095d.DataInitialization(contextProvider, new NullLoggerFactory()),
            "Season6" => new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()),
            _ => throw new ArgumentException($"Unknown version {version}", nameof(version)),
        };

        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
