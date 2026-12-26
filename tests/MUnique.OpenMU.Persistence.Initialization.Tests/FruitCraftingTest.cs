// <copyright file="FruitCraftingTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Persistence.Initialization.Updates;

/// <summary>
/// Tests the fruit crafting of the season 6 data: its crafting handler and the level table of its fruits.
/// </summary>
[TestFixture]
internal class FruitCraftingTest
{
    private const byte FruitCraftingNumber = 6;

    /// <summary>
    /// Tests that a new database has the fruit crafting with the simple crafting handler and the fruit level table.
    /// </summary>
    [Test]
    public async Task NewDatabaseHasFruitLevelTableAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        AssertFruitCrafting(GetFruitCrafting(gameConfiguration));
    }

    /// <summary>
    /// Tests that the update repairs a database which installed its first version: the fruit crafting loses the
    /// second wings crafting handler and gets the fruit level table. Applying it again changes nothing.
    /// </summary>
    [Test]
    public async Task PreviousVersionIsRepairedOnceAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var crafting = GetFruitCrafting(gameConfiguration);
        var table = crafting.SimpleCraftingSettings!.ResultItemLevelTable!;

        // The state of the first version: the second wings handler, which created fruits with fixed level weights.
        crafting.ItemCraftingHandlerClassName = typeof(SecondWingsCrafting).FullName!;
        crafting.SimpleCraftingSettings.ResultItemLevelTable = null;
        crafting.SimpleCraftingSettings.ResultItems.Single().RandomMaximumLevel = 0;
        gameConfiguration.WeightedValueTables.Remove(table);
        var update = new FixChaosMixesPlugInSeason6();
        var entry = await GetInstalledEntryAsync(context, update).ConfigureAwait(false);
        entry.Version = 1;
        var tableCount = gameConfiguration.WeightedValueTables.Count;

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        AssertFruitCrafting(crafting);
        Assert.That(gameConfiguration.WeightedValueTables, Has.Count.EqualTo(tableCount + 1));
        Assert.That(entry.Version, Is.EqualTo(update.Version));
    }

    /// <summary>
    /// Tests that the update keeps a level table which the fruit crafting already has, and its level range.
    /// </summary>
    [Test]
    public async Task UpdateKeepsOwnLevelTableAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var settings = GetFruitCrafting(gameConfiguration).SimpleCraftingSettings!;
        var ownTable = context.CreateNew<WeightedValueTable>();
        gameConfiguration.WeightedValueTables.Add(ownTable);
        settings.ResultItemLevelTable = ownTable;
        settings.ResultItems.Single().RandomMaximumLevel = 2;
        var update = new FixChaosMixesPlugInSeason6();
        (await GetInstalledEntryAsync(context, update).ConfigureAwait(false)).Version = 1;

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(settings.ResultItemLevelTable, Is.SameAs(ownTable));
        Assert.That(settings.ResultItems.Single().RandomMaximumLevel, Is.EqualTo(2));
    }

    private static void AssertFruitCrafting(ItemCrafting crafting)
    {
        var settings = crafting.SimpleCraftingSettings!;
        var resultItem = settings.ResultItems.Single();
        Assert.Multiple(() =>
        {
            Assert.That(crafting.ItemCraftingHandlerClassName, Is.Empty, "the simple crafting handler");
            Assert.That(resultItem.RandomMinimumLevel, Is.Zero);
            Assert.That(resultItem.RandomMaximumLevel, Is.EqualTo(4));
            Assert.That(settings.ResultItemLevelTable, Is.Not.Null);
            var weights = settings.ResultItemLevelTable!.Values.ToDictionary(v => v.Value, v => v.Weight);
            Assert.That(weights, Is.EquivalentTo(new Dictionary<int, double> { { 0, 30 }, { 1, 25 }, { 2, 20 }, { 3, 20 }, { 4, 5 } }));
        });
    }

    private static ItemCrafting GetFruitCrafting(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Monsters.Single(m => m.NpcWindow == NpcWindow.ChaosMachine).ItemCraftings.Single(c => c.Number == FruitCraftingNumber);
    }

    private static async Task<ConfigurationUpdate> GetInstalledEntryAsync(IContext context, IConfigurationUpdatePlugIn update)
    {
        return (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Single(entry => entry.Key == update.Key);
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateSeason6ConfigurationAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        var context = provider.CreateNewContext();
        return (context, (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single());
    }
}
