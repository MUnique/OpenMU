// <copyright file="AddDefenseReductionChanceUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests for the <see cref="AddDefenseReductionChancePlugIn"/>.
/// </summary>
[TestFixture]
internal class AddDefenseReductionChanceUpdateTest
{
    /// <summary>
    /// Tests that only the effect of Fire Slash is changed. The effect of Beast Uppercut has the same number,
    /// and the database may return them in any order.
    /// </summary>
    /// <param name="fireSlashLast">If set to <c>true</c>, the effect of Fire Slash comes last.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ChangesOnlyFireSlashAsync(bool fireSlashLast)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        var fireSlash = configuration.Skills.First(s => s.Number == (short)SkillNumber.FireSlash).MagicEffectDef!;
        var beastUppercut = configuration.Skills.First(s => s.Number == (short)SkillNumber.BeastUppercut).MagicEffectDef!;
        Assert.That(beastUppercut.Number, Is.EqualTo(fireSlash.Number));

        fireSlash.Chance!.ConstantValue.Value = 0.2f;
        var last = fireSlashLast ? fireSlash : beastUppercut;
        configuration.MagicEffects.Remove(last);
        configuration.MagicEffects.Add(last);

        await new AddDefenseReductionChancePlugIn().ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        Assert.That(fireSlash.Chance!.ConstantValue.Value, Is.EqualTo(0.45f));
        Assert.That(beastUppercut.Chance!.ConstantValue.Value, Is.EqualTo(0.1f));
    }

    /// <summary>
    /// Tests that a database with the first version of the update is only repaired, when that version changed the wrong effect.
    /// </summary>
    /// <param name="fireSlash">The chance of Fire Slash before the update.</param>
    /// <param name="beastUppercut">The chance of Beast Uppercut before the update.</param>
    /// <param name="expectedFireSlash">The expected chance of Fire Slash.</param>
    /// <param name="expectedBeastUppercut">The expected chance of Beast Uppercut.</param>
    [TestCase(null, 0.45f, 0.45f, 0.1f, TestName = "The wrong effect was changed")]
    [TestCase(0.45f, 0.1f, 0.45f, 0.1f, TestName = "The right effect was changed")]
    [TestCase(0.3f, 0.2f, 0.3f, 0.2f, TestName = "The chances were changed by the server owner")]
    public async Task FirstVersionIsRepairedAsync(float? fireSlash, float beastUppercut, float expectedFireSlash, float expectedBeastUppercut)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        var update = new AddDefenseReductionChancePlugIn();
        var entry = (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).FirstOrDefault(e => e.Key == update.Key) ?? context.CreateNew<ConfigurationUpdate>();
        entry.Key = update.Key;
        entry.Version = 1;
        entry.InstalledAt = DateTime.UtcNow;
        var fireSlashEffect = configuration.Skills.First(s => s.Number == (short)SkillNumber.FireSlash).MagicEffectDef!;
        var beastUppercutEffect = configuration.Skills.First(s => s.Number == (short)SkillNumber.BeastUppercut).MagicEffectDef!;
        beastUppercutEffect.Chance!.ConstantValue.Value = beastUppercut;
        if (fireSlash is { } chance)
        {
            fireSlashEffect.Chance!.ConstantValue.Value = chance;
        }
        else
        {
            fireSlashEffect.Chance = null;
        }

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        Assert.That(fireSlashEffect.Chance?.ConstantValue.Value, Is.EqualTo(expectedFireSlash));
        Assert.That(beastUppercutEffect.Chance.ConstantValue.Value, Is.EqualTo(expectedBeastUppercut));
        Assert.That(entry.Version, Is.EqualTo(2));
    }
}
