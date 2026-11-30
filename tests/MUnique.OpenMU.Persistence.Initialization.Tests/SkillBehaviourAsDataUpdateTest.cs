// <copyright file="SkillBehaviourAsDataUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the <see cref="SkillBehaviourAsDataUpdatePlugIn"/> brings a database without the skill behaviour data to the
/// state of a new one, and removes the old plug-in's configuration.
/// </summary>
[TestFixture]
internal class SkillBehaviourAsDataUpdateTest
{
    private static readonly short[] Skills = [78, 263];

    private static readonly Guid OldPlugIn = new("7E2F9B4A-D6C1-4F8E-A3B5-21E8C7F9D541");

    /// <summary>
    /// Tests that the update brings a database without the data to the state of a new one, keeping the activation of
    /// the old plug-in: active or without configuration, Fire Scream explodes; deactivated, it doesn't.
    /// </summary>
    /// <param name="plugInState">The activation of the old plug-in's configuration, or <c>null</c> without one.</param>
    /// <param name="expectedChance">The expected explosion chance of Fire Scream.</param>
    [TestCase(true, 0.3)]
    [TestCase(false, 0)]
    [TestCase(null, 0.3)]
    public async Task UpdatedEqualsNewAsync(bool? plugInState, double expectedChance)
    {
        var (context, gameConfiguration) = await CreateAsync().ConfigureAwait(false);
        using var _ = context;
        var expected = Describe(gameConfiguration);
        Assert.That(expected, Does.Contain("78: 0.3 0.1 2 00:00:00.1000000 79 | ")
            .And.Contain("| 5 2 00:00:00.2000000"));

        // As before the update: neither skill has the settings.
        foreach (var skill in gameConfiguration.Skills.Where(s => Skills.Contains(s.Number)))
        {
            skill.ExplosionSettings = null;
            skill.RageSettings = null;
        }

        if (plugInState is { } isActive)
        {
            var configuration = context.CreateNew<MUnique.OpenMU.PlugIns.PlugInConfiguration>();
            configuration.TypeId = OldPlugIn;
            configuration.IsActive = isActive;
            gameConfiguration.PlugInConfigurations.Add(configuration);
        }

        await new SkillBehaviourAsDataUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(Describe(gameConfiguration), Is.EqualTo(expected.Replace("78: 0.3 ", $"78: {expectedChance} ", StringComparison.Ordinal)));
        Assert.That(gameConfiguration.PlugInConfigurations.Any(c => c.TypeId == OldPlugIn), Is.False);
    }

    /// <summary>
    /// Tests that applying the update a second time changes nothing, also not a switched off or customized explosion.
    /// </summary>
    [Test]
    public async Task ApplyingTwiceChangesNothingAsync()
    {
        var (context, gameConfiguration) = await CreateAsync().ConfigureAwait(false);
        using var _ = context;
        gameConfiguration.Skills.First(s => s.Number == 78).ExplosionSettings!.Chance = 0;
        gameConfiguration.Skills.First(s => s.Number == 263).RageSettings!.MaximumNumberOfTargets = 0;
        var expected = Describe(gameConfiguration);

        await new SkillBehaviourAsDataUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        await new SkillBehaviourAsDataUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(Describe(gameConfiguration), Is.EqualTo(expected));
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }

    private static string Describe(GameConfiguration gameConfiguration) => string.Join(
        "\n",
        gameConfiguration.Skills.Where(s => Skills.Contains(s.Number)).OrderBy(s => s.Number).Select(s =>
            $"{s.Number}: {s.ExplosionSettings?.Chance} {s.ExplosionSettings?.DamageShare} {s.ExplosionSettings?.Radius} {s.ExplosionSettings?.Delay} {s.ExplosionSettings?.Skill?.Number} |"
            + $" {s.RageSettings?.MaximumNumberOfTargets} {s.RageSettings?.NumberOfHitsPerTarget} {s.RageSettings?.DelayBetweenHits}"));
}
