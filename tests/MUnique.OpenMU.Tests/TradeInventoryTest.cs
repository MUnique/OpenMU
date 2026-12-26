// <copyright file="TradeInventoryTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlayerActions.PlayerStore;
using MUnique.OpenMU.GameLogic.PlayerActions.Trade;
using MUnique.OpenMU.GameLogic.PlayerShopCurrencies;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests that the inventory of a trader only changes through the trade, because a cancelled
/// trade restores the inventory backup which was created when the trade was opened.
/// </summary>
[TestFixture]
public class TradeInventoryTest
{
    private const byte StoreSlot = 204;
    private const byte InventorySlot = 20;
    private const int StartMoney = 20_000_000;
    private const int ItemPrice = 1_000_000;

    private readonly ItemDefinition _soldItemDefinition = new Persistence.BasicModel.ItemDefinition { Number = 1, Group = 0, Width = 1, Height = 2, Durability = 20 };

    /// <summary>
    /// Tests that a player who trades can't buy from a personal store, so that cancelling
    /// the trade can't give back the zen which was paid.
    /// </summary>
    [Test]
    public async ValueTask BuyerInTradeCantBuyAsync()
    {
        var (seller, buyer, tradePartner) = await this.CreatePlayersAsync().ConfigureAwait(false);
        var soldItem = await this.AddStoreItemAsync(seller).ConfigureAwait(false);
        seller.ShopStorage!.StoreOpen = true;
        await this.OpenTradeAsync(buyer, tradePartner).ConfigureAwait(false);

        await new BuyRequestAction().BuyItemAsync(buyer, seller, StoreSlot).ConfigureAwait(false);
        await new TradeCancelAction().CancelTradeAsync(buyer).ConfigureAwait(false);

        Mock.Get(buyer.ViewPlugIns.GetPlugIn<IPlayerShopBuyRequestResultPlugIn>()!).Verify(v => v.ShowResultAsync(seller, ItemBuyResult.ItemBlock, null), Times.Once);
        Assert.That(seller.ShopStorage.Items, Does.Contain(soldItem));
        Assert.That(buyer.Inventory!.Items, Does.Not.Contain(soldItem));
        Assert.That(buyer.Money, Is.EqualTo(StartMoney));
        Assert.That(seller.Money, Is.EqualTo(StartMoney));
    }

    /// <summary>
    /// Tests that nobody can buy from the store of a player who trades, so that cancelling
    /// the trade can't bring back the sold item.
    /// </summary>
    [Test]
    public async ValueTask SellerInTradeCantSellAsync()
    {
        var (seller, buyer, tradePartner) = await this.CreatePlayersAsync().ConfigureAwait(false);
        var soldItem = await this.AddStoreItemAsync(seller).ConfigureAwait(false);
        await this.OpenTradeAsync(seller, tradePartner).ConfigureAwait(false);

        // Not possible through the actions anymore, but the purchase has to be refused anyway.
        seller.ShopStorage!.StoreOpen = true;

        await new BuyRequestAction().BuyItemAsync(buyer, seller, StoreSlot).ConfigureAwait(false);

        Mock.Get(buyer.ViewPlugIns.GetPlugIn<IPlayerShopBuyRequestResultPlugIn>()!).Verify(v => v.ShowResultAsync(seller, ItemBuyResult.InTransaction, null), Times.Once);
        Assert.That(seller.ShopStorage.Items, Does.Contain(soldItem));
        Assert.That(buyer.Money, Is.EqualTo(StartMoney));
        Assert.That(seller.Money, Is.EqualTo(StartMoney));
    }

    /// <summary>
    /// Tests that a purchase is still possible while the buyer or seller has an unanswered party request.
    /// </summary>
    [Test]
    public async ValueTask BuyWithPendingPartyRequestSucceedsAsync()
    {
        var (seller, buyer, _) = await this.CreatePlayersAsync().ConfigureAwait(false);
        var soldItem = await this.AddStoreItemAsync(seller).ConfigureAwait(false);
        seller.ShopStorage!.StoreOpen = true;
        await seller.PlayerState.TryAdvanceToAsync(PlayerState.PartyRequest).ConfigureAwait(false);

        await new BuyRequestAction().BuyItemAsync(buyer, seller, StoreSlot).ConfigureAwait(false);

        Mock.Get(buyer.ViewPlugIns.GetPlugIn<IPlayerShopBuyRequestResultPlugIn>()!).Verify(v => v.ShowResultAsync(seller, ItemBuyResult.Success, soldItem), Times.Once);
        Assert.That(buyer.Money, Is.EqualTo(StartMoney - ItemPrice));
    }

    /// <summary>
    /// Tests that a trade can't be requested by or from a player with an open store.
    /// </summary>
    /// <param name="requesterHasStore">If set to <c>true</c>, the requester has the open store; otherwise, the requested player.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async ValueTask TradeRequestRefusedWithOpenStoreAsync(bool requesterHasStore)
    {
        var (seller, other, _) = await this.CreatePlayersAsync().ConfigureAwait(false);
        await this.AddStoreItemAsync(seller).ConfigureAwait(false);
        seller.ShopStorage!.StoreOpen = true;
        var (requester, requested) = requesterHasStore ? (seller, other) : (other, seller);

        var result = await new TradeRequestAction().RequestTradeAsync(requester, requested).ConfigureAwait(false);

        Assert.That(result, Is.False);
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(requested.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(requester.TradingPartner, Is.Null);
        Assert.That(requested.TradingPartner, Is.Null);
    }

    /// <summary>
    /// Tests that a trade isn't opened, when a store was opened after the trade was requested.
    /// </summary>
    [Test]
    public async ValueTask TradeAcceptRefusedWithOpenStoreAsync()
    {
        var (seller, requester, _) = await this.CreatePlayersAsync().ConfigureAwait(false);
        await this.AddStoreItemAsync(seller).ConfigureAwait(false);
        Assert.That(await new TradeRequestAction().RequestTradeAsync(requester, seller).ConfigureAwait(false), Is.True);
        seller.ShopStorage!.StoreOpen = true;

        await new TradeAcceptAction().HandleTradeAcceptAsync(seller, true).ConfigureAwait(false);

        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(seller.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(seller.BackupInventory, Is.Null);
        Assert.That(requester.BackupInventory, Is.Null);
    }

    /// <summary>
    /// Tests that a store can't be opened during a trade.
    /// </summary>
    [Test]
    public async ValueTask OpenStoreRefusedDuringTradeAsync()
    {
        var (seller, _, tradePartner) = await this.CreatePlayersAsync().ConfigureAwait(false);
        await this.AddStoreItemAsync(seller).ConfigureAwait(false);
        await this.OpenTradeAsync(seller, tradePartner).ConfigureAwait(false);

        await new OpenStoreAction().OpenStoreAsync(seller, "Test").ConfigureAwait(false);

        Assert.That(seller.ShopStorage!.StoreOpen, Is.False);
    }

    /// <summary>
    /// Tests that cancelling a trade gives back only the zen of the trade window,
    /// and doesn't revert other changes of the balance since the trade was opened.
    /// </summary>
    [Test]
    public async ValueTask CancelReturnsOnlyZenOfTradeWindowAsync()
    {
        var (trader, _, tradePartner) = await this.CreatePlayersAsync().ConfigureAwait(false);
        await this.OpenTradeAsync(trader, tradePartner).ConfigureAwait(false);
        await new TradeMoneyAction().TradeMoneyAsync(trader, 500_000).ConfigureAwait(false);
        trader.Money -= ItemPrice;

        await new TradeCancelAction().CancelTradeAsync(trader).ConfigureAwait(false);

        Assert.That(trader.Money, Is.EqualTo(StartMoney - ItemPrice));
        Assert.That(trader.TradingMoney, Is.Zero);
    }

    /// <summary>
    /// Tests that a trader can't drop an item, so that cancelling the trade can't bring it back.
    /// </summary>
    [Test]
    public async ValueTask DropRefusedDuringTradeAsync()
    {
        var (trader, _, tradePartner) = await this.CreatePlayersAsync().ConfigureAwait(false);
        var item = new Persistence.BasicModel.Item { Definition = this._soldItemDefinition, ItemSlot = InventorySlot, Durability = 20 };
        await trader.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        await this.OpenTradeAsync(trader, tradePartner).ConfigureAwait(false);

        await new DropItemAction().DropItemAsync(trader, InventorySlot, trader.Position).ConfigureAwait(false);

        Mock.Get(trader.ViewPlugIns.GetPlugIn<IItemDropResultPlugIn>()!).Verify(v => v.ItemDropResultAsync(InventorySlot, false), Times.Once);
        Assert.That(trader.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// Tests that a trader can't pick up anything, so that cancelling the trade can't make it disappear.
    /// </summary>
    [Test]
    public async ValueTask PickupRefusedDuringTradeAsync()
    {
        var (trader, _, tradePartner) = await this.CreatePlayersAsync().ConfigureAwait(false);
        await this.OpenTradeAsync(trader, tradePartner).ConfigureAwait(false);
        var item = new Persistence.BasicModel.Item { Definition = this._soldItemDefinition, Durability = 20 };
        var drop = new DroppedItem(item, trader.Position, trader.CurrentMap!, null, null);
        await trader.CurrentMap!.AddAsync(drop).ConfigureAwait(false);

        await new PickupItemAction().PickupItemAsync(trader, drop.Id).ConfigureAwait(false);

        Mock.Get(trader.ViewPlugIns.GetPlugIn<IItemPickUpFailedPlugIn>()!).Verify(v => v.ItemPickUpFailedAsync(ItemPickFailReason.General), Times.Once);
        Assert.That(trader.Inventory!.Items, Does.Not.Contain(item));
        Assert.That(trader.CurrentMap.GetDrop(drop.Id), Is.SameAs(drop));
    }

    private async ValueTask<(Player Seller, Player Buyer, Player TradePartner)> CreatePlayersAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        gameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        var players = new Player[3];
        for (var i = 0; i < players.Length; i++)
        {
            players[i] = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
            players[i].Attributes![Stats.Level] = 10;
            players[i].Money = StartMoney;
        }

        return (players[0], players[1], players[2]);
    }

    private async ValueTask OpenTradeAsync(Player requester, Player accepter)
    {
        Assert.That(await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false), Is.True);
        await new TradeAcceptAction().HandleTradeAcceptAsync(accepter, true).ConfigureAwait(false);
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
        Assert.That(accepter.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
    }

    private async ValueTask<Item> AddStoreItemAsync(Player seller)
    {
        var item = new Persistence.BasicModel.Item { Definition = this._soldItemDefinition, ItemSlot = StoreSlot, Durability = 20 };
        item.SetStorePrice(new ShopPrice(ItemPrice));
        await seller.ShopStorage!.AddItemAsync(StoreSlot, item).ConfigureAwait(false);
        return item;
    }
}
