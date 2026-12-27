// <copyright file="ServerFlowTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.Packets.ConnectServer;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using TradeRequest = MUnique.OpenMU.Network.Packets.ServerToClient.TradeRequest;

/// <summary>
/// Plays the basic flows of a game client against the complete server, over real network connections.
/// Every test uses its own test accounts, because all of them share the same server.
/// This class runs them with in-memory data, <see cref="PostgreSqlServerFlowTests"/> with a real database.
/// </summary>
[TestFixture]
internal class ServerFlowTests
{
    private TestServer _server = null!;

    /// <summary>
    /// Gets the server on which the tests play.
    /// </summary>
    protected TestServer Server => this._server;

    /// <summary>
    /// Starts the server.
    /// </summary>
    [OneTimeSetUp]
    public async Task StartServerAsync()
    {
        this._server = await this.CreateServerAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Stops the server, and cleans up its data afterwards.
    /// </summary>
    [OneTimeTearDown]
    public async Task StopServerAsync()
    {
        try
        {
            this._server?.Dispose();
        }
        finally
        {
            await this.CleanUpDataAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that the connect server lists all game servers.
    /// </summary>
    [Test]
    public async Task ConnectServerListsGameServersAsync()
    {
        await using var client = await TestClient.ConnectToConnectServerAsync(this._server).ConfigureAwait(false);

        await client.Connection.SendServerListRequestAsync().ConfigureAwait(false);
        ServerListResponse list = await client.WaitForAsync(ServerListResponse.Code, ServerListResponse.SubCode).ConfigureAwait(false);

        Assert.That(Enumerable.Range(0, list.ServerCount).Select(i => list[i].ServerId), Is.EquivalentTo(new[] { 0, 1, 2 }));
    }

    /// <summary>
    /// Tests that a wrong password and an unknown account are refused with the same answer, so that nobody can
    /// find out which accounts exist, and that the client can try it again.
    /// </summary>
    [Test]
    public async Task LoginNeedsCorrectCredentialsAsync()
    {
        await using var client = await TestClient.ConnectToGameServerAsync(this._server).ConfigureAwait(false);

        Assert.That(await client.LoginAsync("test0", "wrong").ConfigureAwait(false), Is.EqualTo(LoginResponse.LoginResult.InvalidPassword));
        Assert.That(await client.LoginAsync("unknown", "unknown").ConfigureAwait(false), Is.EqualTo(LoginResponse.LoginResult.InvalidPassword));
        Assert.That(await client.LoginAsync("test0", "test0").ConfigureAwait(false), Is.EqualTo(LoginResponse.LoginResult.Okay));
    }

    /// <summary>
    /// Tests that an account can be logged in only once, also when another game server is used, and that it's
    /// available again after the connection was lost.
    /// </summary>
    [Test]
    public async Task AccountIsLoggedInOnlyOnceAsync()
    {
        await using (await TestClient.LoginAsync(this._server, "test1").ConfigureAwait(false))
        {
            await using var second = await TestClient.ConnectToGameServerAsync(this._server, 1).ConfigureAwait(false);
            Assert.That(await second.LoginAsync("test1", "test1").ConfigureAwait(false), Is.EqualTo(LoginResponse.LoginResult.AccountAlreadyConnected));
        }

        await using var third = await TestClient.LoginAgainAsync(this._server, "test1", 1).ConfigureAwait(false);
        Assert.That(await third.GetCharacterNamesAsync().ConfigureAwait(false), Does.Contain("test1Dk"));
    }

    /// <summary>
    /// Tests that a character can be created and deleted, and that both is still the case at the next login.
    /// </summary>
    [Test]
    public async Task CharacterCanBeCreatedAndDeletedAsync()
    {
        const string account = "testunlock";
        const string name = "Newcomer";
        IReadOnlyList<string> previousNames;
        await using (var client = await TestClient.LoginAsync(this._server, account).ConfigureAwait(false))
        {
            previousNames = await client.GetCharacterNamesAsync().ConfigureAwait(false);
            await client.Connection.SendCreateCharacterAsync(name, CharacterClassNumber.DarkKnight).ConfigureAwait(false);
            CharacterCreationSuccessful created = await client.WaitForAsync(CharacterCreationSuccessful.Code, CharacterCreationSuccessful.SubCode).ConfigureAwait(false);
            Assert.That(created.Success, Is.True);
            Assert.That(created.CharacterName, Is.EqualTo(name));
        }

        await using (var client = await TestClient.LoginAgainAsync(this._server, account).ConfigureAwait(false))
        {
            Assert.That(await client.GetCharacterNamesAsync().ConfigureAwait(false), Is.EquivalentTo(previousNames.Append(name)));
            Assert.That(await DeleteAsync(client, "wrong").ConfigureAwait(false), Is.EqualTo(CharacterDeleteResponse.CharacterDeleteResult.WrongSecurityCode));
            Assert.That(await DeleteAsync(client, account).ConfigureAwait(false), Is.EqualTo(CharacterDeleteResponse.CharacterDeleteResult.Successful));
        }

        await using (var client = await TestClient.LoginAgainAsync(this._server, account).ConfigureAwait(false))
        {
            Assert.That(await client.GetCharacterNamesAsync().ConfigureAwait(false), Is.EquivalentTo(previousNames));
        }

        async Task<CharacterDeleteResponse.CharacterDeleteResult> DeleteAsync(TestClient client, string securityCode)
        {
            await client.Connection.SendDeleteCharacterAsync(name, securityCode).ConfigureAwait(false);
            CharacterDeleteResponse response = await client.WaitForAsync(CharacterDeleteResponse.Code, CharacterDeleteResponse.SubCode).ConfigureAwait(false);
            return response.Result;
        }
    }

    /// <summary>
    /// Tests that players see each other, their movement and their chat messages.
    /// </summary>
    [Test]
    public async Task PlayersSeeEachOtherAsync()
    {
        await using var player = await TestClient.LoginAsync(this._server, "test2").ConfigureAwait(false);
        await player.EnterGameAsync("test2Dk").ConfigureAwait(false);
        await using var gameMaster = await TestClient.LoginAgainAsync(this._server, "testgm").ConfigureAwait(false);
        await gameMaster.EnterGameAsync("testgmDk").ConfigureAwait(false);

        // Characters enter the game at a random place, so the game master brings both to a place in Lorencia where all fields around are walkable.
        await gameMaster.Connection.SendPublicChatMessageAsync("testgmDk", "/teleport 130 112").ConfigureAwait(false);
        await gameMaster.Connection.SendPublicChatMessageAsync("testgmDk", "/track test2Dk").ConfigureAwait(false);
        MapChanged start = await player.WaitForAsync(MapChanged.Code, MapChanged.SubCode).ConfigureAwait(false);
        await player.WaitForCharacterAsync("testgmDk").ConfigureAwait(false);
        await gameMaster.WaitForCharacterAsync("test2Dk").ConfigureAwait(false);

        // The direction 0 leads to the lower coordinates.
        await player.Connection.SendWalkRequestAsync(start.PositionX, start.PositionY, 1, 0, new byte[] { 0 }).ConfigureAwait(false);
        await gameMaster.WaitForAsync(
            ObjectWalked.Code,
            null,
            packet => (((ObjectWalked)packet).TargetX, ((ObjectWalked)packet).TargetY) == (start.PositionX - 1, start.PositionY - 1)).ConfigureAwait(false);

        await player.Connection.SendPublicChatMessageAsync("test2Dk", "Hello!").ConfigureAwait(false);
        ChatMessage message = await gameMaster.WaitForAsync(ChatMessage.Code, null, packet => ((ChatMessage)packet).Sender == "test2Dk").ConfigureAwait(false);
        Assert.That(message.Message, Is.EqualTo("Hello!"));
    }

    /// <summary>
    /// Tests that a whispered message reaches its receiver, and that the sender gets to know when there is none.
    /// </summary>
    [Test]
    public async Task WhisperReachesReceiverAsync()
    {
        await using var sender = await TestClient.LoginAsync(this._server, "test3").ConfigureAwait(false);
        await sender.EnterGameAsync("test3Dk").ConfigureAwait(false);
        await using var receiver = await TestClient.LoginAsync(this._server, "test4").ConfigureAwait(false);
        await receiver.EnterGameAsync("test4Dk").ConfigureAwait(false);

        await sender.Connection.SendWhisperMessageAsync("test4Dk", "Psst!").ConfigureAwait(false);

        ChatMessage message = await receiver.WaitForAsync((byte)ChatMessage.ChatMessageType.Whisper).ConfigureAwait(false);
        Assert.That(message.Sender, Is.EqualTo("test3Dk"));
        Assert.That(message.Message, Is.EqualTo("Psst!"));

        await sender.Connection.SendWhisperMessageAsync("Nobody", "Psst!").ConfigureAwait(false);
        await sender.WaitForAsync(ServerMessage.Code, null, packet => ((ServerMessage)packet).Message.Contains("Nobody")).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that a player can go back to the character selection and enter the game with another character.
    /// </summary>
    [Test]
    public async Task PlayerCanChangeCharacterAsync()
    {
        await using var client = await TestClient.LoginAsync(this._server, "test5").ConfigureAwait(false);
        await client.EnterGameAsync("test5Dk").ConfigureAwait(false);

        await client.Connection.SendLogOutAsync(LogOutType.BackToCharacterSelection).ConfigureAwait(false);
        LogoutResponse response = await client.WaitForAsync(LogoutResponse.Code, LogoutResponse.SubCode).ConfigureAwait(false);
        Assert.That(response.Type, Is.EqualTo(LogOutType.BackToCharacterSelection));

        var information = await client.EnterGameAsync("test5Dw").ConfigureAwait(false);
        Assert.That(information.MapId, Is.Zero);
    }

    /// <summary>
    /// Tests that players can trade an item and money, and that both is still the
    /// case at the next login.
    /// </summary>
    [Test]
    public async Task PlayersCanTradeAsync()
    {
        const uint tradedMoney = 100000;
        const byte tradedSlot = 12;
        const string giver = "test6Dw";
        const string receiver = "test7Dw";
        uint giverMoney;
        uint receiverMoney;
        IReadOnlyList<byte> giverSlots;
        IReadOnlyList<byte> receiverSlots;
        await using (var receiverClient = await TestClient.LoginAsync(this._server, "test7").ConfigureAwait(false))
        await using (var giverClient = await TestClient.LoginAsync(this._server, "test6").ConfigureAwait(false))
        {
            receiverMoney = (await receiverClient.EnterGameAsync(receiver).ConfigureAwait(false)).Money;
            receiverSlots = await receiverClient.GetInventorySlotsAsync().ConfigureAwait(false);
            giverMoney = (await giverClient.EnterGameAsync(giver).ConfigureAwait(false)).Money;
            giverSlots = await giverClient.GetInventorySlotsAsync().ConfigureAwait(false);
            await this.BringPlayersToAsync(130, 112, (receiverClient, receiver), (giverClient, giver)).ConfigureAwait(false);

            await giverClient.Connection.SendTradeRequestAsync(await giverClient.WaitForCharacterAsync(receiver).ConfigureAwait(false)).ConfigureAwait(false);
            TradeRequest request = await receiverClient.WaitForAsync(TradeRequest.Code).ConfigureAwait(false);
            Assert.That(request.Name, Is.EqualTo(giver));
            await receiverClient.Connection.SendTradeRequestResponseAsync(true).ConfigureAwait(false);
            TradeRequestAnswer answer = await giverClient.WaitForAsync(TradeRequestAnswer.Code).ConfigureAwait(false);
            Assert.That(answer.Accepted, Is.True);

            await giverClient.Connection.SendItemMoveRequestAsync(ItemStorageKind.Inventory, tradedSlot, new byte[12], ItemStorageKind.Trade, 0).ConfigureAwait(false);
            await receiverClient.WaitForAsync(TradeItemAdded.Code).ConfigureAwait(false);
            await giverClient.Connection.SendSetTradeMoneyAsync(tradedMoney).ConfigureAwait(false);
            TradeMoneyUpdate money = await receiverClient.WaitForAsync(TradeMoneyUpdate.Code).ConfigureAwait(false);
            Assert.That(money.MoneyAmount, Is.EqualTo(tradedMoney));

            await giverClient.Connection.SendTradeButtonStateChangeAsync(TradeButtonState.Checked).ConfigureAwait(false);
            await receiverClient.WaitForAsync(TradeButtonStateChanged.Code, null, packet => ((TradeButtonStateChanged)packet).State == TradeButtonStateChanged.TradeButtonState.Checked).ConfigureAwait(false);
            await receiverClient.Connection.SendTradeButtonStateChangeAsync(TradeButtonState.Checked).ConfigureAwait(false);
            foreach (var client in new[] { giverClient, receiverClient })
            {
                TradeFinished finished = await client.WaitForAsync(TradeFinished.Code).ConfigureAwait(false);
                Assert.That(finished.Result, Is.EqualTo(TradeFinished.TradeResult.Success));
            }
        }

        await using var giverAfterwards = await TestClient.LoginAgainAsync(this._server, "test6").ConfigureAwait(false);
        Assert.That((await giverAfterwards.EnterGameAsync(giver).ConfigureAwait(false)).Money, Is.EqualTo(giverMoney - tradedMoney));
        Assert.That(await giverAfterwards.GetInventorySlotsAsync().ConfigureAwait(false), Is.EquivalentTo(giverSlots.Where(slot => slot != tradedSlot)));
        await using var receiverAfterwards = await TestClient.LoginAgainAsync(this._server, "test7").ConfigureAwait(false);
        Assert.That((await receiverAfterwards.EnterGameAsync(receiver).ConfigureAwait(false)).Money, Is.EqualTo(receiverMoney + tradedMoney));
        var newReceiverSlots = await receiverAfterwards.GetInventorySlotsAsync().ConfigureAwait(false);
        Assert.That(newReceiverSlots, Is.SupersetOf(receiverSlots));
        Assert.That(newReceiverSlots, Has.Count.EqualTo(receiverSlots.Count + 1));
    }

    /// <summary>
    /// Tests that a player can buy an item of a merchant, and that it's still there at the next login.
    /// </summary>
    [Test]
    public async Task PlayerCanBuyItemAsync()
    {
        const string account = "test8";
        const string character = "test8Dw";
        const ushort merchantNumber = 254;
        uint money;
        byte boughtSlot;
        await using (var client = await TestClient.LoginAsync(this._server, account).ConfigureAwait(false))
        {
            await client.EnterGameAsync(character).ConfigureAwait(false);
            var slots = await client.GetInventorySlotsAsync().ConfigureAwait(false);
            await this.BringPlayersToAsync(120, 114, (client, character)).ConfigureAwait(false);

            await client.Connection.SendTalkToNpcRequestAsync(await client.WaitForNpcAsync(merchantNumber).ConfigureAwait(false)).ConfigureAwait(false);
            StoreItemList store = await client.WaitForAsync(StoreItemList.Code).ConfigureAwait(false);
            Assert.That(store.ItemCount, Is.Positive);
            await client.Connection.SendBuyItemFromNpcRequestAsync(0).ConfigureAwait(false);
            ItemBought bought = await client.WaitForAsync(ItemBought.Code).ConfigureAwait(false);
            boughtSlot = bought.InventorySlot;
            Assert.That(slots, Does.Not.Contain(boughtSlot));
            InventoryMoneyUpdate moneyUpdate = await client.WaitForAsync(InventoryMoneyUpdate.Code, InventoryMoneyUpdate.SubCode).ConfigureAwait(false);
            money = moneyUpdate.Money;
        }

        await using var clientAfterwards = await TestClient.LoginAgainAsync(this._server, account).ConfigureAwait(false);
        Assert.That((await clientAfterwards.EnterGameAsync(character).ConfigureAwait(false)).Money, Is.EqualTo(money));
        Assert.That(await clientAfterwards.GetInventorySlotsAsync().ConfigureAwait(false), Does.Contain(boughtSlot));
    }

    /// <summary>
    /// Tests that players can form a party and chat in it.
    /// </summary>
    [Test]
    public async Task PlayersCanFormPartyAsync()
    {
        const string master = "test9Dk";
        const string member = "test300Dk";
        await using var memberClient = await TestClient.LoginAsync(this._server, "test300").ConfigureAwait(false);
        await memberClient.EnterGameAsync(member).ConfigureAwait(false);
        await using var masterClient = await TestClient.LoginAsync(this._server, "test9").ConfigureAwait(false);
        await masterClient.EnterGameAsync(master).ConfigureAwait(false);
        await this.BringPlayersToAsync(130, 112, (memberClient, member), (masterClient, master)).ConfigureAwait(false);

        await masterClient.Connection.SendPartyInviteRequestAsync(await masterClient.WaitForCharacterAsync(member).ConfigureAwait(false)).ConfigureAwait(false);
        PartyRequest request = await memberClient.WaitForAsync(PartyRequest.Code).ConfigureAwait(false);
        await memberClient.Connection.SendPartyInviteResponseAsync(true, request.RequesterId).ConfigureAwait(false);
        foreach (var client in new[] { masterClient, memberClient })
        {
            PartyList list = await client.WaitForAsync(PartyList.Code, PartyList.SubCode, packet => ((PartyList)packet).Count == 2).ConfigureAwait(false);
            Assert.That(new[] { list[0].Name, list[1].Name }, Is.EqualTo(new[] { master, member }));
        }

        await memberClient.Connection.SendPublicChatMessageAsync(member, "~Ready!").ConfigureAwait(false);
        ChatMessage message = await masterClient.WaitForAsync(ChatMessage.Code, null, packet => ((ChatMessage)packet).Sender == member).ConfigureAwait(false);
        Assert.That(message.Message, Is.EqualTo("~Ready!"));
    }

    /// <summary>
    /// Tests that players on different game servers can become friends, and that they see when the other one comes and goes.
    /// </summary>
    [Test]
    public async Task PlayersOfDifferentServersCanBecomeFriendsAsync()
    {
        const string requester = "test400Dk";
        const string responder = "quest1Dk";
        await using var requesterClient = await TestClient.LoginAsync(this._server, "test400").ConfigureAwait(false);
        await requesterClient.EnterGameAsync(requester).ConfigureAwait(false);
        await using (var responderClient = await TestClient.LoginAsync(this._server, "quest1", 1).ConfigureAwait(false))
        {
            await responderClient.EnterGameAsync(responder).ConfigureAwait(false);

            await requesterClient.Connection.SendFriendAddRequestAsync(responder).ConfigureAwait(false);
            FriendRequest request = await responderClient.WaitForAsync(FriendRequest.Code).ConfigureAwait(false);
            Assert.That(request.Requester, Is.EqualTo(requester));
            await responderClient.Connection.SendFriendAddResponseAsync(true, requester).ConfigureAwait(false);
            await WaitForFriendStateAsync(requesterClient, responder, 1).ConfigureAwait(false);
            await WaitForFriendStateAsync(responderClient, requester, 0).ConfigureAwait(false);
        }

        await WaitForFriendStateAsync(requesterClient, responder, (byte)SpecialServerId.Offline).ConfigureAwait(false);

        await using var responderAgain = await TestClient.LoginAgainAsync(this._server, "quest1", 2).ConfigureAwait(false);
        await responderAgain.EnterGameAsync(responder).ConfigureAwait(false);
        MessengerInitialization messenger = await responderAgain.WaitForAsync(MessengerInitialization.Code).ConfigureAwait(false);
        Assert.That(messenger.FriendCount, Is.EqualTo(1));
        Assert.That(messenger[0].Name, Is.EqualTo(requester));
        await WaitForFriendStateAsync(requesterClient, responder, 2).ConfigureAwait(false);
        await WaitForFriendStateAsync(responderAgain, requester, 0).ConfigureAwait(false);

        static async Task WaitForFriendStateAsync(TestClient client, string friend, byte serverId)
        {
            await client.WaitForAsync(
                FriendOnlineStateUpdate.Code,
                null,
                packet => ((FriendOnlineStateUpdate)packet).FriendName == friend && ((FriendOnlineStateUpdate)packet).ServerId == serverId).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Stops the server and starts it again with the same data.
    /// </summary>
    protected async Task RestartServerAsync()
    {
        this._server.Dispose();
        this._server = null!;
        this._server = await this.CreateServerAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Creates and starts the server.
    /// </summary>
    /// <returns>The started server.</returns>
    protected virtual Task<TestServer> CreateServerAsync() => TestServer.StartWithDemoDataAsync(TestClientVersion.Season6);

    /// <summary>
    /// Cleans up the data of the server, after it was stopped.
    /// </summary>
    protected virtual Task CleanUpDataAsync() => Task.CompletedTask;

    /// <summary>
    /// Lets a game master bring players to a place in Lorencia, because characters enter the game at a random place.
    /// The players come one after another, so everyone sees the previous ones appear after the own arrival.
    /// </summary>
    private async Task BringPlayersToAsync(byte x, byte y, params (TestClient Client, string Character)[] players)
    {
        const string gameMasterName = "testgmDk";
        await using var gameMaster = await TestClient.LoginAgainAsync(this._server, "testgm").ConfigureAwait(false);
        await gameMaster.EnterGameAsync(gameMasterName).ConfigureAwait(false);
        await gameMaster.Connection.SendPublicChatMessageAsync(gameMasterName, $"/teleport {x} {y}").ConfigureAwait(false);
        foreach (var (client, character) in players)
        {
            await gameMaster.Connection.SendPublicChatMessageAsync(gameMasterName, $"/track {character}").ConfigureAwait(false);
            await client.WaitForAsync(MapChanged.Code, MapChanged.SubCode).ConfigureAwait(false);
            await client.WaitUntilHandledAsync().ConfigureAwait(false);
        }
    }
}
