// <copyright file="DroppedItemPartialStackPersistenceTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests that the persistence context of a player who picks up a dropped item saves the durability,
/// which a partial stack lowered while the item was on the ground.
/// </summary>
[TestFixture]
public class DroppedItemPartialStackPersistenceTest
{
    /// <summary>
    /// The dropped item is attached with the durability which is saved on the database, and gets the lowered
    /// durability afterwards, so that the context saves it. Otherwise, the item would get its whole durability
    /// back when it's loaded the next time, and the partially stacked pieces would be duplicated.
    /// </summary>
    [Test]
    public async Task LoweredDurabilityIsChangedAfterAttachingAsync()
    {
        var player = await CreatePlayerWithMockedContextAsync().ConfigureAwait(false);
        var definition = new ItemDefinition { Group = 14, Number = 29, Width = 1, Height = 1, Durability = 5 };
        var stack = new Item { Definition = definition, Durability = 4, ItemSlot = 12 };
        Assert.That(await player.Inventory!.AddItemAsync(12, stack).ConfigureAwait(false), Is.True);
        var item = new Item { Definition = definition, Durability = 2 };
        double? durabilityWhenAttached = null;
        Mock.Get(player.PersistenceContext)
            .Setup(c => c.Attach(item))
            .Callback(() => durabilityWhenAttached = item.Durability);
        var dropped = new DroppedItem(item, new Point(1, 1), player.CurrentMap!, null, null, true);

        var (success, _) = await dropped.TryPickUpByAsync(player).ConfigureAwait(false);

        Assert.That(success, Is.True);
        Assert.That(stack.Durability, Is.EqualTo(5));
        Assert.That(durabilityWhenAttached, Is.EqualTo(2));
        Assert.That(item.Durability, Is.EqualTo(1));
        Assert.That(player.Inventory.Items, Does.Contain(item));
    }

    private static async ValueTask<Player> CreatePlayerWithMockedContextAsync()
    {
        var gameConfiguration = PlayerTestHelper.CreateGameConfiguration();
        var mapInitializer = new MapInitializer(gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var persistenceContextProvider = new Mock<IPersistenceContextProvider> { DefaultValue = DefaultValue.Mock };
        var gameContext = new GameContext(gameConfiguration, persistenceContextProvider.Object, mapInitializer, new NullLoggerFactory(), new PlugInManager(null, new NullLoggerFactory(), null, null), NullDropGenerator.Instance, new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;
        return await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
    }
}
