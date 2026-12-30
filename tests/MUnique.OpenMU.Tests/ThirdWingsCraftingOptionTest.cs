// <copyright file="ThirdWingsCraftingOptionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Tests the item option of the wings which are created by the <see cref="ThirdWingsCrafting"/>.
/// </summary>
[TestFixture]
public class ThirdWingsCraftingOptionTest
{
    /// <summary>
    /// About 6 % of the wings get an item option, so all kinds of options are rolled many times.
    /// </summary>
    private const int MixCount = 10000;

    /// <summary>
    /// Every successful mix results in wings, whichever item option is rolled, and each of the three options of the wings can be rolled.
    /// </summary>
    [Test]
    public async ValueTask EveryOptionCanBeRolledAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var ingredient = new Persistence.BasicModel.ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        var item = player.PersistenceContext.CreateNew<Item>();
        item.Definition = ingredient;
        item.Durability = 1;
        Assert.That(await player.TemporaryStorage!.AddItemAsync(item).ConfigureAwait(false), Is.True);

        var handler = new ThirdWingsCrafting(CreateSettings(ingredient, CreateWings()));
        var rolledOptions = new HashSet<int>();
        for (var i = 0; i < MixCount; i++)
        {
            var (result, wings) = await handler.DoMixAsync(player, 0).ConfigureAwait(false);

            Assert.That(result, Is.EqualTo(CraftingResult.Success));
            Assert.That(wings, Is.Not.Null);
            if (wings!.ItemOptions.SingleOrDefault() is { } link)
            {
                Assert.That(link.Level, Is.InRange(1, 3));
                rolledOptions.Add(link.ItemOption!.Number);
            }

            await player.TemporaryStorage.RemoveItemAsync(wings).ConfigureAwait(false);
            await player.PersistenceContext.DeleteAsync(wings).ConfigureAwait(false);
        }

        Assert.That(rolledOptions, Is.EquivalentTo(new[] { 0, 2, 3 }));
    }

    /// <summary>
    /// Creates wings with the options like the ones of the season 6 data: one definition with three possible options.
    /// </summary>
    private static ItemDefinition CreateWings()
    {
        var options = new Persistence.BasicModel.ItemOptionDefinition();
        foreach (var number in new[] { 2, 0, 3 })
        {
            options.PossibleOptions.Add(new Persistence.BasicModel.IncreasableItemOption { Number = number, OptionType = ItemOptionTypes.Option });
        }

        var wings = new Persistence.BasicModel.ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        wings.PossibleItemOptions.Add(options);
        return wings;
    }

    private static SimpleCraftingSettings CreateSettings(ItemDefinition ingredient, ItemDefinition wings)
    {
        var settings = new Persistence.BasicModel.SimpleCraftingSettings { SuccessPercent = 100 };
        var requiredItem = new Persistence.BasicModel.ItemCraftingRequiredItem
        {
            MinimumAmount = 1,
            MaximumAmount = 1,
            SuccessResult = MixResult.StaysAsIs,
        };
        requiredItem.PossibleItems.Add(ingredient);
        settings.RequiredItems.Add(requiredItem);
        settings.ResultItems.Add(new Persistence.BasicModel.ItemCraftingResultItem { ItemDefinition = wings });
        return settings;
    }
}
