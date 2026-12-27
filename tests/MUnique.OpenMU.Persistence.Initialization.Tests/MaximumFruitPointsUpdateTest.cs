// <copyright file="MaximumFruitPointsUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the character classes have their calculation of the maximum fruit points in new databases, and that
/// the <see cref="FixMaximumFruitPointsPlugInBase"/> brings existing databases to the same state.
/// </summary>
[TestFixture]
internal class MaximumFruitPointsUpdateTest
{
    private static IEnumerable<TestCaseData> Versions
    {
        get
        {
            yield return new TestCaseData(typeof(Version095d.DataInitialization), new FixMaximumFruitPointsPlugIn095D(), 1, 0).SetArgDisplayNames("0.95d");
            yield return new TestCaseData(typeof(Version097k.DataInitialization), new FixMaximumFruitPointsPlugIn097K(), 1, 0).SetArgDisplayNames("0.97k");
            yield return new TestCaseData(typeof(VersionSeasonSix.DataInitialization), new FixMaximumFruitPointsPlugInSeasonSix(), 2, 2).SetArgDisplayNames("Season 6");
        }
    }

    /// <summary>
    /// Tests a new database, the update of a database without the values, and that applying the update again changes nothing.
    /// </summary>
    /// <param name="initialization">The type of the data initialization of the version.</param>
    /// <param name="update">The update of the version.</param>
    /// <param name="gladiators">The expected number of magic gladiator classes.</param>
    /// <param name="lords">The expected number of dark lord classes.</param>
    [TestCaseSource(nameof(Versions))]
    public async Task UpdatedEqualsNewAsync(Type initialization, FixMaximumFruitPointsPlugInBase update, int gladiators, int lords)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await ((DataInitializationBase)Activator.CreateInstance(initialization, contextProvider, new NullLoggerFactory())!).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        AssertCalculations(configuration, gladiators, lords);

        foreach (var characterClass in configuration.CharacterClasses)
        {
            characterClass.FruitCalculation = FruitCalculationStrategy.Default;
        }

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        AssertCalculations(configuration, gladiators, lords);

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        AssertCalculations(configuration, gladiators, lords);
    }

    private static void AssertCalculations(GameConfiguration configuration, int gladiators, int lords)
    {
        Assert.That(GetClasses(configuration, FruitCalculationStrategy.MagicGladiator), Is.EquivalentTo(new[] { CharacterClassNumber.MagicGladiator, CharacterClassNumber.DuelMaster }.Take(gladiators)));
        Assert.That(GetClasses(configuration, FruitCalculationStrategy.DarkLord), Is.EquivalentTo(new[] { CharacterClassNumber.DarkLord, CharacterClassNumber.LordEmperor }.Take(lords)));
    }

    private static IEnumerable<CharacterClassNumber> GetClasses(GameConfiguration configuration, FruitCalculationStrategy calculation)
        => configuration.CharacterClasses.Where(c => c.FruitCalculation == calculation).Select(c => (CharacterClassNumber)c.Number);
}
