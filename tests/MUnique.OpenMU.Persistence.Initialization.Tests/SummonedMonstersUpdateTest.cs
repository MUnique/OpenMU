// <copyright file="SummonedMonstersUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the summon skills have their monsters in new databases, and that the
/// <see cref="SetSummonedMonstersPlugInBase"/> brings existing databases to the same state.
/// </summary>
[TestFixture]
internal class SummonedMonstersUpdateTest
{
    private const string OldSkills = "30:26 31:32 32:21 33:20 34:10 35:150";

    private const string AllSkills = OldSkills + " 36:151";

    private static IEnumerable<TestCaseData> Versions
    {
        get
        {
            yield return new TestCaseData(typeof(Version075.DataInitialization), new SetSummonedMonstersPlugIn075(), OldSkills).SetArgDisplayNames("0.75");
            yield return new TestCaseData(typeof(Version095d.DataInitialization), new SetSummonedMonstersPlugIn095D(), AllSkills).SetArgDisplayNames("0.95d");
            yield return new TestCaseData(typeof(Version097k.DataInitialization), new SetSummonedMonstersPlugIn097K(), AllSkills).SetArgDisplayNames("0.97k");
            yield return new TestCaseData(typeof(VersionSeasonSix.DataInitialization), new SetSummonedMonstersPlugInSeasonSix(), AllSkills).SetArgDisplayNames("Season 6");
        }
    }

    /// <summary>
    /// Tests a new database, the update of a database without the monsters, and that applying
    /// the update again keeps a monster which was changed by the server owner.
    /// </summary>
    /// <param name="initialization">The type of the data initialization of the version.</param>
    /// <param name="update">The update of the version.</param>
    /// <param name="expected">The expected numbers of the skills and their monsters.</param>
    [TestCaseSource(nameof(Versions))]
    public async Task UpdatedEqualsNewAsync(Type initialization, SetSummonedMonstersPlugInBase update, string expected)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await ((DataInitializationBase)Activator.CreateInstance(initialization, contextProvider, new NullLoggerFactory())!).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        Assert.That(Describe(configuration), Is.EqualTo(expected), "new database");
        Assert.That(configuration.Skills.Where(s => s.SkillType == SkillType.SummonMonster).Select(s => s.SummonedMonster), Has.All.Not.Null);

        foreach (var skill in configuration.Skills)
        {
            skill.SummonedMonster = null;
        }

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(expected), "updated database");

        configuration.Skills.First(s => s.Number == 30).SummonedMonster = configuration.Monsters.First(m => m.Number == 32);
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(expected.Replace("30:26", "30:32", StringComparison.Ordinal)), "second update");
    }

    private static string Describe(GameConfiguration configuration) => string.Join(
        " ",
        configuration.Skills.Where(s => s.SummonedMonster is not null).OrderBy(s => s.Number).Select(s => $"{s.Number}:{s.SummonedMonster!.Number}"));
}
