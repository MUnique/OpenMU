// <copyright file="TotalLevelRelationshipsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that every character class has the <see cref="Stats.TotalLevel"/> relationships, which the level requirements
/// of items are held against.
/// </summary>
[TestFixture]
internal class TotalLevelRelationshipsTest
{
    /// <summary>
    /// Tests that every character class of a new database of each version adds the level and the master level to the
    /// total level.
    /// </summary>
    /// <param name="version">The version.</param>
    [TestCase("0.75")]
    [TestCase("0.95d")]
    [TestCase("Season 6")]
    public async Task NewDatabaseHasTotalLevelRelationshipsAsync(string version)
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync(version).ConfigureAwait(false);
        using var _ = context;

        AssertRelationships(gameConfiguration);
    }

    /// <summary>
    /// Tests that the update adds the attribute and the relationships to a database which was created before they
    /// existed, and that applying it twice doesn't add them twice.
    /// </summary>
    /// <param name="version">The version.</param>
    [TestCase("0.75")]
    [TestCase("0.95d")]
    public async Task UpdateAddsTotalLevelRelationshipsAsync(string version)
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync(version).ConfigureAwait(false);
        using var _ = context;
        foreach (var combinations in gameConfiguration.CharacterClasses.Select(characterClass => characterClass.AttributeCombinations))
        {
            foreach (var relationship in combinations.Where(r => r.TargetAttribute?.Id == Stats.TotalLevel.Id).ToList())
            {
                combinations.Remove(relationship);
            }
        }

        gameConfiguration.Attributes.Remove(gameConfiguration.Attributes.Single(a => a.Id == Stats.TotalLevel.Id));

        AddTotalLevelRelationshipsPlugInBase update = version == "0.75" ? new AddTotalLevelRelationshipsPlugIn075() : new AddTotalLevelRelationshipsPlugIn095D();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(gameConfiguration.Attributes.Count(a => a.Id == Stats.TotalLevel.Id), Is.EqualTo(1));
        AssertRelationships(gameConfiguration);
    }

    /// <summary>
    /// Tests that the update adds only the missing relationship to a class which has one of the two.
    /// </summary>
    /// <param name="version">The version.</param>
    [TestCase("0.75")]
    [TestCase("0.95d")]
    public async Task UpdateAddsOnlyTheMissingRelationshipAsync(string version)
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync(version).ConfigureAwait(false);
        using var _ = context;
        var characterClass = gameConfiguration.CharacterClasses.First();
        characterClass.AttributeCombinations.Remove(characterClass.AttributeCombinations
            .Single(r => r.TargetAttribute?.Id == Stats.TotalLevel.Id && r.InputAttribute?.Id == Stats.MasterLevel.Id));

        AddTotalLevelRelationshipsPlugInBase update = version == "0.75" ? new AddTotalLevelRelationshipsPlugIn075() : new AddTotalLevelRelationshipsPlugIn095D();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        AssertRelationships(gameConfiguration);
    }

    private static void AssertRelationships(GameConfiguration gameConfiguration)
    {
        Assert.Multiple(() =>
        {
            foreach (var characterClass in gameConfiguration.CharacterClasses)
            {
                var inputs = characterClass.AttributeCombinations
                    .Where(r => r.TargetAttribute?.Id == Stats.TotalLevel.Id)
                    .Select(r => r.InputAttribute?.Id)
                    .ToList();
                Assert.That(inputs, Is.EquivalentTo(new Guid?[] { Stats.Level.Id, Stats.MasterLevel.Id }), characterClass.Name);
            }
        });
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateConfigurationAsync(string version)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        IDataInitializationPlugIn dataInitialization = version switch
        {
            "0.75" => new Version075.DataInitialization(contextProvider, new NullLoggerFactory()),
            "0.95d" => new Version095d.DataInitialization(contextProvider, new NullLoggerFactory()),
            _ => new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()),
        };
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
