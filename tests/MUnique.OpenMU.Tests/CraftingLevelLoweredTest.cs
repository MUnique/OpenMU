// <copyright file="CraftingLevelLoweredTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// Tests the <see cref="MixResult.LevelLowered"/> of a crafting which raises the level of an item.
/// </summary>
[TestFixture]
public class CraftingLevelLoweredTest
{
    private const byte ItemLevel = 5;

    private const byte LevelAfterFail = 2;

    /// <summary>
    /// Tests that a failed crafting keeps the item, lowers its level and rescales its durability.
    /// </summary>
    [Test]
    public async ValueTask FailureLowersTheLevelAsync()
    {
        var (player, item) = await CreatePlayerWithItemAsync().ConfigureAwait(false);

        var (result, _) = await new SimpleItemCraftingHandler(CreateSettings(0, LevelAfterFail)).DoMixAsync(player, 0).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(CraftingResult.Failed));
        Assert.That(player.TemporaryStorage!.Items, Does.Contain(item));
        Assert.That(item.Level, Is.EqualTo(LevelAfterFail));
        Assert.That(item.Durability, Is.EqualTo(11), "Half of the maximum durability at +2 (20 + 2).");
    }

    /// <summary>
    /// Tests that a failed crafting doesn't raise the level of an item which is already below the <see cref="ItemCraftingRequiredItem.LevelAfterFail"/>.
    /// </summary>
    [Test]
    public async ValueTask FailureDoesNotRaiseTheLevelAsync()
    {
        var (player, item) = await CreatePlayerWithItemAsync().ConfigureAwait(false);
        var durabilityBefore = item.Durability;

        var (result, _) = await new SimpleItemCraftingHandler(CreateSettings(0, ItemLevel + 1)).DoMixAsync(player, 0).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(CraftingResult.Failed));
        Assert.That(player.TemporaryStorage!.Items, Does.Contain(item));
        Assert.That(item.Level, Is.EqualTo(ItemLevel));
        Assert.That(item.Durability, Is.EqualTo(durabilityBefore));
    }

    /// <summary>
    /// Tests that a successful crafting raises the level as before, and keeps the item.
    /// </summary>
    [Test]
    public async ValueTask SuccessRaisesTheLevelAsync()
    {
        var (player, item) = await CreatePlayerWithItemAsync().ConfigureAwait(false);

        var (result, resultItem) = await new SimpleItemCraftingHandler(CreateSettings(100, LevelAfterFail)).DoMixAsync(player, 0).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(CraftingResult.Success));
        Assert.That(resultItem, Is.SameAs(item));
        Assert.That(player.TemporaryStorage!.Items, Does.Contain(item));
        Assert.That(item.Level, Is.EqualTo(ItemLevel + 1));
        Assert.That(item.Durability, Is.EqualTo(14), "Half of the maximum durability at +6 (20 + 8).");
    }

    private static async ValueTask<(Player Player, Item Item)> CreatePlayerWithItemAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var definition = new Persistence.BasicModel.ItemDefinition { Width = 1, Height = 1, Durability = 20 };
        definition.ItemSlot = new Persistence.BasicModel.ItemSlotType();
        var item = player.PersistenceContext.CreateNew<Item>();
        item.Definition = definition;
        item.Level = ItemLevel;

        // Half of the maximum durability at +5 (20 + 6), to see that it's rescaled instead of being restored.
        item.Durability = 13;
        Assert.That(await player.TemporaryStorage!.AddItemAsync(item).ConfigureAwait(false), Is.True);
        return (player, item);
    }

    private static SimpleCraftingSettings CreateSettings(byte successPercent, byte levelAfterFail)
    {
        var settings = new Persistence.BasicModel.SimpleCraftingSettings { SuccessPercent = successPercent };
        var requiredItem = new Persistence.BasicModel.ItemCraftingRequiredItem
        {
            MinimumAmount = 1,
            MaximumAmount = 1,
            MinimumItemLevel = ItemLevel,
            MaximumItemLevel = ItemLevel,
            Reference = 1,
            SuccessResult = MixResult.StaysAsIs,
            FailResult = MixResult.LevelLowered,
            LevelAfterFail = levelAfterFail,
        };
        settings.RequiredItems.Add(requiredItem);
        settings.ResultItems.Add(new Persistence.BasicModel.ItemCraftingResultItem { Reference = 1, AddLevel = 1 });
        return settings;
    }
}
