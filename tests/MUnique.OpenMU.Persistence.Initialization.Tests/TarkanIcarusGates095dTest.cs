// <copyright file="TarkanIcarusGates095dTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that Tarkan and Icarus can be reached in the 0.95d data, through gates and warps.
/// </summary>
[TestFixture]
internal class TarkanIcarusGates095dTest
{
    private const byte LostTowerNumber = 4;
    private const byte AtlansNumber = 7;
    private const byte TarkanNumber = 8;
    private const byte IcarusNumber = 10;

    private static readonly short[] AddedEnterGateNumbers = [53, 55, 62, 64];

    /// <summary>
    /// Tests that a new database contains the gates and warps of Tarkan and Icarus.
    /// </summary>
    [Test]
    public async Task NewDatabaseContainsGatesAsync()
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        AssertGates(gameConfiguration);
    }

    /// <summary>
    /// Tests that the update adds the gates and warps to a database which doesn't have them,
    /// and that applying it twice doesn't add them twice.
    /// </summary>
    [Test]
    public async Task UpdateAddsGatesToExistingDatabaseAsync()
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var expectedWarps = gameConfiguration.WarpList.Select(w => (w.Index, w.Name.ValueInNeutralLanguage, w.Costs, w.LevelRequirement, w.Gate!.Map!.Number)).ToList();
        RemoveGates(gameConfiguration);

        var update = new AddGatesOfTarkanAndIcarusPlugIn095d();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        var exitGateCount = gameConfiguration.Maps.Sum(m => m.ExitGates.Count);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(gameConfiguration.Maps.Sum(m => m.ExitGates.Count), Is.EqualTo(exitGateCount));
        Assert.That(
            gameConfiguration.WarpList.Select(w => (w.Index, w.Name.ValueInNeutralLanguage, w.Costs, w.LevelRequirement, w.Gate!.Map!.Number)),
            Is.EquivalentTo(expectedWarps));
        AssertGates(gameConfiguration);
    }

    private static void AssertGates(GameConfiguration gameConfiguration)
    {
        GameMapDefinition GetMap(byte number) => gameConfiguration.Maps.Single(m => m.Number == number);
        EnterGate GetEnterGate(byte mapNumber, short gateNumber) => GetMap(mapNumber).EnterGates.Single(g => g.Number == gateNumber);

        Assert.Multiple(() =>
        {
            Assert.That(GetMap(TarkanNumber).ExitGates.Count(g => g.IsSpawnGate), Is.EqualTo(1), "spawn gate of Tarkan");
            Assert.That(GetEnterGate(AtlansNumber, 53).TargetGate!.Map!.Number, Is.EqualTo(TarkanNumber), "Atlans to Tarkan");
            Assert.That(GetEnterGate(TarkanNumber, 55).TargetGate!.Map!.Number, Is.EqualTo(AtlansNumber), "Tarkan to Atlans");
            Assert.That(GetEnterGate(LostTowerNumber, 62).TargetGate!.Map!.Number, Is.EqualTo(IcarusNumber), "Lost Tower to Icarus");
            Assert.That(GetEnterGate(IcarusNumber, 64).TargetGate!.Map!.Number, Is.EqualTo(LostTowerNumber), "Icarus to Lost Tower");

            Assert.That(gameConfiguration.WarpList.Select(w => (int)w.Index), Is.EquivalentTo(Enumerable.Range(1, 23)));
            Assert.That(gameConfiguration.WarpList.Select(w => w.Gate?.Map?.Number), Does.Contain((short)TarkanNumber).And.Contain((short)IcarusNumber).And.Contain((short)AtlansNumber));
        });
    }

    /// <summary>
    /// Removes the gates and warps of Tarkan and Icarus, like a configuration which was created before they existed.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    private static void RemoveGates(GameConfiguration gameConfiguration)
    {
        var atlansSpawnGate = gameConfiguration.Maps.Single(m => m.Number == AtlansNumber).ExitGates.Single(g => g.IsSpawnGate);
        var addedWarps = gameConfiguration.WarpList.Where(w => w.Index >= 15).ToList();
        var addedEnterGates = gameConfiguration.Maps.SelectMany(m => m.EnterGates.Where(g => AddedEnterGateNumbers.Contains(g.Number)).Select(g => (Map: m, Gate: g))).ToList();
        var addedExitGates = addedWarps.Select(w => w.Gate!)
            .Concat(addedEnterGates.Select(g => g.Gate.TargetGate!))
            .Concat(gameConfiguration.Maps.Single(m => m.Number == TarkanNumber).ExitGates)
            .Where(g => g != atlansSpawnGate)
            .Distinct()
            .ToList();

        foreach (var warp in addedWarps)
        {
            gameConfiguration.WarpList.Remove(warp);
        }

        foreach (var (map, gate) in addedEnterGates)
        {
            map.EnterGates.Remove(gate);
        }

        foreach (var gate in addedExitGates)
        {
            gate.Map!.ExitGates.Remove(gate);
        }
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Version095d.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
