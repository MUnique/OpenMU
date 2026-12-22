// <copyright file="ItemCraftingRunCountTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.GameServer.MessageHandler.Items;

/// <summary>
/// Tests for craftings which are executed more than once at a time.
/// </summary>
[TestFixture]
public class ItemCraftingRunCountTests
{
    private const short CraftingNumber = 300;

    private const int Price = 1000;

    private const int InitialMoney = 100_000;

    /// <summary>
    /// Tests that the preview shows the highest number of runs which the items allow, with the price of all runs.
    /// </summary>
    [Test]
    public async ValueTask PreviewShowsTheRunsOfTheItemsAsync()
    {
        var (player, crafting, _) = await PrepareAsync(maximumRunCount: 3, ingredientCount: 2).ConfigureAwait(false);

        await new ItemCraftAction().ShowCraftingPreviewAsync(player).ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingPreviewPlugIn>()!)
            .Verify(p => p.ShowCraftingPreviewAsync(crafting, 100, 2 * Price, 2), Times.Once);
    }

    /// <summary>
    /// Tests that a crafting which runs only once doesn't match the items of more than one run.
    /// </summary>
    [Test]
    public async ValueTask PreviewOfSingleRunCraftingDoesNotMatchMoreItemsAsync()
    {
        var (player, _, _) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 2).ConfigureAwait(false);

        await new ItemCraftAction().ShowCraftingPreviewAsync(player).ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingPreviewPlugIn>()!)
            .Verify(p => p.ShowCraftingPreviewAsync(null, 0, 0, 0), Times.Once);
    }

    /// <summary>
    /// Tests that the extended mix request with a run count consumes the items of all runs,
    /// creates the result of each successful run, and takes the price of all runs.
    /// </summary>
    [Test]
    public async ValueTask MixExecutesAllRunsAsync()
    {
        var (player, _, resultDefinition) = await PrepareAsync(maximumRunCount: 3, ingredientCount: 3).ConfigureAwait(false);

        await new ChaosMixHandlerPlugIn().HandlePacketAsync(player, new byte[] { 0xC1, 0x07, 0x86, 0x2C, 0x01, 0x00, 0x03 }).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Select(i => i.Definition), Is.EqualTo(Enumerable.Repeat(resultDefinition, 3)));
            Assert.That(player.Money, Is.EqualTo(InitialMoney - (3 * Price)));
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.Success, null), Times.Once);
    }

    /// <summary>
    /// Tests that a run count above the maximum of the crafting is refused and changes nothing.
    /// </summary>
    [Test]
    public async ValueTask MixRefusesRunCountAboveMaximumAsync()
    {
        var (player, _, _) = await PrepareAsync(maximumRunCount: 2, ingredientCount: 3).ConfigureAwait(false);

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0, 3).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Count(), Is.EqualTo(3));
            Assert.That(player.Money, Is.EqualTo(InitialMoney));
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null), Times.Once);
    }

    /// <summary>
    /// Tests that each run of a crafting with <see cref="SimpleCraftingSettings.MultipleAllowed"/> creates one result
    /// per referenced item of its own run, not per referenced item of all runs.
    /// </summary>
    [Test]
    public async ValueTask MultipleAllowedRunCreatesResultsOfItsOwnItemsAsync()
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount: 2, ingredientCount: 2).ConfigureAwait(false);
        crafting.SimpleCraftingSettings!.MultipleAllowed = true;
        var required = crafting.SimpleCraftingSettings.RequiredItems.Single();
        required.Reference = 1;
        required.MaximumAmount = 0;

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0, 2).ConfigureAwait(false);

        Assert.That(player.TemporaryStorage!.Items.Select(i => i.Definition), Is.EqualTo(Enumerable.Repeat(resultDefinition, 2)));
    }

    /// <summary>
    /// Tests that a mix of more than one run is refused before anything is paid or consumed,
    /// when the result items of all runs don't fit into the crafting dialog.
    /// </summary>
    [Test]
    public async ValueTask MixRefusesRunsWhoseResultsDoNotFitAsync()
    {
        var (player, _, resultDefinition) = await PrepareAsync(maximumRunCount: 3, ingredientCount: 3).ConfigureAwait(false);
        resultDefinition.Width = 4;
        resultDefinition.Height = 4;

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0, 3).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Count(), Is.EqualTo(3));
            Assert.That(player.Money, Is.EqualTo(InitialMoney));
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.TooManyItems, null), Times.Once);
    }

    /// <summary>
    /// Tests that a mix of one run is refused before anything is paid or consumed, when its result doesn't fit into the crafting dialog.
    /// </summary>
    [Test]
    public async ValueTask MixRefusesASingleRunWhoseResultDoesNotFitAsync()
    {
        var (player, _, resultDefinition) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 1).ConfigureAwait(false);
        resultDefinition.Width = 2;
        resultDefinition.Height = 5;

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Count(), Is.EqualTo(1));
            Assert.That(player.Money, Is.EqualTo(InitialMoney));
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.TooManyItems, null), Times.Once);
    }

    /// <summary>
    /// Tests that a result item which doesn't fit into the crafting dialog is dropped next to the player instead of being lost,
    /// and that the backup of the inventory is cleared, so that a disconnect doesn't restore the consumed items next to the dropped result.
    /// </summary>
    [Test]
    public async ValueTask ResultWhichDoesNotFitIsDroppedAsync()
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 1).ConfigureAwait(false);
        resultDefinition.Width = 2;
        resultDefinition.Height = 5;
        Assert.That(player.BackupInventory, Is.Not.Null);

        // Without the space check, which refuses such a mix before (MixRefusesASingleRunWhoseResultDoesNotFitAsync).
        await new SpaceUncheckedCraftingHandler(crafting.SimpleCraftingSettings!).DoMixAsync(player, 0).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items, Is.Empty);
            Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 1).OfType<DroppedItem>().Select(d => d.Item.Definition), Is.EqualTo(new[] { resultDefinition }));
            Assert.That(player.BackupInventory, Is.Null);
        });
    }

    /// <summary>
    /// Tests that a result item which is bound to the character is not dropped, when it doesn't fit into the crafting dialog.
    /// </summary>
    [Test]
    public async ValueTask BoundResultWhichDoesNotFitIsNotDroppedAsync()
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 1).ConfigureAwait(false);
        resultDefinition.Width = 2;
        resultDefinition.Height = 5;
        resultDefinition.IsBoundToCharacter = true;

        var (result, _) = await new SpaceUncheckedCraftingHandler(crafting.SimpleCraftingSettings!).DoMixAsync(player, 0).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(CraftingResult.Failed));
            Assert.That(player.TemporaryStorage!.Items, Is.Empty);
            Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 1), Is.Empty);
            Assert.That(player.BackupInventory, Is.Null);
        });
    }

    /// <summary>
    /// Tests that a crafting whose failed run keeps items runs only once: a request and a preview of more runs are refused.
    /// </summary>
    [Test]
    public async ValueTask CraftingWhoseFailedRunKeepsItemsRunsOnlyOnceAsync()
    {
        var (player, crafting, _) = await PrepareAsync(maximumRunCount: 2, ingredientCount: 2).ConfigureAwait(false);
        crafting.SimpleCraftingSettings!.RequiredItems.Single().FailResult = MixResult.StaysAsIs;

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0, 2).ConfigureAwait(false);
        await new ItemCraftAction().ShowCraftingPreviewAsync(player).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Count(), Is.EqualTo(2));
            Assert.That(player.Money, Is.EqualTo(InitialMoney));
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null), Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingPreviewPlugIn>()!)
            .Verify(p => p.ShowCraftingPreviewAsync(It.IsAny<ItemCrafting?>(), It.IsAny<byte>(), It.IsAny<int>(), It.Is<byte>(runCount => runCount > 0)), Times.Never);
    }

    /// <summary>
    /// Tests that the pieces of one stack of referenced items are split over the runs, so that each run creates one result per piece.
    /// </summary>
    [Test]
    public async ValueTask StackIsSplitOverTheRunsAsync()
    {
        var (player, _, resultDefinition) = await PrepareStackAsync(maximumRunCount: 2, pieces: 2).ConfigureAwait(false);

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0, 2).ConfigureAwait(false);

        Assert.That(player.TemporaryStorage!.Items.Select(i => i.Definition), Is.EqualTo(Enumerable.Repeat(resultDefinition, 2)));
    }

    /// <summary>
    /// Tests that a single run with a stack of referenced items creates one result per piece.
    /// </summary>
    [Test]
    public async ValueTask SingleRunCreatesOneResultPerPieceOfAStackAsync()
    {
        var (player, _, resultDefinition) = await PrepareStackAsync(maximumRunCount: 1, pieces: 3).ConfigureAwait(false);

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0).ConfigureAwait(false);

        Assert.That(player.TemporaryStorage!.Items.Select(i => i.Definition), Is.EqualTo(Enumerable.Repeat(resultDefinition, 3)));
    }

    /// <summary>
    /// Tests that each run gets the success rate of its own items, capped per run, instead of the average rate of all runs.
    /// The run with the lucky item is capped at 60 %, the other one keeps the base rate of 20 %; the price is the one of both rates.
    /// </summary>
    [Test]
    public async ValueTask EachRunGetsTheRateOfItsOwnItemsAsync()
    {
        var (player, crafting, _) = await PrepareAsync(maximumRunCount: 2, ingredientCount: 2).ConfigureAwait(false);
        var settings = crafting.SimpleCraftingSettings!;
        settings.SuccessPercent = 20;
        settings.SuccessPercentageAdditionForLuck = 50;
        settings.MaximumSuccessPercent = 60;
        settings.MoneyPerFinalSuccessPercentage = 10;
        player.TemporaryStorage!.Items.First().ItemOptions.Add(new ItemOptionLink { ItemOption = new IncreasableItemOption { OptionType = ItemOptionTypes.Luck } });

        var (error, _, successRate, price) = new SimpleItemCraftingHandler(settings).GetRequiredItemsAndPrice(player, 2);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Null);
            Assert.That(successRate, Is.EqualTo(20), "the preview shows the lowest rate of the runs");
            Assert.That(price, Is.EqualTo((Price + (10 * 60)) + (Price + (10 * 20))));
        });
    }

    /// <summary>
    /// Tests that the preview prefers one run, when the items match one run of a crafting with
    /// <see cref="SimpleCraftingSettings.MultipleAllowed"/>, which takes any number of referenced items.
    /// </summary>
    [Test]
    public async ValueTask PreviewPrefersOneRunAsync()
    {
        var (player, crafting, _) = await PrepareAsync(maximumRunCount: 5, ingredientCount: 4).ConfigureAwait(false);
        crafting.SimpleCraftingSettings!.MultipleAllowed = true;
        var required = crafting.SimpleCraftingSettings.RequiredItems.Single();
        required.Reference = 1;
        required.MaximumAmount = 0;

        await new ItemCraftAction().ShowCraftingPreviewAsync(player).ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingPreviewPlugIn>()!)
            .Verify(p => p.ShowCraftingPreviewAsync(crafting, 100, Price, 1), Times.Once);
    }

    /// <summary>
    /// Tests that a successful mix whose result was dropped, because it didn't fit, is reported as a success.
    /// </summary>
    [Test]
    public async ValueTask DroppedResultIsReportedAsSuccessAsync()
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 1).ConfigureAwait(false);
        resultDefinition.Width = 2;
        resultDefinition.Height = 5;

        var (result, _) = await new SpaceUncheckedCraftingHandler(crafting.SimpleCraftingSettings!).DoMixAsync(player, 0).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(CraftingResult.Success));
    }

    /// <summary>
    /// Tests that a single run counts an item as consumed when its success consumes it, because only a success creates a result.
    /// Like the First Wings: the 2 x 4 chaos weapon in columns 2 and 3 stays on a failure, and the 5 x 3 wings take its place on a success.
    /// </summary>
    [Test]
    public async ValueTask SingleRunResultFitsInPlaceOfAnItemWhichStaysOnlyOnFailureAsync()
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 0).ConfigureAwait(false);
        var required = crafting.SimpleCraftingSettings!.RequiredItems.Single();
        required.FailResult = MixResult.StaysAsIs;
        var weaponDefinition = required.PossibleItems.Single();
        weaponDefinition.Width = 2;
        weaponDefinition.Height = 4;
        await AddIngredientAsync(player, weaponDefinition, slot: 2).ConfigureAwait(false);
        resultDefinition.Width = 5;
        resultDefinition.Height = 3;

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Select(i => i.Definition), Is.EqualTo(new[] { resultDefinition }));
            Assert.That(player.Money, Is.EqualTo(InitialMoney - Price));
        });
    }

    /// <summary>
    /// Tests that a mix with one randomly selected result is refused, when one of the possible results doesn't fit,
    /// although a larger one does: the box has a 2 x 2 hole, which takes the 2 x 2 result, but not the 1 x 3 one.
    /// </summary>
    [Test]
    public async ValueTask MixRefusesARandomResultOfWhichOneShapeDoesNotFitAsync()
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 0).ConfigureAwait(false);
        var settings = crafting.SimpleCraftingSettings!;
        settings.ResultItemSelect = ResultItemSelection.Any;
        resultDefinition.Width = 2;
        resultDefinition.Height = 2;
        settings.ResultItems.Add(new ItemCraftingResultItem { ItemDefinition = new ItemDefinition { Width = 1, Height = 3, Durability = 1 }, Durability = 1 });

        // Two items which stay fill the box except columns 6 and 7 of rows 2 and 3, where the consumed ingredient lies.
        var wideFiller = new ItemDefinition { Width = 8, Height = 2, Durability = 1 };
        var filler = new ItemDefinition { Width = 6, Height = 2, Durability = 1 };
        var staying = new Mock<ItemCraftingRequiredItem>();
        staying.SetupAllProperties();
        staying.Setup(r => r.PossibleItems).Returns(new List<ItemDefinition> { wideFiller, filler });
        staying.Setup(r => r.RequiredItemOptions).Returns(new List<ItemOptionType>());
        staying.Object.MinimumAmount = 2;
        staying.Object.MaximumAmount = 2;
        staying.Object.SuccessResult = MixResult.StaysAsIs;
        staying.Object.FailResult = MixResult.StaysAsIs;
        settings.RequiredItems.Add(staying.Object);
        await AddIngredientAsync(player, wideFiller, slot: 0).ConfigureAwait(false);
        await AddIngredientAsync(player, filler, slot: 16).ConfigureAwait(false);
        await AddIngredientAsync(player, settings.RequiredItems.First().PossibleItems.Single(), slot: 22).ConfigureAwait(false);

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Count(), Is.EqualTo(3));
            Assert.That(player.Money, Is.EqualTo(InitialMoney));
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.TooManyItems, null), Times.Once);
    }

    /// <summary>
    /// Tests that a crafting with one randomly selected result out of more runs only once: over more runs, a mix
    /// of different candidates may not fit, although each candidate alone fits for all runs.
    /// </summary>
    [Test]
    public async ValueTask RandomResultOfMoreCandidatesRunsOnlyOnceAsync()
    {
        var (player, crafting, _) = await PrepareAsync(maximumRunCount: 2, ingredientCount: 2).ConfigureAwait(false);
        var settings = crafting.SimpleCraftingSettings!;
        settings.ResultItemSelect = ResultItemSelection.Any;
        settings.ResultItems.Add(new ItemCraftingResultItem { ItemDefinition = new ItemDefinition { Width = 1, Height = 1, Durability = 1 }, Durability = 1 });

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0, 2).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Count(), Is.EqualTo(2));
            Assert.That(player.Money, Is.EqualTo(InitialMoney));
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null), Times.Once);
    }

    /// <summary>
    /// Tests that a player who isn't allowed to do a crafting gets the error of its preconditions,
    /// even when its result wouldn't fit into the dialog.
    /// </summary>
    [Test]
    public async ValueTask PreconditionErrorComesBeforeTheSpaceCheckAsync()
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 1).ConfigureAwait(false);
        crafting.ItemCraftingHandlerClassName = typeof(RefusingCraftingHandler).AssemblyQualifiedName!;
        resultDefinition.Width = 2;
        resultDefinition.Height = 5;

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0).ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.CharacterLevelTooLow, null), Times.Once);
    }

    /// <summary>
    /// Tests that a successful mix which creates no result, like a refinery which rolled no stone, is reported as a failure.
    /// </summary>
    [Test]
    public async ValueTask SuccessWithoutResultIsReportedAsFailureAsync()
    {
        var (player, crafting, _) = await PrepareAsync(maximumRunCount: 1, ingredientCount: 1).ConfigureAwait(false);

        var (result, _) = await new NoResultCraftingHandler(crafting.SimpleCraftingSettings!).DoMixAsync(player, 0).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(CraftingResult.Failed));
    }

    /// <summary>
    /// Tests that a derived handler which checks only its settings runs as often as the crafting allows.
    /// </summary>
    [Test]
    public async ValueTask DerivedHandlerWhichChecksOnlyItsSettingsExecutesAllRunsAsync()
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount: 3, ingredientCount: 3).ConfigureAwait(false);
        crafting.ItemCraftingHandlerClassName = typeof(SettingsOnlyCraftingHandler).AssemblyQualifiedName!;

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0, 3).ConfigureAwait(false);

        Assert.That(player.TemporaryStorage!.Items.Select(i => i.Definition), Is.EqualTo(Enumerable.Repeat(resultDefinition, 3)));
    }

    /// <summary>
    /// Tests that a derived handler which checks more than its settings runs once, even when the crafting allows more:
    /// a request for more runs is refused and changes nothing.
    /// </summary>
    [Test]
    public async ValueTask DerivedHandlerWhichChecksMoreRunsOnlyOnceAsync()
    {
        var (player, crafting, _) = await PrepareAsync(maximumRunCount: 3, ingredientCount: 3).ConfigureAwait(false);
        crafting.ItemCraftingHandlerClassName = typeof(SingleRunCraftingHandler).AssemblyQualifiedName!;

        await new ItemCraftAction().MixItemsAsync(player, CraftingNumber, 0, 3).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items.Count(), Is.EqualTo(3));
            Assert.That(player.Money, Is.EqualTo(InitialMoney));
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemCraftingResultPlugIn>()!)
            .Verify(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null), Times.Once);
    }

    private static async ValueTask<(Player Player, ItemCrafting Crafting, ItemDefinition ResultDefinition)> PrepareStackAsync(byte maximumRunCount, byte pieces)
    {
        var (player, crafting, resultDefinition) = await PrepareAsync(maximumRunCount, ingredientCount: 1).ConfigureAwait(false);
        crafting.SimpleCraftingSettings!.MultipleAllowed = true;
        var required = crafting.SimpleCraftingSettings.RequiredItems.Single();
        required.Reference = 1;
        required.MaximumAmount = 0;
        var stack = player.TemporaryStorage!.Items.Single();
        stack.Definition!.Durability = pieces;
        stack.Durability = pieces;
        return (player, crafting, resultDefinition);
    }

    private static async ValueTask<(Player Player, ItemCrafting Crafting, ItemDefinition ResultDefinition)> PrepareAsync(byte maximumRunCount, int ingredientCount)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Money = InitialMoney;
        var ingredientDefinition = new ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        var resultDefinition = new ItemDefinition { Width = 1, Height = 1, Durability = 1 };

        var required = new Mock<ItemCraftingRequiredItem>();
        required.SetupAllProperties();
        required.Setup(r => r.PossibleItems).Returns(new List<ItemDefinition> { ingredientDefinition });
        required.Setup(r => r.RequiredItemOptions).Returns(new List<ItemOptionType>());
        required.Object.MinimumAmount = 1;
        required.Object.MaximumAmount = 1;
        required.Object.SuccessResult = MixResult.Disappear;
        required.Object.FailResult = MixResult.Disappear;

        var settings = new Mock<SimpleCraftingSettings>();
        settings.SetupAllProperties();
        settings.Setup(c => c.RequiredItems).Returns(new List<ItemCraftingRequiredItem> { required.Object });
        settings.Setup(c => c.ResultItems).Returns(new List<ItemCraftingResultItem> { new() { ItemDefinition = resultDefinition, Durability = 1 } });
        settings.Object.Money = Price;
        settings.Object.SuccessPercent = 100;

        var crafting = new ItemCrafting { Number = CraftingNumber, MaximumRunCount = maximumRunCount, SimpleCraftingSettings = settings.Object };
        var definition = new Mock<MonsterDefinition>();
        definition.SetupAllProperties();
        definition.Setup(d => d.ItemCraftings).Returns(new List<ItemCrafting> { crafting });
        definition.Object.NpcWindow = NpcWindow.ChaosMachine;
        await new TalkNpcAction().TalkToNpcAsync(player, new NonPlayerCharacter(null!, definition.Object, null!)).ConfigureAwait(false);

        for (byte i = 0; i < ingredientCount; i++)
        {
            await AddIngredientAsync(player, ingredientDefinition, i).ConfigureAwait(false);
        }

        return (player, crafting, resultDefinition);
    }

    private static async ValueTask AddIngredientAsync(Player player, ItemDefinition definition, byte slot)
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Setup(x => x.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(x => x.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        item.Object.Definition = definition;
        item.Object.Durability = 1;
        Assert.That(await player.TemporaryStorage!.AddItemAsync(slot, item.Object).ConfigureAwait(false), Is.True);
    }

    /// <summary>
    /// A handler whose successful mix creates no result, after checking what the mix hands over.
    /// </summary>
    private sealed class NoResultCraftingHandler : SimpleItemCraftingHandler
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="NoResultCraftingHandler"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        public NoResultCraftingHandler(SimpleCraftingSettings settings)
            : base(settings)
        {
        }

        /// <inheritdoc />
        protected override ValueTask<List<Item>> CreateOrModifyResultItemsAsync(IList<CraftingRequiredItemLink> requiredItems, Player player, byte socketSlot, byte successRate)
        {
            Assert.That(requiredItems, Is.Not.Empty);
            Assert.That(player.TemporaryStorage, Is.Not.Null);
            Assert.That(socketSlot, Is.Zero);
            Assert.That(successRate, Is.GreaterThan(0));
            return ValueTask.FromResult(new List<Item>());
        }
    }

    /// <summary>
    /// A handler whose preconditions refuse every player with an open crafting dialog.
    /// </summary>
    private sealed class RefusingCraftingHandler : SimpleItemCraftingHandler
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RefusingCraftingHandler"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        public RefusingCraftingHandler(SimpleCraftingSettings settings)
            : base(settings)
        {
        }

        /// <inheritdoc />
        protected override ValueTask<CraftingResult?> CheckPreconditionsAsync(Player player)
        {
            return ValueTask.FromResult<CraftingResult?>(player.TemporaryStorage is null ? CraftingResult.Failed : CraftingResult.CharacterLevelTooLow);
        }
    }

    /// <summary>
    /// A handler which doesn't check the space for its results, so that the last resort for a result which doesn't fit is reached.
    /// It only asks for an open dialog with items for at least one run.
    /// </summary>
    private sealed class SpaceUncheckedCraftingHandler : SimpleItemCraftingHandler
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SpaceUncheckedCraftingHandler"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        public SpaceUncheckedCraftingHandler(SimpleCraftingSettings settings)
            : base(settings)
        {
        }

        /// <inheritdoc />
        protected override bool ResultItemsFit(Player player, IList<CraftingRequiredItemLink> requiredItems, byte runCount)
        {
            return player.TemporaryStorage is not null && requiredItems.Count > 0 && runCount > 0;
        }
    }

    /// <summary>
    /// A derived handler which adds nothing to the checks of its settings.
    /// </summary>
    private sealed class SettingsOnlyCraftingHandler : SimpleItemCraftingHandler
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsOnlyCraftingHandler"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        public SettingsOnlyCraftingHandler(SimpleCraftingSettings settings)
            : base(settings)
        {
        }
    }

    /// <summary>
    /// A derived handler which declares that it checks more than its settings.
    /// </summary>
    private sealed class SingleRunCraftingHandler : SimpleItemCraftingHandler
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SingleRunCraftingHandler"/> class.
        /// </summary>
        /// <param name="settings">The settings.</param>
        public SingleRunCraftingHandler(SimpleCraftingSettings settings)
            : base(settings)
        {
        }

        /// <inheritdoc />
        protected override bool ChecksOnlyItsSettings => false;
    }
}
