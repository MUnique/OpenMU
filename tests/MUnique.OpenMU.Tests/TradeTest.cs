// <copyright file="TradeTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Character;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlayerActions.Trade;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.GameLogic.Views.Trade;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests for the trade actions.
/// </summary>
[TestFixture]
public class TradeTest
{
    /// <summary>
    /// Tests the trade request.
    /// </summary>
    [Test]
    public async ValueTask TestTradeRequestAsync()
    {
        var player = this.CreateTrader(PlayerState.EnteredWorld); // The player which will send the trade request
        var tradePartner = this.CreateTrader(PlayerState.EnteredWorld); // The player which will receive the trade request

        var packetHandler = new TradeRequestAction();
        var success = await packetHandler.RequestTradeAsync(player, tradePartner).ConfigureAwait(false);
        Assert.AreEqual(true, success);
        Assert.AreSame(tradePartner, player.TradeSession?.GetPartner(player));
        Assert.AreSame(player, tradePartner.TradeSession?.GetPartner(tradePartner));
        Assert.AreEqual(PlayerState.TradeRequested, player.PlayerState.CurrentState);
        Assert.AreEqual(PlayerState.TradeRequested, tradePartner.PlayerState.CurrentState);
        Mock.Get(tradePartner.ViewPlugIns.GetPlugIn<IShowTradeRequestPlugIn>()!).Verify(view => view!.ShowTradeRequestAsync(player), Times.Once);
    }

    /// <summary>
    /// Tests the trade response.
    /// </summary>
    [Test]
    public async ValueTask TestTradeResponseAsync()
    {
        var requester = this.CreateTrader(PlayerState.TradeRequested);
        var responder = this.CreateTrader(PlayerState.TradeRequested);
        TradeSession.Create(requester, responder);
        var responseHandler = new TradeAcceptAction();
        await responseHandler.HandleTradeAcceptAsync(responder, true).ConfigureAwait(false);
        Assert.AreEqual(requester.PlayerState.CurrentState, PlayerState.TradeOpened);
        Assert.AreEqual(responder.PlayerState.CurrentState, PlayerState.TradeOpened);
        Mock.Get(requester.ViewPlugIns.GetPlugIn<IShowTradeRequestAnswerPlugIn>()!).Verify(view => view!.ShowTradeRequestAnswerAsync(true), Times.Once);
    }

    /// <summary>
    /// Tests the cancellation of a trade.
    /// </summary>
    [Test]
    public async ValueTask TradeCancelTestAsync()
    {
        var trader1 = this.CreateTrader(PlayerState.TradeOpened);
        var trader2 = this.CreateTrader(PlayerState.TradeOpened);
        TradeSession.Create(trader1, trader2);
        var cancelTrader = new TradeCancelAction();
        await cancelTrader.CancelTradeAsync(trader1).ConfigureAwait(false);
        Assert.AreEqual(PlayerState.EnteredWorld, trader1.PlayerState.CurrentState);
        Assert.AreEqual(PlayerState.EnteredWorld, trader2.PlayerState.CurrentState);

        Mock.Get(trader1.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!).Verify(view => view!.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
        Mock.Get(trader2.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!).Verify(view => view!.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
    }

    /// <summary>
    /// Tests the finishing of a trade.
    /// </summary>
    [Test]
    public async ValueTask TradeFinishTestAsync()
    {
        var trader1 = this.CreateTrader(PlayerState.TradeOpened);
        var trader2 = this.CreateTrader(PlayerState.TradeOpened);
        TradeSession.Create(trader1, trader2);

        var gameContext = new Mock<IGameContext>();
        gameContext.Setup(c => c.PlugInManager).Returns(new PlugInManager(null, new NullLoggerFactory(), null, null));
        gameContext.Setup(c => c.PersistenceContextProvider).Returns(new InMemoryPersistenceContextProvider());

        Mock.Get(trader1).Setup(m => m.GameContext).Returns(gameContext.Object);
        Mock.Get(trader2).Setup(m => m.GameContext).Returns(gameContext.Object);

        var tradeButtonHandler = new TradeButtonAction();
        await tradeButtonHandler.TradeButtonChangedAsync(trader1, TradeButtonState.Unchecked).ConfigureAwait(false);
        Assert.AreEqual(trader1.PlayerState.CurrentState, PlayerState.TradeOpened);
        await tradeButtonHandler.TradeButtonChangedAsync(trader1, TradeButtonState.Checked).ConfigureAwait(false);
        Assert.AreEqual(trader1.PlayerState.CurrentState, PlayerState.TradeButtonPressed);
        Assert.AreEqual(trader2.PlayerState.CurrentState, PlayerState.TradeOpened);
        await tradeButtonHandler.TradeButtonChangedAsync(trader2, TradeButtonState.Checked).ConfigureAwait(false);
        Assert.AreEqual(trader1.PlayerState.CurrentState, PlayerState.EnteredWorld);
        Assert.AreEqual(trader2.PlayerState.CurrentState, PlayerState.EnteredWorld);
        Mock.Get(trader1.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!).Verify(view => view!.TradeFinishedAsync(TradeResult.Success), Times.Once);
        Mock.Get(trader2.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!).Verify(view => view!.TradeFinishedAsync(TradeResult.Success), Times.Once);
    }

    /// <summary>
    /// Tests a trade of items.
    /// </summary>
    [Test]
    public async ValueTask TradeItemsAsync()
    {
        var trader1 = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var trader2 = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var tradeRequestAction = new TradeRequestAction();
        var tradeResponseAction = new TradeAcceptAction();

        var item1 = this.GetItem();
        var item2 = this.GetItem();
        await trader1.Inventory!.AddItemAsync(20, item1).ConfigureAwait(false);
        await trader1.Inventory.AddItemAsync(21, item2).ConfigureAwait(false);
        await tradeRequestAction.RequestTradeAsync(trader1, trader2).ConfigureAwait(false);
        await tradeResponseAction.HandleTradeAcceptAsync(trader2, true).ConfigureAwait(false);
        var itemMoveAction = new MoveItemAction();
        await itemMoveAction.MoveItemAsync(trader1, 20, Storages.Inventory, 0, Storages.Trade).ConfigureAwait(false);
        await itemMoveAction.MoveItemAsync(trader1, 21, Storages.Inventory, 2, Storages.Trade).ConfigureAwait(false);
        Assert.That(trader1.TemporaryStorage!.Items.First(), Is.SameAs(item1));

        var tradeButtonHandler = new TradeButtonAction();
        await tradeButtonHandler.TradeButtonChangedAsync(trader1, TradeButtonState.Checked).ConfigureAwait(false);
        await tradeButtonHandler.TradeButtonChangedAsync(trader2, TradeButtonState.Checked).ConfigureAwait(false);
        Assert.That(trader1.Inventory.ItemStorage.Items, Is.Empty);
        Assert.That(trader2.Inventory!.ItemStorage.Items.First(), Is.SameAs(item1));
    }

    /// <summary>
    /// Tests a trade of items, when it failes due to missing inventory space.
    /// </summary>
    [Test]
    public async ValueTask TradeFailedItemsNotFitAsync()
    {
        var trader1 = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var trader2 = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var tradeRequestAction = new TradeRequestAction();
        var tradeResponseAction = new TradeAcceptAction();

        // Fill up inventory of the receiving player
        for (byte i = (byte)(InventoryConstants.LastEquippableItemSlotIndex + 1); i < 64 + InventoryConstants.LastEquippableItemSlotIndex; i++)
        {
            var item = this.GetItem();
            await trader2.Inventory!.AddItemAsync(i, item).ConfigureAwait(false);
        }

        // Create items which should be traded.
        var item1 = this.GetItem();
        var item2 = this.GetItem();
        await trader1.Inventory!.AddItemAsync(20, item1).ConfigureAwait(false);
        await trader1.Inventory.AddItemAsync(21, item2).ConfigureAwait(false);

        // Set up the trade
        await tradeRequestAction.RequestTradeAsync(trader1, trader2).ConfigureAwait(false);
        await tradeResponseAction.HandleTradeAcceptAsync(trader2, true).ConfigureAwait(false);
        var itemMoveAction = new MoveItemAction();
        await itemMoveAction.MoveItemAsync(trader1, 20, Storages.Inventory, 0, Storages.Trade).ConfigureAwait(false);
        await itemMoveAction.MoveItemAsync(trader1, 21, Storages.Inventory, 2, Storages.Trade).ConfigureAwait(false);
        Assert.That(trader1.TemporaryStorage!.Items.First(), Is.SameAs(item1));

        // Accept the trade on both ends
        var tradeButtonHandler = new TradeButtonAction();
        await tradeButtonHandler.TradeButtonChangedAsync(trader1, TradeButtonState.Checked).ConfigureAwait(false);
        await tradeButtonHandler.TradeButtonChangedAsync(trader2, TradeButtonState.Checked).ConfigureAwait(false);

        // Check result
        Assert.That(trader1.Inventory.ItemStorage.Items, Is.Not.Empty);
        Assert.That(trader1.Inventory!.ItemStorage.Items.First(), Is.SameAs(item1));
        Assert.That(trader1.Inventory!.ItemStorage.Items.Last(), Is.SameAs(item2));
    }

    /// <summary>
    /// Tests that a trade cancellation does not abort restoring all valid items when one backup item is invalid.
    /// </summary>
    [Test]
    public async ValueTask TradeCancelIgnoresInvalidBackupItemsAsync()
    {
        var trader1 = this.CreateTrader(PlayerState.TradeRequested);
        var trader2 = this.CreateTrader(PlayerState.TradeRequested);
        Mock.Get(trader1).Setup(t => t.Logger).Returns(NullLogger.Instance);
        Mock.Get(trader2).Setup(t => t.Logger).Returns(NullLogger.Instance);

        var brokenItem = new Mock<Item>();
        brokenItem.SetupAllProperties();
        brokenItem.Object.ItemSlot = 20;

        var validItem = new Mock<Item>();
        validItem.SetupAllProperties();
        validItem.Object.ItemSlot = 21;

        var inventoryMock = Mock.Get(trader1.Inventory!);
        var itemStorage = new Mock<ItemStorage>();
        itemStorage.Setup(s => s.Items).Returns(new List<Item> { brokenItem.Object, validItem.Object });
        inventoryMock.Setup(i => i.ItemStorage).Returns(itemStorage.Object);
        inventoryMock.Setup(i => i.AddItemAsync(20, brokenItem.Object)).Throws(new InvalidOperationException("broken test item"));
        inventoryMock.Setup(i => i.AddItemAsync(21, validItem.Object)).Returns(new ValueTask<bool>(true));

        var session = TradeSession.Create(trader1, trader2);
        Assert.That(session, Is.Not.Null);
        Assert.That(await session!.TryOpenAsync().ConfigureAwait(false), Is.EqualTo(TradeOpenResult.Opened));
        Assert.That(trader1.BackupInventory, Is.Not.Null);

        var cancelAction = new TradeCancelAction();
        await cancelAction.CancelTradeAsync(trader1).ConfigureAwait(false);

        Assert.That(trader1.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(trader2.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        inventoryMock.Verify(i => i.AddItemAsync(21, validItem.Object), Times.Once);
        Assert.That(trader1.BackupInventory, Is.Null);
    }

    /// <summary>
    /// A trade already persisted to the trade context must never be rolled back because a player
    /// persistence context cannot track the transferred item after the commit.
    /// </summary>
    [Test]
    public async ValueTask CommittedTradeDoesNotRestoreOriginalInventoriesAfterTrackingConflictAsync()
    {
        var trader1 = this.CreateTrader(PlayerState.TradeOpened);
        var trader2 = this.CreateTrader(PlayerState.TradeOpened);
        TradeSession.Create(trader1, trader2);
        trader1.Money = 1000;
        trader2.Money = 1000;
        trader1.TradingMoney = 100;
        trader2.TradingMoney = 200;

        var offered = this.GetItem();
        offered.Definition = new ItemDefinition { Width = 1, Height = 1, IsTradable = true };
        Mock.Get(trader1.TemporaryStorage!).Setup(s => s.Items).Returns(new List<Item> { offered });
        Mock.Get(trader1.Inventory!).Setup(s => s.TryTakeAllAsync(It.IsAny<IStorage>())).Returns(new ValueTask<bool>(true));
        Mock.Get(trader2.Inventory!).Setup(s => s.TryTakeAllAsync(It.IsAny<IStorage>())).Returns(new ValueTask<bool>(true));

        var tradeContext = new Mock<IContext>();
        tradeContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(new ValueTask<bool>(true));
        var provider = new Mock<IPersistenceContextProvider>();
        provider.Setup(p => p.CreateNewTradeContext()).Returns(tradeContext.Object);
        var gameContext = new Mock<IGameContext>();
        gameContext.Setup(c => c.PersistenceContextProvider).Returns(provider.Object);
        gameContext.Setup(c => c.PlugInManager).Returns(new PlugInManager(null, new NullLoggerFactory(), null, null));
        Mock.Get(trader1).Setup(t => t.GameContext).Returns(gameContext.Object);
        Mock.Get(trader2).Setup(t => t.GameContext).Returns(gameContext.Object);
        Mock.Get(trader2.PersistenceContext).Setup(c => c.AttachWithoutParent(offered))
            .Throws(new InvalidOperationException("An item with the same Id is already tracked."));

        var action = new TradeButtonAction();
        await action.TradeButtonChangedAsync(trader1, TradeButtonState.Checked).ConfigureAwait(false);
        await action.TradeButtonChangedAsync(trader2, TradeButtonState.Checked).ConfigureAwait(false);

        tradeContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        Mock.Get(trader1.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(v => v!.TradeFinishedAsync(TradeResult.Success), Times.Once);
        Mock.Get(trader2.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(v => v!.TradeFinishedAsync(TradeResult.Success), Times.Once);
        Assert.That(trader1.TradingPartner, Is.Null);
        Assert.That(trader2.TradingPartner, Is.Null);
        Assert.That(trader1.Money, Is.EqualTo(1200));
        Assert.That(trader2.Money, Is.EqualTo(1100));
        Mock.Get(trader1.Inventory!).Verify(i => i.Clear(), Times.Never);
        Mock.Get(trader2.Inventory!).Verify(i => i.Clear(), Times.Never);
    }

    /// <summary>
    /// An unsuccessful trade database save must still cancel safely, before any money
    /// is credited or committed-trade results are reported.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask TradeSaveFailureDoesNotReportSuccessAsync(bool throwsException)
    {
        var trader1 = this.CreateTrader(PlayerState.TradeOpened);
        var trader2 = this.CreateTrader(PlayerState.TradeOpened);
        TradeSession.Create(trader1, trader2);
        trader1.Money = 1000;
        trader2.Money = 1000;
        trader1.TradingMoney = 100;
        trader2.TradingMoney = 200;

        var offered = this.GetItem();
        offered.Definition = new ItemDefinition { Width = 1, Height = 1, IsTradable = true };
        Mock.Get(trader1.TemporaryStorage!).Setup(s => s.Items).Returns(new List<Item> { offered });
        Mock.Get(trader1.Inventory!).Setup(s => s.TryTakeAllAsync(It.IsAny<IStorage>())).Returns(new ValueTask<bool>(true));
        Mock.Get(trader2.Inventory!).Setup(s => s.TryTakeAllAsync(It.IsAny<IStorage>())).Returns(new ValueTask<bool>(true));
        var tradeContext = new Mock<IContext>();
        if (throwsException)
        {
            tradeContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .Throws(new InvalidOperationException("Trade persistence failed before commit."));
        }
        else
        {
            tradeContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .Returns(new ValueTask<bool>(false));
        }
        var provider = new Mock<IPersistenceContextProvider>();
        provider.Setup(p => p.CreateNewTradeContext()).Returns(tradeContext.Object);
        var gameContext = new Mock<IGameContext>();
        gameContext.Setup(c => c.PersistenceContextProvider).Returns(provider.Object);
        gameContext.Setup(c => c.PlugInManager).Returns(new PlugInManager(null, new NullLoggerFactory(), null, null));
        Mock.Get(trader1).Setup(t => t.GameContext).Returns(gameContext.Object);
        Mock.Get(trader2).Setup(t => t.GameContext).Returns(gameContext.Object);

        var action = new TradeButtonAction();
        await action.TradeButtonChangedAsync(trader1, TradeButtonState.Checked).ConfigureAwait(false);
        await action.TradeButtonChangedAsync(trader2, TradeButtonState.Checked).ConfigureAwait(false);

        tradeContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        Mock.Get(trader1.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(v => v!.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
        Assert.That(trader1.Money, Is.EqualTo(1000));
        Assert.That(trader2.Money, Is.EqualTo(1000));
        Assert.That(trader1.TradingPartner, Is.Null);
        Assert.That(trader2.TradingPartner, Is.Null);

        // The item stays with its owner, so its context takes it back with its unsaved changes.
        Mock.Get(trader1.PersistenceContext).Verify(c => c.TakeOver(offered, tradeContext.Object), Times.Once);
    }

    /// <summary>
    /// The trade context takes the offered items over from the context of their owner, with their states.
    /// Attached as unchanged, an item which the owner didn't save yet would be updated instead of inserted,
    /// which failed the trade and every later save of the owner.
    /// </summary>
    [Test]
    public async ValueTask TradeTakesOverItemsFromTheirOwnerAsync()
    {
        var trader1 = this.CreateTrader(PlayerState.TradeOpened);
        var trader2 = this.CreateTrader(PlayerState.TradeOpened);
        TradeSession.Create(trader1, trader2);

        var offered = this.GetItem();
        offered.Definition = new ItemDefinition { Width = 1, Height = 1, IsTradable = true };
        Mock.Get(trader1.TemporaryStorage!).Setup(s => s.Items).Returns(new List<Item> { offered });
        Mock.Get(trader1.Inventory!).Setup(s => s.TryTakeAllAsync(It.IsAny<IStorage>())).Returns(new ValueTask<bool>(true));
        Mock.Get(trader2.Inventory!).Setup(s => s.TryTakeAllAsync(It.IsAny<IStorage>())).Returns(new ValueTask<bool>(true));
        var tradeContext = new Mock<IContext>();
        tradeContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(new ValueTask<bool>(true));
        var provider = new Mock<IPersistenceContextProvider>();
        provider.Setup(p => p.CreateNewTradeContext()).Returns(tradeContext.Object);
        var gameContext = new Mock<IGameContext>();
        gameContext.Setup(c => c.PersistenceContextProvider).Returns(provider.Object);
        gameContext.Setup(c => c.PlugInManager).Returns(new PlugInManager(null, new NullLoggerFactory(), null, null));
        Mock.Get(trader1).Setup(t => t.GameContext).Returns(gameContext.Object);
        Mock.Get(trader2).Setup(t => t.GameContext).Returns(gameContext.Object);

        var action = new TradeButtonAction();
        await action.TradeButtonChangedAsync(trader1, TradeButtonState.Checked).ConfigureAwait(false);
        await action.TradeButtonChangedAsync(trader2, TradeButtonState.Checked).ConfigureAwait(false);

        Mock.Get(trader1.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(v => v!.TradeFinishedAsync(TradeResult.Success), Times.Once);
        tradeContext.Verify(c => c.TakeOver(offered, trader1.PersistenceContext), Times.Once);
        tradeContext.Verify(c => c.Attach(It.IsAny<object>()), Times.Never);
        Mock.Get(trader1.PersistenceContext).Verify(c => c.TakeOver(It.IsAny<object>(), It.IsAny<IContext>()), Times.Never);
        Mock.Get(trader2.PersistenceContext).Verify(c => c.AttachWithoutParent(offered), Times.Once);
    }

    /// <summary>
    /// Tests that the zen of the player who requested the trade comes back when the trade is cancelled by the other side.
    /// </summary>
    [Test]
    public async ValueTask CancelReturnsZenOfRequesterAsync()
    {
        var (requester, accepter) = await this.OpenTradeWithMoneyAsync().ConfigureAwait(false);
        await new TradeMoneyAction().TradeMoneyAsync(requester, 500_000).ConfigureAwait(false);
        Assert.That(requester.Money, Is.EqualTo(19_500_000));

        await new TradeCancelAction().CancelTradeAsync(accepter).ConfigureAwait(false);

        Assert.That(requester.Money, Is.EqualTo(20_000_000));
        Assert.That(accepter.Money, Is.EqualTo(20_000_000));
        Assert.That(requester.TradingMoney, Is.Zero);
    }

    /// <summary>
    /// Tests that the zen of the player who accepted the trade comes back when the trade is cancelled by the same player.
    /// </summary>
    [Test]
    public async ValueTask CancelReturnsZenOfAccepterAsync()
    {
        var (requester, accepter) = await this.OpenTradeWithMoneyAsync().ConfigureAwait(false);
        await new TradeMoneyAction().TradeMoneyAsync(accepter, 750_000).ConfigureAwait(false);
        Assert.That(accepter.Money, Is.EqualTo(19_250_000));

        await new TradeCancelAction().CancelTradeAsync(accepter).ConfigureAwait(false);

        Assert.That(accepter.Money, Is.EqualTo(20_000_000));
        Assert.That(requester.Money, Is.EqualTo(20_000_000));
    }

    /// <summary>
    /// Tests that the zen comes back when it was changed more than once, and when both sides put zen into the trade.
    /// </summary>
    [Test]
    public async ValueTask CancelReturnsZenWhenChangedTwiceAndByBothAsync()
    {
        var (requester, accepter) = await this.OpenTradeWithMoneyAsync().ConfigureAwait(false);
        var moneyAction = new TradeMoneyAction();
        await moneyAction.TradeMoneyAsync(requester, 500_000).ConfigureAwait(false);
        await moneyAction.TradeMoneyAsync(requester, 200_000).ConfigureAwait(false);
        await moneyAction.TradeMoneyAsync(accepter, 1_000_000).ConfigureAwait(false);
        Assert.That(requester.Money, Is.EqualTo(19_800_000));
        Assert.That(accepter.Money, Is.EqualTo(19_000_000));

        await new TradeCancelAction().CancelTradeAsync(requester).ConfigureAwait(false);

        Assert.That(requester.Money, Is.EqualTo(20_000_000));
        Assert.That(accepter.Money, Is.EqualTo(20_000_000));
    }

    /// <summary>
    /// Tests that a finished trade still moves the zen to the partner, and nothing else changes.
    /// </summary>
    [Test]
    public async ValueTask FinishedTradeStillMovesZenAsync()
    {
        var (requester, accepter) = await this.OpenTradeWithMoneyAsync().ConfigureAwait(false);
        await new TradeMoneyAction().TradeMoneyAsync(requester, 500_000).ConfigureAwait(false);

        var tradeButtonHandler = new TradeButtonAction();
        await tradeButtonHandler.TradeButtonChangedAsync(requester, TradeButtonState.Checked).ConfigureAwait(false);
        await tradeButtonHandler.TradeButtonChangedAsync(accepter, TradeButtonState.Checked).ConfigureAwait(false);

        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(requester.Money, Is.EqualTo(19_500_000));
        Assert.That(accepter.Money, Is.EqualTo(20_500_000));

        // The zen of the window must not stay behind, otherwise a later cancellation without a backup
        // (e.g. a declined request) would report zen that was already delivered.
        Assert.That(requester.TradingMoney, Is.Zero);
        Assert.That(accepter.TradingMoney, Is.Zero);
    }

    /// <summary>
    /// Tests that the backups of both traders exist at the moment the trade state allows to put zen or items into the trade.
    /// Otherwise, zen which is put in between would be part of the backup, and get lost on cancellation.
    /// </summary>
    [Test]
    public async ValueTask BackupExistsBeforeTradeStateAllowsZenAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var accepter = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        requester.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        requester.Money = 20_000_000;
        accepter.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        accepter.Money = 20_000_000;
        await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false);

        var openedWithoutBackup = new List<string>();
        foreach (var player in new[] { requester, accepter })
        {
            player.PlayerState.StateChanged += args =>
            {
                if (args.CurrentStateState == PlayerState.TradeOpened && (requester.BackupInventory is null || accepter.BackupInventory is null))
                {
                    openedWithoutBackup.Add(player.Name);
                }

                return ValueTask.CompletedTask;
            };
        }

        await new TradeAcceptAction().HandleTradeAcceptAsync(accepter, true).ConfigureAwait(false);

        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
        Assert.That(accepter.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
        Assert.That(openedWithoutBackup, Is.Empty);
    }

    /// <summary>
    /// Tests that a second open attempt of the same session neither prepares the inventories again nor
    /// replaces their backups, which would lose the items which were offered in the meantime.
    /// </summary>
    [Test]
    public async ValueTask SecondOpenAttemptKeepsTheFirstBackupAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var accepter = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false);
        var session = requester.TradeSession;
        Assert.That(session, Is.Not.Null);

        var first = await session!.TryOpenAsync().ConfigureAwait(false);
        var requesterBackup = requester.BackupInventory;
        var accepterBackup = accepter.BackupInventory;
        var second = await session.TryOpenAsync().ConfigureAwait(false);

        Assert.That(first, Is.EqualTo(TradeOpenResult.Opened));
        Assert.That(second, Is.EqualTo(TradeOpenResult.ClaimLost));
        Assert.That(requester.BackupInventory, Is.SameAs(requesterBackup));
        Assert.That(accepter.BackupInventory, Is.SameAs(accepterBackup));
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
        Assert.That(accepter.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
    }

    /// <summary>
    /// Tests that the requester can't answer its own trade request and open the trade without its partner.
    /// </summary>
    [Test]
    public async ValueTask RequesterCannotAnswerItsOwnTradeRequestAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var accepter = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false);

        await new TradeAcceptAction().HandleTradeAcceptAsync(requester, true).ConfigureAwait(false);

        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeRequested));
        Assert.That(accepter.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeRequested));
    }

    /// <summary>
    /// Tests that a pending trade request gets cancelled when the requester disconnects, so that the
    /// requested player doesn't keep a session which points to a departed player.
    /// </summary>
    [Test]
    public async ValueTask DisconnectCancelsPendingTradeRequestAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var accepter = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false);
        Assert.That(accepter.TradeSession, Is.Not.Null);

        await requester.DisconnectAsync().ConfigureAwait(false);

        Assert.That(requester.TradeSession, Is.Null);
        Assert.That(accepter.TradeSession, Is.Null);
        Assert.That(accepter.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
    }

    /// <summary>
    /// Tests that a logout cancels the trade, so that the partner gets its items back and both players
    /// can trade again with the same session.
    /// </summary>
    /// <param name="phase">The trade state at the moment of the logout.</param>
    [TestCase("requested")]
    [TestCase("opened")]
    [TestCase("pressed")]
    public async ValueTask LogoutCancelsTradeAndAllowsTradingAgainAsync(string phase)
    {
        var owner = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var peer = await PlayerTestHelper.CreatePlayerAsync(owner.GameContext).ConfigureAwait(false);
        var character = owner.SelectedCharacter!;
        character.Name = "LogoutA";
        Mock.Get(owner.Account!).Setup(a => a.Characters).Returns(new List<Character> { character });

        var inventory = owner.Inventory!;
        var item = this.GetItem();
        item.Definition = new ItemDefinition { Width = 1, Height = 1, IsTradable = true };
        Assert.That(await inventory.AddItemAsync(20, item).ConfigureAwait(false), Is.True);

        Assert.That(await new TradeRequestAction().RequestTradeAsync(owner, peer).ConfigureAwait(false), Is.True);
        if (phase != "requested")
        {
            await new TradeAcceptAction().HandleTradeAcceptAsync(peer, true).ConfigureAwait(false);
            await new MoveItemAction().MoveItemAsync(owner, 20, Storages.Inventory, 0, Storages.Trade).ConfigureAwait(false);
            if (phase == "pressed")
            {
                await new TradeButtonAction().TradeButtonChangedAsync(owner, TradeButtonState.Checked).ConfigureAwait(false);
            }
        }

        await new LogoutAction().LogoutAsync(owner, LogoutType.BackToCharacterSelection).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(owner.PlayerState.CurrentState, Is.EqualTo(PlayerState.Authenticated));
            Assert.That(owner.SelectedCharacter, Is.Null);
            Assert.That(owner.TradeSession, Is.Null);
            Assert.That(owner.BackupInventory, Is.Null);
            Assert.That(owner.TradingMoney, Is.Zero);
            Assert.That(peer.TradeSession, Is.Null);
            Assert.That(peer.BackupInventory, Is.Null);
            Assert.That(peer.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
            Assert.That(inventory.Items.Count(i => ReferenceEquals(i, item)), Is.EqualTo(1));
        });

        await new RequestCharacterListAction().RequestCharacterListAsync(owner).ConfigureAwait(false);
        await new SelectCharacterAction().SelectCharacterAsync(owner, character.Name).ConfigureAwait(false);

        Assert.That(owner.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(await new TradeRequestAction().RequestTradeAsync(owner, peer).ConfigureAwait(false), Is.True);
    }

    private async ValueTask<(Player Requester, Player Accepter)> OpenTradeWithMoneyAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var accepter = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        requester.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        requester.Money = 20_000_000;
        accepter.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        accepter.Money = 20_000_000;
        await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false);
        await new TradeAcceptAction().HandleTradeAcceptAsync(accepter, true).ConfigureAwait(false);
        return (requester, accepter);
    }

    private Item GetItem()
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Object.Definition = new ItemDefinition { Width = 1, Height = 1 };
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        return item.Object;
    }

    private ITrader CreateTrader(State playerState)
    {
        var trader = new Mock<ITrader>();
        trader.SetupAllProperties();
        trader.Setup(t => t.PlayerState).Returns(new StateMachine(playerState));
        var inventory = new Mock<IInventoryStorage>();
        var itemStorage = new Mock<ItemStorage>();
        itemStorage.Setup(i => i.Items).Returns(new List<Item>());
        inventory.Setup(i => i.ItemStorage).Returns(itemStorage.Object);
        trader.Setup(t => t.Inventory).Returns(inventory.Object);
        trader.Object.BackupInventory = new BackupItemStorage(itemStorage.Object) { Items = new List<Item>() };
        var temporaryStorage = new Mock<IStorage>();
        temporaryStorage.Setup(t => t.Items).Returns(new List<Item>());
        trader.Setup(t => t.TemporaryStorage).Returns(temporaryStorage.Object);
        trader.Setup(t => t.ViewPlugIns).Returns(new MockViewPlugInContainer());

        var contextMock = new Mock<IPlayerContext>();
        trader.Setup(t => t.PersistenceContext).Returns(contextMock.Object);
        return trader.Object;
    }

    //// TODO: Test fail scenarios
}
