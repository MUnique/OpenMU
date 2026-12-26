// <copyright file="SecondClassItemRequirementTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the items which require the second class can't be equipped by the first class.
/// </summary>
[TestFixture]
internal class SecondClassItemRequirementTest
{
    /// <summary>
    /// Tests that a new database qualifies the second class, but not the first class, for the items which require
    /// the second class.
    /// </summary>
    [Test]
    public async Task NewDatabaseRequiresSecondClassAsync()
    {
        var gameConfiguration = await CreateConfigurationAsync(new InMemoryPersistenceContextProvider()).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            foreach (var (group, number, firstClass) in SecondClassItemRequirementUpdatePlugIn.SecondClassItems)
            {
                var item = GetItem(gameConfiguration, group, number);
                var secondClass = gameConfiguration.CharacterClasses.Single(c => c.Number == (byte)firstClass).NextGenerationClass;
                Assert.That(item.QualifiedCharacters.Select(c => c.Number), Does.Not.Contain((byte)firstClass), $"{item.Name} must not be qualified for {firstClass}");
                Assert.That(item.QualifiedCharacters, Does.Contain(secondClass), $"{item.Name} must be qualified for the second class of {firstClass}");
            }
        });
    }

    /// <summary>
    /// Tests that the update removes the first classes from the items of an existing database, keeps the other
    /// classes, and that applying it twice doesn't change anything.
    /// </summary>
    [Test]
    public async Task UpdateRemovesFirstClassOfExistingDatabaseAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var gameConfiguration = await CreateConfigurationAsync(contextProvider).ConfigureAwait(false);
        foreach (var (group, number, firstClass) in SecondClassItemRequirementUpdatePlugIn.SecondClassItems)
        {
            var item = GetItem(gameConfiguration, group, number);
            var characterClass = gameConfiguration.CharacterClasses.Single(c => c.Number == (byte)firstClass);
            if (!item.QualifiedCharacters.Contains(characterClass))
            {
                item.QualifiedCharacters.Add(characterClass);
            }
        }

        var classCountsBefore = SecondClassItemRequirementUpdatePlugIn.SecondClassItems
            .Select(entry => (entry.Group, entry.Number)).Distinct()
            .ToDictionary(key => key, key => GetItem(gameConfiguration, key.Group, key.Number).QualifiedCharacters.Count);

        var update = new SecondClassItemRequirementUpdatePlugIn();
        for (var i = 0; i < 2; i++)
        {
            await update.ApplyUpdateAsync(contextProvider.CreateNewContext(), gameConfiguration).ConfigureAwait(false);
        }

        Assert.Multiple(() =>
        {
            foreach (var (group, number, firstClass) in SecondClassItemRequirementUpdatePlugIn.SecondClassItems)
            {
                var item = GetItem(gameConfiguration, group, number);
                Assert.That(item.QualifiedCharacters.Select(c => c.Number), Does.Not.Contain((byte)firstClass), $"{item.Name}, {firstClass}");
            }

            foreach (var ((group, number), countBefore) in classCountsBefore)
            {
                var removedClasses = SecondClassItemRequirementUpdatePlugIn.SecondClassItems.Count(entry => entry.Group == group && entry.Number == number);
                Assert.That(GetItem(gameConfiguration, group, number).QualifiedCharacters, Has.Count.EqualTo(countBefore - removedClasses));
            }
        });
    }

    private static async Task<GameConfiguration> CreateConfigurationAsync(InMemoryPersistenceContextProvider contextProvider)
    {
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        return (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
    }

    private static ItemDefinition GetItem(GameConfiguration gameConfiguration, byte group, short number)
    {
        return gameConfiguration.Items.Single(item => item.Group == group && item.Number == number);
    }
}
