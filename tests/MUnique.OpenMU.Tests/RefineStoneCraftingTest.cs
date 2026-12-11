// <copyright file="RefineStoneCraftingTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the <see cref="RefineStoneCrafting"/>.
/// </summary>
[TestFixture]
public class RefineStoneCraftingTest
{
    private GameConfiguration _gameConfiguration = null!;

    private IGameContext _gameContext = null!;

    /// <summary>
    /// Sets up the test environment by initializing the season 6 configuration data.
    /// </summary>
    [OneTimeSetUp]
    public async ValueTask SetupAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(0, false).ConfigureAwait(false);
        this._gameConfiguration = (await contextProvider.CreateNewConfigurationContext().GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        var mapInitializer = new MapInitializer(this._gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var gameContext = new GameContext(this._gameConfiguration, contextProvider, mapInitializer, new NullLoggerFactory(), new PlugInManager(null, new NullLoggerFactory(), null, null), NullDropGenerator.Instance, new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;
        this._gameContext = gameContext;
    }

    /// <summary>
    /// Tests that excellent items are linked to the higher refine stone and normal items to the lower refine stone,
    /// in both orders of the required items. A database doesn't keep the order in which they were added.
    /// </summary>
    /// <param name="lowerRefineStoneFirst">If set to <c>true</c>, the required item of the lower refine stone comes first.</param>
    /// <param name="excellentItems">The number of excellent items.</param>
    /// <param name="normalItems">The number of normal items.</param>
    [TestCase(false, 1, 0)]
    [TestCase(true, 1, 0)]
    [TestCase(false, 0, 1)]
    [TestCase(true, 0, 1)]
    [TestCase(true, 2, 3)]
    public async ValueTask ItemsAreLinkedToTheirRefineStoneAsync(bool lowerRefineStoneFirst, int excellentItems, int normalItems)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var blade = this._gameConfiguration.Items.First(d => d.Group == 0 && d.Number == 5);
        var excellentOption = blade.PossibleItemOptions.SelectMany(o => o.PossibleOptions).First(o => o.OptionType == ItemOptionTypes.Excellent);
        for (var i = 0; i < excellentItems + normalItems; i++)
        {
            var item = player.PersistenceContext.CreateNew<Item>();
            item.Definition = blade;
            item.Durability = blade.Durability;
            if (i < excellentItems)
            {
                var link = player.PersistenceContext.CreateNew<ItemOptionLink>();
                link.ItemOption = excellentOption;
                item.ItemOptions.Add(link);
            }

            Assert.That(await player.TemporaryStorage!.AddItemAsync(item).ConfigureAwait(false), Is.True);
        }

        var crafting = this._gameConfiguration.Monsters.SelectMany(m => m.ItemCraftings).First(c => c.ItemCraftingHandlerClassName == typeof(RefineStoneCrafting).FullName);
        var settings = new Persistence.BasicModel.SimpleCraftingSettings { SuccessPercent = crafting.SimpleCraftingSettings!.SuccessPercent };
        var requiredItems = crafting.SimpleCraftingSettings.RequiredItems.OrderBy(r => r.Reference == RefineStoneCrafting.LowerRefineStoneReference ? 0 : 1).ToList();
        if (!lowerRefineStoneFirst)
        {
            requiredItems.Reverse();
        }

        requiredItems.ForEach(settings.RequiredItems.Add);

        var result = new RefineStoneCrafting(settings).TryGetRequiredItems(player, out var links, out _);

        Assert.That(result, Is.Null);
        Assert.That(links.Where(l => l.ItemRequirement.Reference == RefineStoneCrafting.HigherRefineStoneReference).Sum(l => l.Items.Count()), Is.EqualTo(excellentItems));
        Assert.That(links.Where(l => l.ItemRequirement.Reference == RefineStoneCrafting.LowerRefineStoneReference).Sum(l => l.Items.Count()), Is.EqualTo(normalItems));
    }
}
