// <copyright file="MonsterSkillsUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the monsters have their special skills in new databases, and that the
/// updates bring existing databases to the same state.
/// </summary>
[TestFixture]
internal class MonsterSkillsUpdateTest
{
    private const string Expected =
        "309:2/30 309:3/30 355:14/30 358:15/30 359:16/30 360:17/30 361:18/20 361:19/20 361:21/20 362:23/30 362:24/30 363:23/30 363:24/30 "
        + "454:29/30 455:30/30 456:31/30 457:32/30 551:68/30 552:69/30 553:70/30 554:14/30 556:71/30 557:72/30 558:73/30 559:74/30 562:75/30 563:76/30 564:32/30 565:77/30";

    /// <summary>
    /// Tests a new database, the update of a database without the skills, and that applying
    /// the update again keeps skills which were changed by the server owner.
    /// </summary>
    [Test]
    public async Task UpdatedEqualsNewAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "new database");
        var newIds = GetIds(configuration);

        foreach (var monster in configuration.Monsters)
        {
            monster.Skills.Clear();
        }

        await ApplyUpdatesAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "updated database");
        Assert.That(GetIds(configuration), Is.EqualTo(newIds), "The ids should be the same as in a new database.");

        configuration.Monsters.First(m => m.Number == 454).Skills.Single().ChancePercent = 5;
        await ApplyUpdatesAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(Expected.Replace("454:29/30", "454:29/5", StringComparison.Ordinal)), "second update");
    }

    private static async ValueTask ApplyUpdatesAsync(IContext context, GameConfiguration configuration)
    {
        UpdatePlugInBase[] updates =
        [
            new AddRaklionMonsterSkillsUpdatePlugIn(),
            new AddAidaMonsterSkillsUpdatePlugIn(),
            new AddKanturuMonsterSkillsUpdatePlugIn(),
            new AddSwampOfCalmnessMonsterSkillsUpdatePlugIn(),
        ];
        foreach (var update in updates)
        {
            await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        }
    }

    private static string Describe(GameConfiguration configuration) => string.Join(
        " ",
        configuration.Monsters.OrderBy(m => m.Number).SelectMany(m => m.Skills.Select(s => $"{m.Number}:{s.Number}/{s.ChancePercent}")));

    private static IReadOnlyList<Guid> GetIds(GameConfiguration configuration) =>
        configuration.Monsters.OrderBy(m => m.Number).SelectMany(m => m.Skills).Select(s => s.GetId()).ToList();
}
