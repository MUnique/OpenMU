// <copyright file="ReleaseItemForDropTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Persistence;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests <see cref="PlayerItemExtensions.ReleaseItemForDrop"/>, which hands an item, which a player drops,
/// over from the persistence context of the player to the ground.
/// </summary>
[TestFixture]
public class ReleaseItemForDropTest
{
    /// <summary>
    /// A saved item is detached from the context of the dropping player and dropped itself,
    /// so that only the context of the player who picks it up tracks it.
    /// </summary>
    [Test]
    public void SavedItemIsDetachedAndDropped()
    {
        var (player, _) = PlayerTestHelper.CreateRemotePlayer();
        var item = CreateItem();
        var context = Mock.Get(player.PersistenceContext);
        context.Setup(c => c.Detach(item)).Returns(true);

        var (droppedItem, wasPersisted) = player.ReleaseItemForDrop(item);

        Assert.That(droppedItem, Is.SameAs(item));
        Assert.That(wasPersisted, Is.True);
        context.Verify(c => c.Detach(item), Times.Once);
    }

    /// <summary>
    /// An item which was never saved is detached, too, but dropped as a temporary copy,
    /// so that the context of the player who picks it up inserts it, instead of updating a row which doesn't exist.
    /// </summary>
    [Test]
    public void UnsavedItemIsDroppedAsTemporaryCopy()
    {
        var (player, _) = PlayerTestHelper.CreateRemotePlayer();
        var item = CreateItem();
        var context = Mock.Get(player.PersistenceContext);
        context.Setup(c => c.Detach(item)).Returns(false);

        var (droppedItem, wasPersisted) = player.ReleaseItemForDrop(item);

        Assert.That(droppedItem, Is.InstanceOf<TemporaryItem>());
        Assert.That(droppedItem, Is.Not.SameAs(item));
        Assert.That(droppedItem.Definition, Is.SameAs(item.Definition));
        Assert.That(droppedItem.Level, Is.EqualTo(item.Level));
        Assert.That(droppedItem.Durability, Is.EqualTo(item.Durability));
        Assert.That(wasPersisted, Is.False);
        context.Verify(c => c.Detach(item), Times.Once);
    }

    private static BasicModel.Item CreateItem()
    {
        return new BasicModel.Item
        {
            Definition = new ItemDefinition { Width = 1, Height = 1, Durability = 10 },
            Level = 7,
            Durability = 5,
        };
    }
}
