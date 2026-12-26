// <copyright file="DuelSeason3RemoteViewTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Duel;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GameServer.MessageHandler;
using MUnique.OpenMU.GameServer.MessageHandler.Duel;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.GameServer.RemoteView.Duel;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests for the packets of the duel view plugins of the clients before Season 4, which use
/// their own packet codes instead of the sub codes of the duel packet.
/// </summary>
[TestFixture]
public class DuelSeason3RemoteViewTests
{
    private const ushort OpponentId = 0x1234;

    /// <summary>
    /// Tests that the duel request is sent with the code 0xAC, so the requested player can answer it.
    /// </summary>
    [Test]
    public async Task DuelRequestAsync()
    {
        var (player, output) = PlayerTestHelper.CreateRemotePlayer();
        var (requester, _) = PlayerTestHelper.CreateRemotePlayer();
        requester.Id = OpponentId;
        var view = new ShowDuelRequestPlugInSeason3(player);

        await view.ShowDuelRequestAsync(requester).ConfigureAwait(false);

        Assert.That(output.ToArray(), Is.EqualTo(new byte[]
        {
            0xC1, 15, 0xAC, 0x12, 0x34, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        }));
    }

    /// <summary>
    /// Tests that the result is sent with the code 0xAA and tells the client whether the duel
    /// started; these clients don't know the result codes of the later protocol.
    /// </summary>
    [Test]
    public async Task DuelStartResultAsync()
    {
        var (player, output) = PlayerTestHelper.CreateRemotePlayer();
        var (opponent, _) = PlayerTestHelper.CreateRemotePlayer();
        opponent.Id = OpponentId;
        var view = new ShowDuelRequestResultPlugInSeason3(player);

        await view.ShowDuelRequestResultAsync(DuelStartResult.Success, opponent).ConfigureAwait(false);
        await view.ShowDuelRequestResultAsync(DuelStartResult.Refused, opponent).ConfigureAwait(false);
        await view.ShowDuelRequestResultAsync(DuelStartResult.FailedByNoFreeRoom, opponent).ConfigureAwait(false);

        Assert.That(output.ToArray(), Is.EqualTo(new byte[]
        {
            0xC1, 16, 0xAA, 1, 0x12, 0x34, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0xC1, 16, 0xAA, 0, 0x12, 0x34, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0xC1, 16, 0xAA, 0, 0x12, 0x34, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        }));
    }

    /// <summary>
    /// Tests that the end of the duel is sent with the code 0xAB, with the data of the player
    /// which receives it.
    /// </summary>
    [Test]
    public async Task DuelEndAsync()
    {
        var (player, output) = PlayerTestHelper.CreateRemotePlayer();
        var view = new DuelEndedPlugInSeason3(player);

        await view.DuelEndedAsync().ConfigureAwait(false);

        Assert.That(output.ToArray(), Is.EqualTo(new byte[]
        {
            0xC1, 15, 0xAB, 0x02, 0x00, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        }));
    }

    /// <summary>
    /// Tests that a finished duel also just ends the duel at these clients, because they don't
    /// know a packet which names the winner.
    /// </summary>
    [Test]
    public async Task DuelFinishedAsync()
    {
        var (player, output) = PlayerTestHelper.CreateRemotePlayer();
        var (opponent, _) = PlayerTestHelper.CreateRemotePlayer();
        var view = new DuelFinishedPlugInSeason3(player);

        await view.DuelFinishedAsync(player, opponent).ConfigureAwait(false);

        Assert.That(output.ToArray(), Is.EqualTo(new byte[]
        {
            0xC1, 15, 0xAB, 0x02, 0x00, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        }));
    }

    /// <summary>
    /// Tests that the score is sent with the code 0xAD, with the score of the receiving player first.
    /// </summary>
    [Test]
    public async Task DuelScoreAsync()
    {
        var (requester, requesterOutput) = PlayerTestHelper.CreateRemotePlayer();
        var (opponent, opponentOutput) = PlayerTestHelper.CreateRemotePlayer();
        requester.Id = 0x1111;
        opponent.Id = OpponentId;
        var duelRoom = new DuelRoom(null, requester, opponent)
        {
            ScoreRequester = 3,
            ScoreOpponent = 5,
        };

        await new ShowDuelScoreUpdatePlugInSeason3(requester).UpdateScoreAsync(duelRoom).ConfigureAwait(false);
        await new ShowDuelScoreUpdatePlugInSeason3(opponent).UpdateScoreAsync(duelRoom).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(requesterOutput.ToArray(), Is.EqualTo(new byte[] { 0xC1, 9, 0xAD, 0x02, 0x00, 0x12, 0x34, 3, 5 }));
            Assert.That(opponentOutput.ToArray(), Is.EqualTo(new byte[] { 0xC1, 9, 0xAD, 0x02, 0x00, 0x11, 0x11, 5, 3 }));
        });
    }

    /// <summary>
    /// Tests that the reason why the duel didn't start is shown as a message, because these
    /// clients don't get it with the result.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <param name="hasMessage">If set to <c>true</c>, a message is expected.</param>
    [TestCase(DuelStartResult.FailedByTooLowLevel, true)]
    [TestCase(DuelStartResult.FailedByNotEnoughMoney, true)]
    [TestCase(DuelStartResult.FailedByNoFreeRoom, true)]
    [TestCase(DuelStartResult.Refused, false)]
    [TestCase(DuelStartResult.Success, false)]
    public async Task FailureReasonIsShownAsMessageAsync(DuelStartResult result, bool hasMessage)
    {
        var manager = new PlugInManager(null, new NullLoggerFactory(), null, null);
        manager.RegisterPlugIn<IShowMessagePlugIn, ShowMessagePlugIn>();
        var (player, output) = PlayerTestHelper.CreateRemotePlayer(manager, new ClientVersion(0, 97, ClientLanguage.English));
        var (opponent, _) = PlayerTestHelper.CreateRemotePlayer();

        await new ShowDuelRequestResultPlugInSeason3(player).ShowDuelRequestResultAsync(result, opponent).ConfigureAwait(false);

        // The first packet is the result of the duel request.
        var message = output.ToArray().Skip(16).ToArray();
        Assert.That(message.Length > 0 && message[2] == 0x0D, Is.EqualTo(hasMessage));
    }

    /// <summary>
    /// Tests that all clients before Season 4 use the packets without sub codes, and the others don't.
    /// </summary>
    /// <param name="season">The season of the client.</param>
    /// <param name="episode">The episode of the client.</param>
    /// <param name="isOldProtocol">If set to <c>true</c>, the packets without sub codes are expected.</param>
    [TestCase(0, 95, true)]
    [TestCase(0, 97, true)]
    [TestCase(1, 0, true)]
    [TestCase(3, 1, true)]
    [TestCase(4, 0, false)]
    [TestCase(6, 3, false)]
    [TestCase(106, 3, false)]
    public void ProtocolIsSelectedByClientVersion(byte season, byte episode, bool isOldProtocol)
    {
        var clientVersion = new ClientVersion(season, episode, ClientLanguage.English);
        var manager = new PlugInManager(null, new NullLoggerFactory(), null, null);
        manager.RegisterPlugIn<IShowDuelRequestPlugIn, ShowDuelRequestPlugIn>();
        manager.RegisterPlugIn<IShowDuelRequestPlugIn, ShowDuelRequestPlugInSeason3>();
        manager.RegisterPlugIn<IShowDuelRequestResultPlugIn, ShowDuelRequestResultPlugIn>();
        manager.RegisterPlugIn<IShowDuelRequestResultPlugIn, ShowDuelRequestResultPlugInSeason3>();
        manager.RegisterPlugIn<IShowDuelScoreUpdatePlugIn, ShowDuelScoreUpdatePlugIn>();
        manager.RegisterPlugIn<IShowDuelScoreUpdatePlugIn, ShowDuelScoreUpdatePlugInSeason3>();
        manager.RegisterPlugIn<IDuelEndedPlugIn, DuelEndedPlugIn>();
        manager.RegisterPlugIn<IDuelEndedPlugIn, DuelEndedPlugInSeason3>();
        manager.RegisterPlugIn<IDuelFinishedPlugIn, DuelFinishedPlugIn>();
        manager.RegisterPlugIn<IDuelFinishedPlugIn, DuelFinishedPlugInSeason3>();
        manager.RegisterPlugIn<IPacketHandlerPlugIn, DuelStartRequestHandlerPlugInSeason3>();
        manager.RegisterPlugIn<IPacketHandlerPlugIn, DuelStartResponseHandlerPlugInSeason3>();
        manager.RegisterPlugIn<IPacketHandlerPlugIn, DuelStopRequestHandlerPlugInSeason3>();

        var (player, _) = PlayerTestHelper.CreateRemotePlayer(manager, clientVersion);
        var views = new ViewPlugInContainer(player, clientVersion, manager);
        var clientVersionProvider = new Mock<IClientVersionProvider>();
        clientVersionProvider.Setup(p => p.ClientVersion).Returns(clientVersion);
        var handlers = new MainPacketHandlerPlugInContainer(clientVersionProvider.Object, manager, new NullLoggerFactory());
        handlers.Initialize();

        Assert.Multiple(() =>
        {
            Assert.That(views.GetPlugIn<IShowDuelRequestPlugIn>() is ShowDuelRequestPlugInSeason3, Is.EqualTo(isOldProtocol));
            Assert.That(views.GetPlugIn<IShowDuelRequestResultPlugIn>() is ShowDuelRequestResultPlugInSeason3, Is.EqualTo(isOldProtocol));
            Assert.That(views.GetPlugIn<IShowDuelScoreUpdatePlugIn>() is ShowDuelScoreUpdatePlugInSeason3, Is.EqualTo(isOldProtocol));
            Assert.That(views.GetPlugIn<IDuelEndedPlugIn>() is DuelEndedPlugInSeason3, Is.EqualTo(isOldProtocol));
            Assert.That(views.GetPlugIn<IDuelFinishedPlugIn>() is DuelFinishedPlugInSeason3, Is.EqualTo(isOldProtocol));
            Assert.That(handlers[0xAA] is DuelStartRequestHandlerPlugInSeason3, Is.EqualTo(isOldProtocol));
            Assert.That(handlers[0xAB] is DuelStopRequestHandlerPlugInSeason3, Is.EqualTo(isOldProtocol));
            Assert.That(handlers[0xAC] is DuelStartResponseHandlerPlugInSeason3, Is.EqualTo(isOldProtocol));
        });
    }
}
