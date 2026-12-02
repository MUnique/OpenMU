// <copyright file="NewItemOptionLinkRemovalTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the removal of an option of an item which was just made persistent, e.g. picked up from the ground,
/// and whose option links didn't get an id yet.
/// </summary>
[TestFixture]
public class NewItemOptionLinkRemovalTest
{
    /// <summary>
    /// Tests that removing the option of such an item (e.g. when a Jewel of Life fails) removes exactly this option,
    /// and not the first one of the item, like the luck option.
    /// </summary>
    [Test]
    public void RemovingTheOptionKeepsTheLuck()
    {
        var luck = new IncreasableItemOption { OptionType = ItemOptionTypes.Luck };
        var option = new IncreasableItemOption { OptionType = ItemOptionTypes.Option };
        var droppedItem = new TemporaryItem { Definition = new ItemDefinition() };
        droppedItem.ItemOptions.Add(new ItemOptionLink { ItemOption = luck });
        droppedItem.ItemOptions.Add(new ItemOptionLink { ItemOption = option, Level = 3 });

        using var context = new InMemoryPersistenceContextProvider().CreateNewContext();
        var item = droppedItem.MakePersistent(context);
        var optionLink = item.ItemOptions.First(o => o.ItemOption?.OptionType == ItemOptionTypes.Option);

        Assert.That(item.ItemOptions.Remove(optionLink), Is.True);
        Assert.That(item.ItemOptions.Select(o => o.ItemOption), Is.EquivalentTo(new[] { luck }));
    }

    /// <summary>
    /// Tests that two different new option links without an id are not equal, but each one is equal to itself.
    /// </summary>
    [Test]
    public void NewLinksWithoutIdAreOnlyEqualToThemselves()
    {
        var droppedItem = new TemporaryItem { Definition = new ItemDefinition() };
        droppedItem.ItemOptions.Add(new ItemOptionLink());
        droppedItem.ItemOptions.Add(new ItemOptionLink());

        using var context = new InMemoryPersistenceContextProvider().CreateNewContext();
        var links = droppedItem.MakePersistent(context).ItemOptions.ToList();

        Assert.That(links[0], Is.Not.EqualTo(links[1]));
        Assert.That(links[0], Is.EqualTo(links[0]));
    }
}
