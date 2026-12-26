// <copyright file="TradeEndedPlugInTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlayerActions.Trade;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Trade;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests for <see cref="ITradeEndedPlugIn"/>.
/// </summary>
[TestFixture]
public class TradeEndedPlugInTests
{
    /// <summary>
    /// Tests that a completed trade is reported with the zen and the items of both participants.
    /// </summary>
    [Test]
    public async ValueTask CompletedTradeIsReportedWithBothOffersAsync()
    {
        var (requester, responder, recorder) = await OpenTradeAsync().ConfigureAwait(false);
        var item = await AddItemToTradeAsync(requester, 20).ConfigureAwait(false);
        await new TradeMoneyAction().TradeMoneyAsync(requester, 500_000).ConfigureAwait(false);
        await new TradeMoneyAction().TradeMoneyAsync(responder, 100_000).ConfigureAwait(false);

        await ConfirmAsync(requester, responder).ConfigureAwait(false);

        Assert.That(recorder.Ended, Has.Count.EqualTo(1));
        var args = recorder.Ended[0];
        Assert.That(args.Result, Is.EqualTo(TradeResult.Success));
        Assert.That(args.Requester.Trader, Is.SameAs(requester));
        Assert.That(args.Requester.Money, Is.EqualTo(500_000));
        Assert.That(args.Requester.Items, Is.EqualTo(new[] { item }));
        Assert.That(args.Responder.Trader, Is.SameAs(responder));
        Assert.That(args.Responder.Money, Is.EqualTo(100_000));
        Assert.That(args.Responder.Items, Is.Empty);

        // The plugin sees the settled state: the zen and the item are already with the partner.
        Assert.That(recorder.RequesterMoneyWhenReported, Is.EqualTo(19_600_000));
        Assert.That(recorder.ResponderMoneyWhenReported, Is.EqualTo(20_400_000));
        Assert.That(responder.Inventory!.ItemStorage.Items, Does.Contain(item));
    }

    /// <summary>
    /// Tests that a cancelled trade is reported with what the participants had offered, which they get back.
    /// </summary>
    [Test]
    public async ValueTask CancelledTradeIsReportedWithTheOffersAsync()
    {
        var (requester, responder, recorder) = await OpenTradeAsync().ConfigureAwait(false);
        var item = await AddItemToTradeAsync(responder, 20).ConfigureAwait(false);
        await new TradeMoneyAction().TradeMoneyAsync(requester, 500_000).ConfigureAwait(false);

        await new TradeCancelAction().CancelTradeAsync(requester).ConfigureAwait(false);

        Assert.That(recorder.Ended, Has.Count.EqualTo(1));
        var args = recorder.Ended[0];
        Assert.That(args.Result, Is.EqualTo(TradeResult.Cancelled));
        Assert.That(args.Requester.Money, Is.EqualTo(500_000));
        Assert.That(args.Responder.Items, Is.EqualTo(new[] { item }));
        Assert.That(recorder.RequesterMoneyWhenReported, Is.EqualTo(20_000_000));
        Assert.That(responder.Inventory!.ItemStorage.Items, Does.Contain(item));
    }

    /// <summary>
    /// Tests that a trade which fails because the inventory of the receiver is full is reported with the failure.
    /// </summary>
    [Test]
    public async ValueTask FailedTradeIsReportedAsync()
    {
        var (requester, responder, recorder) = await OpenTradeAsync().ConfigureAwait(false);
        var item = await AddItemToTradeAsync(requester, 20).ConfigureAwait(false);
        var secondItem = await AddItemToTradeAsync(requester, 21, 1).ConfigureAwait(false);
        for (byte slot = (byte)(InventoryConstants.LastEquippableItemSlotIndex + 1); slot < 64 + InventoryConstants.LastEquippableItemSlotIndex; slot++)
        {
            await responder.Inventory!.AddItemAsync(slot, CreateItem()).ConfigureAwait(false);
        }

        await ConfirmAsync(requester, responder).ConfigureAwait(false);

        Assert.That(recorder.Ended, Has.Count.EqualTo(1));
        Assert.That(recorder.Ended[0].Result, Is.EqualTo(TradeResult.FailedByFullInventory));
        Assert.That(recorder.Ended[0].Requester.Items, Is.EqualTo(new[] { item, secondItem }));
        Assert.That(requester.Inventory!.ItemStorage.Items, Does.Contain(item).And.Contain(secondItem));
    }

    /// <summary>
    /// Tests that a declined trade request isn't reported, because no trade was opened.
    /// </summary>
    [Test]
    public async ValueTask DeclinedRequestIsNotReportedAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var responder = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var recorder = new TradeEndedRecorder();
        requester.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<ITradeEndedPlugIn>(recorder);
        Assert.That(await new TradeRequestAction().RequestTradeAsync(requester, responder).ConfigureAwait(false), Is.True);

        await new TradeAcceptAction().HandleTradeAcceptAsync(responder, false).ConfigureAwait(false);

        Assert.That(recorder.Ended, Is.Empty);
    }

    /// <summary>
    /// Tests that a plugin which throws doesn't affect the trade.
    /// </summary>
    [Test]
    public async ValueTask FailingPlugInDoesNotAffectTheTradeAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var responder = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        requester.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        responder.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        var failing = new FailingTradeEndedPlugIn();
        requester.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<ITradeEndedPlugIn>(failing);
        requester.Money = 1_000;
        await new TradeRequestAction().RequestTradeAsync(requester, responder).ConfigureAwait(false);
        await new TradeAcceptAction().HandleTradeAcceptAsync(responder, true).ConfigureAwait(false);
        await new TradeMoneyAction().TradeMoneyAsync(requester, 400).ConfigureAwait(false);

        await ConfirmAsync(requester, responder).ConfigureAwait(false);

        Assert.That(failing.Calls, Is.EqualTo(1));
        Assert.That(requester.Money, Is.EqualTo(600));
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
    }

    private static async ValueTask<(Player Requester, Player Responder, TradeEndedRecorder Recorder)> OpenTradeAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var responder = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        requester.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        requester.Money = 20_000_000;
        responder.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        responder.Money = 20_000_000;
        foreach (var slot in new byte[] { 20, 21 })
        {
            await requester.Inventory!.AddItemAsync(slot, CreateItem()).ConfigureAwait(false);
            await responder.Inventory!.AddItemAsync(slot, CreateItem()).ConfigureAwait(false);
        }

        var recorder = new TradeEndedRecorder { Requester = requester, Responder = responder };
        requester.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<ITradeEndedPlugIn>(recorder);
        await new TradeRequestAction().RequestTradeAsync(requester, responder).ConfigureAwait(false);
        await new TradeAcceptAction().HandleTradeAcceptAsync(responder, true).ConfigureAwait(false);
        return (requester, responder, recorder);
    }

    private static async ValueTask<Item> AddItemToTradeAsync(Player owner, byte inventorySlot, byte tradeSlot = 0)
    {
        var item = owner.Inventory!.GetItem(inventorySlot)!;
        await new MoveItemAction().MoveItemAsync(owner, inventorySlot, Storages.Inventory, tradeSlot, Storages.Trade).ConfigureAwait(false);
        Assert.That(owner.TemporaryStorage!.Items, Does.Contain(item));
        return item;
    }

    private static async ValueTask ConfirmAsync(Player requester, Player responder)
    {
        var buttonAction = new TradeButtonAction();
        await buttonAction.TradeButtonChangedAsync(requester, TradeButtonState.Checked).ConfigureAwait(false);
        await buttonAction.TradeButtonChangedAsync(responder, TradeButtonState.Checked).ConfigureAwait(false);
    }

    private static Item CreateItem()
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Object.Definition = new ItemDefinition { Width = 1, Height = 1 };
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        return item.Object;
    }

    [System.Runtime.InteropServices.Guid("5D1B5C3E-7A4F-4E0B-9C86-3F2A6B1D8E47")]
    private sealed class TradeEndedRecorder : ITradeEndedPlugIn
    {
        public List<TradeEndedArgs> Ended { get; } = new();

        public Player? Requester { get; init; }

        public Player? Responder { get; init; }

        public long RequesterMoneyWhenReported { get; private set; }

        public long ResponderMoneyWhenReported { get; private set; }

        public ValueTask TradeEndedAsync(TradeEndedArgs args)
        {
            this.Ended.Add(args);
            this.RequesterMoneyWhenReported = this.Requester?.Money ?? 0;
            this.ResponderMoneyWhenReported = this.Responder?.Money ?? 0;
            return ValueTask.CompletedTask;
        }
    }

    [System.Runtime.InteropServices.Guid("0B7E2A59-64C1-4F3D-8A15-C9D4E7F06B32")]
    private sealed class FailingTradeEndedPlugIn : ITradeEndedPlugIn
    {
        public int Calls { get; private set; }

        public ValueTask TradeEndedAsync(TradeEndedArgs args)
        {
            this.Calls++;
            throw new InvalidOperationException($"Expected failure of the test plug-in, trade result: {args.Result}.");
        }
    }
}
