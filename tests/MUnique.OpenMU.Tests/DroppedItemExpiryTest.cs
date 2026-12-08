// <copyright file="DroppedItemExpiryTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests that a <see cref="DroppedItem"/> is either picked up or expires, but never both.
/// </summary>
[TestFixture]
public class DroppedItemExpiryTest
{
    /// <summary>
    /// A saved item which nobody picks up is deleted when it expires.
    /// </summary>
    [Test]
    public async Task ExpiredItemIsDeletedAsync()
    {
        var (dropper, destroyed) = await CreateDropperAsync().ConfigureAwait(false);
        var dropped = CreateDrop(dropper);

        await dropped.ExpireAsync().ConfigureAwait(false);

        Assert.That(destroyed.Items, Is.EqualTo(new[] { dropped.Item }));
    }

    /// <summary>
    /// When the remove timer elapses while a player picks the item up, the item is either picked up or deleted,
    /// but never both. Otherwise, the player gets an item which was deleted, and every later save of the player
    /// fails, because it updates a row which doesn't exist anymore.
    /// </summary>
    [Test]
    public async Task ItemIsEitherPickedUpOrDeletedAsync()
    {
        var (dropper, destroyed) = await CreateDropperAsync().ConfigureAwait(false);
        var dropped = CreateDrop(dropper);

        var expiry = dropped.ExpireAsync();
        var (success, _) = await dropped.TryPickUpByAsync(dropper).ConfigureAwait(false);
        await expiry.ConfigureAwait(false);

        Assert.That(success, Is.Not.EqualTo(destroyed.Items.Contains(dropped.Item)));
        Assert.That(dropper.Inventory!.Items.Contains(dropped.Item), Is.EqualTo(success));
    }

    /// <summary>
    /// When the remove timer elapses after a player picked the item up, the item isn't deleted.
    /// </summary>
    [Test]
    public async Task PickedUpItemIsNotDeletedWhenTheTimerElapsesAsync()
    {
        var (dropper, destroyed) = await CreateDropperAsync().ConfigureAwait(false);
        var dropped = CreateDrop(dropper);

        var (success, _) = await dropped.TryPickUpByAsync(dropper).ConfigureAwait(false);
        await dropped.ExpireAsync().ConfigureAwait(false);

        Assert.That(success, Is.True);
        Assert.That(dropper.Inventory!.Items, Does.Contain(dropped.Item));
        Assert.That(destroyed.Items, Is.Empty);
    }

    private static async Task<(Player Dropper, DestroyedItemsPlugIn Destroyed)> CreateDropperAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var destroyed = new DestroyedItemsPlugIn();
        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IItemDestroyedPlugIn>(destroyed);
        return (player, destroyed);
    }

    private static DroppedItem CreateDrop(Player dropper)
    {
        var item = new Item { Definition = new ItemDefinition { Width = 1, Height = 1, Durability = 1 }, Durability = 1 };
        return new DroppedItem(item, new Point(1, 1), dropper.CurrentMap!, dropper, null, true);
    }

    [Guid("4E1F5C8A-0B5D-4F0A-9A3E-6D2B7C1E9F40")]
    private sealed class DestroyedItemsPlugIn : IItemDestroyedPlugIn
    {
        public System.Collections.Immutable.ImmutableList<Item> Items { get; private set; } = System.Collections.Immutable.ImmutableList<Item>.Empty;

        public void ItemDestroyed(Item item)
        {
            this.Items = this.Items.Add(item);
        }
    }
}
