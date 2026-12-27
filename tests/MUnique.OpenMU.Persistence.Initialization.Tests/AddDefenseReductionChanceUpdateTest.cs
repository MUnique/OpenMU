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
}
