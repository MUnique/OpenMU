// <copyright file="BleedingDamageUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the bleeding effects have their damage in new databases, and that the
/// <see cref="SetBleedingDamagePlugIn"/> brings existing databases to the same state.
/// </summary>
[TestFixture]
internal class BleedingDamageUpdateTest
{
    /// <summary>
    /// The numbers of the requiem and the explosion effect with their damage.
    /// </summary>
    private const string Expected = "74: 0.6; 75: 0 + Bleeding Damage Multiplier * 1";

    /// <summary>
    /// Tests a new database, the update of a database without the damage, and that applying
    /// the update again keeps a damage which was changed by the server owner.
    /// </summary>
    [Test]
    public async Task UpdatedEqualsNewAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "new database");

        foreach (var boost in GetBoosts(configuration).Select(b => b.Boost))
        {
            boost.ConstantValue.Value = 1;
            boost.RelatedValues.Clear();
        }

        var update = new SetBleedingDamagePlugIn();
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "updated database");

        GetBoosts(configuration).First().Boost.ConstantValue.Value = 0.7f;
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(Expected.Replace("0.6", "0.7", StringComparison.Ordinal)), "second update");
    }

    private static IEnumerable<(short Number, PowerUpDefinitionValue Boost)> GetBoosts(GameConfiguration configuration)
        => configuration.MagicEffects
            .OrderBy(e => e.Number)
            .SelectMany(e => e.PowerUpDefinitions.Where(p => p.TargetAttribute == Stats.IsBleeding).Select(p => (e.Number, p.Boost!)));

    private static string Describe(GameConfiguration configuration) => string.Join(
        "; ",
        GetBoosts(configuration).Select(b => FormattableString.Invariant($"{b.Number}: {b.Boost.ConstantValue.Value}")
            + string.Concat(b.Boost.RelatedValues.Select(r => FormattableString.Invariant($" + {r.InputAttribute!.Designation} * {r.InputOperand}")))));
}
