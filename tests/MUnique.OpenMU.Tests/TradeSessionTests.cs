// <copyright file="TradeSessionTests.cs" company="MUnique">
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
using MUnique.OpenMU.GameLogic.PlayerActions.Trade;
using MUnique.OpenMU.GameLogic.Views.Trade;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests that a <see cref="TradeSession"/> owns the identity of a trade, so that a stale operation
/// can neither touch a successor trade nor announce an end which never happened.
/// </summary>
[TestFixture]
public class TradeSessionTests
{
    /// <summary>
    /// A pending invitation never backed up the inventory, so the items which a closed crafting
    /// dialog left in the temporary storage must survive the cancelled trade.
    /// </summary>
    [Test]
    public async ValueTask PendingInvitationKeepsTheItemsOfAClosedCraftingWindowAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var requested = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var craftingItem = CreateItem(0);
        await requester.TemporaryStorage!.AddItemAsync(0, craftingItem).ConfigureAwait(false);

        Assert.That(await new TradeRequestAction().RequestTradeAsync(requester, requested).ConfigureAwait(false), Is.True);
        await new TradeAcceptAction().HandleTradeAcceptAsync(requested, false).ConfigureAwait(false);

        Assert.That(requester.TemporaryStorage!.Items, Does.Contain(craftingItem));
        Assert.That(requester.BackupInventory, Is.Null);
        Assert.That(requester.TradingPartner, Is.Null);
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(requested.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
    }

    /// <summary>
    /// An item which can't be returned from the temporary storage must stay there, and must not
    /// become part of the trade, so that it can't end up in the partner's inventory.
    /// </summary>
    [Test]
    public async ValueTask ItemWhichCannotReturnStaysInTheTemporaryStorageAndTheTradeStaysClosedAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var requested = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        while (await requester.Inventory!.AddItemAsync(CreateItem(0)).ConfigureAwait(false))
        {
            // Fill every slot, so that the item of the temporary storage can't be returned.
        }

        var leftover = CreateItem(0);
        await requester.TemporaryStorage!.AddItemAsync(0, leftover).ConfigureAwait(false);
        Assert.That(await new TradeRequestAction().RequestTradeAsync(requester, requested).ConfigureAwait(false), Is.True);

        await new TradeAcceptAction().HandleTradeAcceptAsync(requested, true).ConfigureAwait(false);

        Assert.That(requester.TemporaryStorage.Items, Does.Contain(leftover));
        Assert.That(requester.BackupInventory, Is.Null);
        Assert.That(requester.TradingPartner, Is.Null);
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(requested.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
    }

    /// <summary>
    /// The save of the progress can finish after a successor trade took over. The stale preparation
    /// must discard its result instead of replacing the backup of the successor.
    /// </summary>
    [Test]
    public async ValueTask StalePreparationDoesNotReplaceTheBackupOfASuccessorTradeAsync()
    {
        var trader = CreateTrader(PlayerState.TradeRequested);
        var partner = CreateTrader(PlayerState.TradeRequested);
        var successorPartner = CreateTrader(PlayerState.TradeRequested);
        TradeSession? successor = null;
        var session = TradeSession.Create(trader, partner)!;
        Mock.Get(trader).Setup(t => t.SaveProgressAsync(It.IsAny<CancellationToken>()))
            .Returns(() => OpenSuccessorAsync());

        Assert.That(await session.TryOpenAsync().ConfigureAwait(false), Is.EqualTo(TradeOpenResult.Failed));
        Assert.That(trader.TradeSession, Is.SameAs(successor));
        Assert.That(trader.BackupInventory, Is.Null);
        Assert.That(successor!.HasEnded, Is.False);

        async ValueTask<bool> OpenSuccessorAsync()
        {
            await Task.Yield();
            await session.TryCancelAsync().ConfigureAwait(false);
            successor = TradeSession.Create(trader, successorPartner);
            return true;
        }
    }

    /// <summary>
    /// Cancelling a trade which already ended must not touch the successor trade of its participants.
    /// </summary>
    [Test]
    public async ValueTask CancellationOfAnEndedSessionLeavesTheSuccessorUntouchedAsync()
    {
        var trader = CreateTrader(PlayerState.TradeRequested);
        var partner = CreateTrader(PlayerState.TradeRequested);
        var session = TradeSession.Create(trader, partner)!;
        Assert.That(await session.TryCancelAsync().ConfigureAwait(false), Is.True);

        var successorPartner = CreateTrader(PlayerState.TradeRequested);
        var successor = TradeSession.Create(trader, successorPartner);
        trader.TradingMoney = 500;

        Assert.That(await session.TryCancelAsync().ConfigureAwait(false), Is.False);
        Assert.That(trader.TradeSession, Is.SameAs(successor));
        Assert.That(trader.TradingMoney, Is.EqualTo(500));
        Assert.That(successor!.HasEnded, Is.False);
    }

    /// <summary>
    /// Only the cancellation which actually ended the trade announces it.
    /// </summary>
    [Test]
    public async ValueTask OnlyTheFirstCancellationAnnouncesTheEndAsync()
    {
        var trader = CreateTrader(PlayerState.TradeOpened);
        var partner = CreateTrader(PlayerState.TradeOpened);
        TradeSession.Create(trader, partner);
        var action = new TradeCancelAction();

        await action.CancelTradeAsync(trader).ConfigureAwait(false);
        await action.CancelTradeAsync(trader).ConfigureAwait(false);

        Mock.Get(trader.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(v => v!.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
        Mock.Get(partner.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(v => v!.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
    }

    /// <summary>
    /// A finish without both confirmations does nothing: the trade stays open instead of being cancelled.
    /// </summary>
    [Test]
    public async ValueTask FinishWithoutBothConfirmationsKeepsTheTradeOpenAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var accepter = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false);
        await new TradeAcceptAction().HandleTradeAcceptAsync(accepter, true).ConfigureAwait(false);
        var session = requester.TradeSession!;

        var result = await session.TryFinishAsync().ConfigureAwait(false);

        Assert.That(result, Is.Null);
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
        Assert.That(accepter.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
        Assert.That(requester.TradingPartner, Is.SameAs(accepter));
        Assert.That(session.HasEnded, Is.False);
    }

    /// <summary>
    /// A storage fault during the exchange restores both halves before the error is reported.
    /// </summary>
    [Test]
    public async ValueTask FailedExchangeRestoresBothHalvesAsync()
    {
        var trader = CreateTrader(PlayerState.TradeRequested);
        var partner = CreateTrader(PlayerState.TradeRequested);
        var session = TradeSession.Create(trader, partner)!;
        Assert.That(await session.TryOpenAsync().ConfigureAwait(false), Is.EqualTo(TradeOpenResult.Opened));
        Assert.That(trader.BackupInventory, Is.Not.Null);
        Assert.That(partner.BackupInventory, Is.Not.Null);
        Assert.That(await trader.PlayerState.TryAdvanceToAsync(PlayerState.TradeButtonPressed).ConfigureAwait(false), Is.True);
        Assert.That(await partner.PlayerState.TryAdvanceToAsync(PlayerState.TradeButtonPressed).ConfigureAwait(false), Is.True);

        var tradeContext = new Mock<IContext>();
        tradeContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Throws(new InvalidOperationException("storage fault"));
        var provider = new Mock<IPersistenceContextProvider>();
        provider.Setup(p => p.CreateNewTradeContext()).Returns(tradeContext.Object);
        var gameContext = new Mock<IGameContext>();
        gameContext.Setup(c => c.PersistenceContextProvider).Returns(provider.Object);
        gameContext.Setup(c => c.PlugInManager).Returns(new PlugInManager(null, new NullLoggerFactory(), null, null));
        Mock.Get(trader).Setup(t => t.GameContext).Returns(gameContext.Object);
        Mock.Get(partner).Setup(t => t.GameContext).Returns(gameContext.Object);

        var result = await session.TryFinishAsync().ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(TradeResult.Cancelled));
        Assert.That(trader.BackupInventory, Is.Null);
        Assert.That(partner.BackupInventory, Is.Null);
        Assert.That(trader.TradeSession, Is.Null);
        Assert.That(partner.TradeSession, Is.Null);
        Assert.That(trader.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(partner.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Mock.Get(trader.Inventory!).Verify(i => i.Clear(), Times.Once);
        Mock.Get(partner.Inventory!).Verify(i => i.Clear(), Times.Once);
    }

    /// <summary>
    /// When the second half of an exchange fails due to a full inventory, the first half's moved items
    /// are returned without losing anything and both inventories are restored.
    /// </summary>
    [Test]
    public async ValueTask SecondHalfFullInventoryRestoresBothHalvesAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var accepter = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);

        // Occupy low inventory slots on requester so the moved item receives a slot >= TemporaryStorageSize (32).
        for (var i = 0; i < 32; i++)
        {
            await requester.Inventory!.AddItemAsync(CreateItem(0)).ConfigureAwait(false);
        }

        var requesterItem = CreateItem(0);
        var accepterItem = CreateItem(0);
        await requester.Inventory!.AddItemAsync(requesterItem).ConfigureAwait(false);
        await accepter.Inventory!.AddItemAsync(accepterItem).ConfigureAwait(false);

        await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false);
        await new TradeAcceptAction().HandleTradeAcceptAsync(accepter, true).ConfigureAwait(false);

        await requester.Inventory.RemoveItemAsync(requesterItem).ConfigureAwait(false);
        await requester.TemporaryStorage!.AddItemAsync(0, requesterItem).ConfigureAwait(false);
        await accepter.Inventory.RemoveItemAsync(accepterItem).ConfigureAwait(false);
        await accepter.TemporaryStorage!.AddItemAsync(0, accepterItem).ConfigureAwait(false);

        // Fill accepter's inventory so moving requester's offer into it fails after requester already took accepter's offer.
        while (await accepter.Inventory.AddItemAsync(CreateItem(0)).ConfigureAwait(false))
        {
            // Fill every remaining slot so moving requester's offer into accepter's inventory fails.
        }

        var session = requester.TradeSession!;
        await requester.PlayerState.TryAdvanceToAsync(PlayerState.TradeButtonPressed).ConfigureAwait(false);
        await accepter.PlayerState.TryAdvanceToAsync(PlayerState.TradeButtonPressed).ConfigureAwait(false);

        var result = await session.TryFinishAsync().ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(TradeResult.FailedByFullInventory));
        Assert.That(requester.Inventory.Items, Does.Contain(requesterItem));
        Assert.That(requester.Inventory.Items, Does.Not.Contain(accepterItem));
        Assert.That(accepter.Inventory.Items, Does.Contain(accepterItem));
        Assert.That(accepter.Inventory.Items, Does.Not.Contain(requesterItem));
        Assert.That(requester.TemporaryStorage.Items, Is.Empty);
        Assert.That(accepter.TemporaryStorage.Items, Is.Empty);
        Assert.That(requester.TradeSession, Is.Null);
        Assert.That(accepter.TradeSession, Is.Null);
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(accepter.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
    }

    /// <summary>
    /// A duplicate accept packet arriving after the trade is already open must not overwrite the backup
    /// or cancel the active trade.
    /// </summary>
    [Test]
    public async ValueTask DuplicateAcceptOnOpenedTradeLeavesActiveTradeIntactAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var accepter = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await new TradeRequestAction().RequestTradeAsync(requester, accepter).ConfigureAwait(false);
        var acceptAction = new TradeAcceptAction();
        await acceptAction.HandleTradeAcceptAsync(accepter, true).ConfigureAwait(false);
        var session = requester.TradeSession!;
        var originalBackup = requester.BackupInventory;

        await acceptAction.HandleTradeAcceptAsync(accepter, true).ConfigureAwait(false);

        Assert.That(requester.TradeSession, Is.SameAs(session));
        Assert.That(requester.BackupInventory, Is.SameAs(originalBackup));
        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
        Assert.That(accepter.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));
    }

    /// <summary>
    /// If a trade session is cancelled while <see cref="TradeAcceptAction"/> is awaiting preparation,
    /// the stale accept must not send a decline answer to a partner who already opened a successor trade.
    /// </summary>
    [Test]
    public async ValueTask StaleAcceptDoesNotAnnounceDeclineAfterSessionEndedAsync()
    {
        var requester = CreateTrader(PlayerState.TradeRequested);
        var accepter = CreateTrader(PlayerState.TradeRequested);
        var successorPartner = CreateTrader(PlayerState.TradeRequested);
        var session = TradeSession.Create(requester, accepter)!;

        Mock.Get(requester).Setup(t => t.SaveProgressAsync(It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await session.TryCancelAsync().ConfigureAwait(false);
                TradeSession.Create(requester, successorPartner);
                return true;
            });

        await new TradeAcceptAction().HandleTradeAcceptAsync(accepter, true).ConfigureAwait(false);

        Mock.Get(requester.ViewPlugIns.GetPlugIn<IShowTradeRequestAnswerPlugIn>()!)
            .Verify(v => v!.ShowTradeRequestAnswerAsync(false), Times.Never);
        Mock.Get(accepter.ViewPlugIns.GetPlugIn<IShowTradeRequestAnswerPlugIn>()!)
            .Verify(v => v!.ShowTradeRequestAnswerAsync(false), Times.Never);
    }

    /// <summary>
    /// When <see cref="TradeSession.TryFinishAsync"/> fails to acquire a participant's state lock because
    /// the session was already cancelled, it returns <c>null</c> so the caller does not announce twice.
    /// </summary>
    [Test]
    public async ValueTask FinishAfterConcurrentCancelReturnsNullWithoutDoubleAnnouncementAsync()
    {
        var trader = CreateTrader(PlayerState.TradeOpened);
        var partner = CreateTrader(PlayerState.Disconnected);
        var session = TradeSession.Create(trader, partner)!;

        await new TradeCancelAction().CancelTradeAsync(trader).ConfigureAwait(false);
        var finishResult = await session.TryFinishAsync().ConfigureAwait(false);

        Assert.That(finishResult, Is.Null);
        Mock.Get(trader.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(v => v!.TradeFinishedAsync(It.IsAny<TradeResult>()), Times.Once);
        Mock.Get(partner.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(v => v!.TradeFinishedAsync(It.IsAny<TradeResult>()), Times.Once);
    }

    /// <summary>
    /// A trader which is killed must die. The death cancels the trade and returns the offer of the
    /// victim to its inventory, so that the partner is released and the corpse keeps its items.
    /// </summary>
    [Test]
    public async ValueTask KilledTraderDiesAndItsTradeIsCancelledAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var responder = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var offered = CreateItem(0);
        await requester.Inventory!.AddItemAsync(offered).ConfigureAwait(false);
        await new TradeRequestAction().RequestTradeAsync(requester, responder).ConfigureAwait(false);
        await new TradeAcceptAction().HandleTradeAcceptAsync(responder, true).ConfigureAwait(false);

        // The item is offered through the trade window, i.e. it's in the temporary storage now.
        await requester.Inventory.RemoveItemAsync(offered).ConfigureAwait(false);
        await requester.TemporaryStorage!.AddItemAsync(0, offered).ConfigureAwait(false);

        await requester.KillInstantlyAsync().ConfigureAwait(false);

        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
        Assert.That(requester.TradeSession, Is.Null);
        Assert.That(requester.BackupInventory, Is.Null);
        Assert.That(requester.TemporaryStorage.Items, Is.Empty);
        Assert.That(requester.Inventory.Items, Does.Contain(offered));
        Assert.That(responder.TradeSession, Is.Null);
        Assert.That(responder.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
    }

    /// <summary>
    /// An unanswered trade request is no reason to survive a lethal hit, and the responder must not be
    /// left with a pending invitation of a dead player.
    /// </summary>
    [Test]
    public async ValueTask KilledRequesterDiesWhileItsTradeRequestIsPendingAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var responder = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await new TradeRequestAction().RequestTradeAsync(requester, responder).ConfigureAwait(false);

        await requester.KillInstantlyAsync().ConfigureAwait(false);

        Assert.That(requester.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
        Assert.That(requester.TradeSession, Is.Null);
        Assert.That(responder.TradeSession, Is.Null);
        Assert.That(responder.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
    }

    private static Item CreateItem(byte slot)
    {
        return new Persistence.BasicModel.Item
        {
            Definition = new Persistence.BasicModel.ItemDefinition { Width = 1, Height = 1, Durability = 20 },
            ItemSlot = slot,
            Durability = 20,
        };
    }

    private static ITrader CreateTrader(State playerState)
    {
        var trader = new Mock<ITrader>();
        trader.SetupAllProperties();
        trader.Setup(t => t.PlayerState).Returns(new StateMachine(playerState));
        var itemStorage = new Mock<ItemStorage>();
        itemStorage.Setup(i => i.Items).Returns(new List<Item>());
        var inventory = new Mock<IInventoryStorage>();
        inventory.Setup(i => i.ItemStorage).Returns(itemStorage.Object);
        trader.Setup(t => t.Inventory).Returns(inventory.Object);
        var temporaryStorage = new Mock<IStorage>();
        temporaryStorage.Setup(t => t.Items).Returns(new List<Item>());
        trader.Setup(t => t.TemporaryStorage).Returns(temporaryStorage.Object);
        trader.Setup(t => t.ViewPlugIns).Returns(new MockViewPlugInContainer());
        trader.Setup(t => t.PersistenceContext).Returns(new Mock<IPlayerContext>().Object);
        trader.Setup(t => t.Logger).Returns(NullLogger.Instance);
        return trader.Object;
    }
}
