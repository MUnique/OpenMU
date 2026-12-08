// <copyright file="CraftingDowngradeOptionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Tests that an item option which a failed crafting removes from a downgraded item is deleted, too.
/// </summary>
[TestFixture]
public class CraftingDowngradeOptionTest
{
    /// <summary>
    /// The downgrade of third wings always removes the item option. It's deleted, so that it doesn't stay on the database without an item.
    /// </summary>
    [Test]
    public async ValueTask RemovedOptionIsDeletedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var definition = new Persistence.BasicModel.ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        var item = player.PersistenceContext.CreateNew<Item>();
        item.Definition = definition;
        item.Level = 9;
        item.Durability = 1;
        var optionLink = player.PersistenceContext.CreateNew<ItemOptionLink>();
        optionLink.ItemOption = new IncreasableItemOption { OptionType = ItemOptionTypes.Option };
        optionLink.Level = 1;
        item.ItemOptions.Add(optionLink);
        Assert.That(await player.TemporaryStorage!.AddItemAsync(item).ConfigureAwait(false), Is.True);

        var (result, _) = await new SimpleItemCraftingHandler(CreateFailingSettings(definition)).DoMixAsync(player, 0).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(CraftingResult.Failed));
        Assert.That(item.ItemOptions, Is.Empty);
        Assert.That(await player.PersistenceContext.GetByIdAsync<ItemOptionLink>(optionLink.GetId()).ConfigureAwait(false), Is.Null);
    }

    private static SimpleCraftingSettings CreateFailingSettings(ItemDefinition definition)
    {
        var settings = new Persistence.BasicModel.SimpleCraftingSettings { SuccessPercent = 0 };
        var requiredItem = new Persistence.BasicModel.ItemCraftingRequiredItem
        {
            MinimumAmount = 1,
            MaximumAmount = 1,
            MinimumItemLevel = 9,
            MaximumItemLevel = 9,
            SuccessResult = MixResult.StaysAsIs,
            FailResult = MixResult.ThirdWingsDowngradedRandom,
        };
        requiredItem.PossibleItems.Add(definition);
        settings.RequiredItems.Add(requiredItem);
        return settings;
    }
}
