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

    /// <summary>
    /// Tests the update against the new database.
    /// </summary>
    [Test]
    public async Task UpdatedEqualsNewAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        var expected = Describe(gameConfiguration);

        // As before the update: Fire Scream has its frustum settings without an explosion, Dark Side has no settings.
        var fireScream = gameConfiguration.Skills.First(s => s.Number == 78).AreaSkillSettings!;
        fireScream.ExplosionChance = 0;
        fireScream.ExplosionDamageShare = 0;
        fireScream.ExplosionRadius = 0;
        fireScream.ExplosionDelay = TimeSpan.Zero;
        gameConfiguration.Skills.First(s => s.Number == 263).AreaSkillSettings = null;

        var oldPlugIn = new Guid("7E2F9B4A-D6C1-4F8E-A3B5-21E8C7F9D541");
        var configuration = context.CreateNew<MUnique.OpenMU.PlugIns.PlugInConfiguration>();
        configuration.TypeId = oldPlugIn;
        gameConfiguration.PlugInConfigurations.Add(configuration);

        await new SkillBehaviourAsDataUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(Describe(gameConfiguration), Is.EqualTo(expected));
        Assert.That(gameConfiguration.PlugInConfigurations.Any(c => c.TypeId == oldPlugIn), Is.False);
        Assert.That(expected, Does.Contain("78: 0.3 0.1 2 00:00:00.1000000 0")
            .And.Contain("263: 0 0 0 00:00:00 5 2 2 00:00:00.2000000"));
    }

    private static string Describe(GameConfiguration gameConfiguration) => string.Join(
        "\n",
        gameConfiguration.Skills.Where(s => Skills.Contains(s.Number)).OrderBy(s => s.Number).Select(s =>
            $"{s.Number}: {s.AreaSkillSettings?.ExplosionChance} {s.AreaSkillSettings?.ExplosionDamageShare} {s.AreaSkillSettings?.ExplosionRadius} {s.AreaSkillSettings?.ExplosionDelay} {s.AreaSkillSettings?.MaximumNumberOfTargets}"
            + $" {s.AreaSkillSettings?.MinimumNumberOfHitsPerTarget} {s.AreaSkillSettings?.MaximumNumberOfHitsPerTarget} {s.AreaSkillSettings?.DelayBetweenHits} {s.AreaSkillSettings?.HitChancePerDistanceMultiplier} {s.AreaSkillSettings?.ProjectileCount}"));
}
