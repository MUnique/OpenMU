// <copyright file="KanturuDataUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests that the versioned Kanturu update brings an existing season 6 database
/// to the current Kanturu state, and that applying it twice is a no-op.
/// </summary>
/// <remarks>
/// The map and monster numbers are literals, because the initializers which
/// define them as constants are internal to the initialization project.
/// </remarks>
[TestFixture]
internal class KanturuDataUpdateTest
{
    private const byte KanturuEventMapNumber = 39;

    private const byte KanturuRelicsMapNumber = 38;

    private const short MayaBodyNumber = 364;

    /// <summary>
    /// Tests that the update ensures the Kanturu configuration, bosses and wave
    /// spawns, and that applying it twice doesn't duplicate anything.
    /// </summary>
    [Test]
    public async Task UpdateEnsuresKanturuDataOnExistingDatabaseAsync()
    {
        var (context, gameConfiguration) = await TestGameConfiguration.CreateSeason6Async().ConfigureAwait(false);
        using var _ = context;

        var update = new AddKanturuDataUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        var waveSpawnCount = CountWaveSpawns(gameConfiguration);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(gameConfiguration.MiniGameDefinitions.Any(d => d.Type == MiniGameType.Kanturu), Is.True);
        Assert.That(gameConfiguration.Monsters.Any(m => m.Number == MayaBodyNumber), Is.True);
        Assert.That(CountWaveSpawns(gameConfiguration), Is.EqualTo(waveSpawnCount).And.GreaterThan(0));
        var eventMap = gameConfiguration.Maps.First(m => m.Number == KanturuEventMapNumber);
        Assert.That(eventMap.SafezoneMap?.Number, Is.EqualTo(KanturuRelicsMapNumber));
        var definition = gameConfiguration.MiniGameDefinitions.First(d => d.Type == MiniGameType.Kanturu && d.GameLevel == 1);
        Assert.That(definition.MaximumPlayerCount, Is.EqualTo(15));
    }

    /// <summary>
    /// Tests that the update adds every monster of every wave when the map has no wave spawns yet.
    /// </summary>
    [Test]
    public async Task UpdateAddsAllMonstersOfEachWaveAsync()
    {
        var (context, gameConfiguration) = await TestGameConfiguration.CreateSeason6Async().ConfigureAwait(false);
        using var _ = context;
        var expected = GetWaveSpawns(gameConfiguration);
        RemoveWaveSpawns(gameConfiguration, _ => true);

        await new AddKanturuDataUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetWaveSpawns(gameConfiguration), Is.EquivalentTo(expected));
    }

    /// <summary>
    /// Tests that the update repairs the state which version 2 left behind (only the first
    /// monster of each wave), and keeps a start configuration which was customized since then.
    /// </summary>
    [Test]
    public async Task UpdateRepairsWavesOfVersion2Async()
    {
        var (context, gameConfiguration) = await TestGameConfiguration.CreateSeason6Async().ConfigureAwait(false);
        using var _ = context;
        var expected = GetWaveSpawns(gameConfiguration);
        var update = new AddKanturuDataUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).First(entry => entry.Key == update.Key).Version = 2;
        var knownWaves = new HashSet<byte>();
        RemoveWaveSpawns(gameConfiguration, spawn => !knownWaves.Add(spawn.WaveNumber));
        Assert.That(CountWaveSpawns(gameConfiguration), Is.LessThan(expected.Count));

        const string customConfiguration = "{ }";
        var startConfiguration = gameConfiguration.PlugInConfigurations.FirstOrDefault(c => c.TypeId == typeof(KanturuStartPlugIn).GUID);
        if (startConfiguration is null)
        {
            startConfiguration = context.CreateNew<PlugInConfiguration>();
            startConfiguration.TypeId = typeof(KanturuStartPlugIn).GUID;
            gameConfiguration.PlugInConfigurations.Add(startConfiguration);
        }

        startConfiguration.CustomConfiguration = customConfiguration;

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetWaveSpawns(gameConfiguration), Is.EquivalentTo(expected));
        Assert.That(startConfiguration.CustomConfiguration, Is.EqualTo(customConfiguration));
    }

    private static List<(byte Wave, short? Monster, short Quantity)> GetWaveSpawns(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Maps
            .First(m => m.Number == KanturuEventMapNumber)
            .MonsterSpawns
            .Where(s => s.SpawnTrigger == SpawnTrigger.OnceAtWaveStart)
            .Select(s => (s.WaveNumber, s.MonsterDefinition?.Number, s.Quantity))
            .ToList();
    }

    private static void RemoveWaveSpawns(GameConfiguration gameConfiguration, Func<MonsterSpawnArea, bool> predicate)
    {
        var spawns = gameConfiguration.Maps.First(m => m.Number == KanturuEventMapNumber).MonsterSpawns;
        foreach (var spawn in spawns.Where(s => s.SpawnTrigger == SpawnTrigger.OnceAtWaveStart).Where(predicate).ToList())
        {
            spawns.Remove(spawn);
        }
    }

    private static int CountWaveSpawns(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Maps
            .First(m => m.Number == KanturuEventMapNumber)
            .MonsterSpawns
            .Count(s => s.SpawnTrigger == SpawnTrigger.OnceAtWaveStart);
    }
}
