// <copyright file="MasterSkillDisplayValuesTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the passive master skills with a fractional value display a percentage.
/// </summary>
[TestFixture]
internal class MasterSkillDisplayValuesTest
{
    private static readonly short[] SkillNumbers = [300, 305, 313, 354, 355, 415, 419, 451, 452, 453, 578, 583];

    /// <summary>
    /// Tests that no display formula of these skills is the formula of their fractional value, neither in a new
    /// database nor after updating one which has the old formulas. Applying the update twice changes nothing more.
    /// </summary>
    [Test]
    public async Task DisplayValuesAreNotTheValuesAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        var definitions = SkillNumbers.Select(n => gameConfiguration.Skills.Single(s => s.Number == n).MasterDefinition!).ToList();
        var expected = definitions.Select(d => d.DisplayValueFormula).ToList();
        Assert.That(definitions.Where(d => d.DisplayValueFormula == d.ValueFormula), Is.Empty);

        foreach (var definition in definitions)
        {
            definition.DisplayValueFormula = definition.ValueFormula;
        }

        var update = new FixMasterSkillDisplayValuesPlugInSeason6();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(definitions.Select(d => d.DisplayValueFormula), Is.EqualTo(expected));
    }
}
