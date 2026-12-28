// <copyright file="OldClientFlowTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.Packets.ConnectServer;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using TradeRequest = MUnique.OpenMU.Network.Packets.ServerToClient.TradeRequest;

/// <summary>
/// Plays basic flows with the clients before season 1, whose packets and encryption differ from the ones of season 6.
/// Every client plays on a server with the data of its version.
/// </summary>
[TestFixtureSource(nameof(ClientVersions))]
[ServerLogOnFailure]
internal class OldClientFlowTests
{
    /// <summary>
    /// The characters see each other within 12 fields. With this distance, they still do after some steps.
    /// </summary>
    private const int NearDistance = 8;

    private readonly TestClientVersion _version;

    private TestServer _server = null!;

    /// <summary>
    /// Initializes a new instance of the <see cref="OldClientFlowTests"/> class.
    /// </summary>
    /// <param name="version">The version of the client.</param>
    public OldClientFlowTests(TestClientVersion version)
    {
        this._version = version;
    }

    private static IEnumerable<TestClientVersion> ClientVersions => [TestClientVersion.Version075, TestClientVersion.Version095d, TestClientVersion.Version097k];

    /// <summary>
    /// Starts the server.
    /// </summary>
    [OneTimeSetUp]
    public async Task StartServerAsync()
    {
        this._server = await TestServer.StartWithDemoDataAsync(this._version).ConfigureAwait(false);
    }

    /// <summary>
    /// Stops the server.
    /// </summary>
    [OneTimeTearDown]
    public void StopServer()
    {
        this._server?.Dispose();
    }

    /// <summary>
    /// Tests that the connect server lists all game servers in the format of the old clients.
    /// </summary>
    [Test]
    public async Task ConnectServerListsGameServersAsync()
    {
        await using var client = await TestClient.ConnectToConnectServerAsync(this._server).ConfigureAwait(false);

        await client.Connection.SendServerListRequestOldAsync().ConfigureAwait(false);
        ServerListResponseOld list = await client.WaitForAsync(ServerListResponseOld.Code, ServerListResponseOld.SubCode).ConfigureAwait(false);

        Assert.That(Enumerable.Range(0, list.ServerCount).Select(i => list[i].ServerId), Is.EquivalentTo(new[] { 0, 1, 2 }));
    }

    /// <summary>
    /// Tests that the login needs the correct password, and that the client gets the characters of the account afterwards.
    /// </summary>
    [Test]
    public async Task PlayerCanLogInAsync()
    {
        await using var client = await TestClient.ConnectToGameServerAsync(this._server).ConfigureAwait(false);

        Assert.That(await client.LoginAsync("test0", "wrong").ConfigureAwait(false), Is.EqualTo(LoginResponse.LoginResult.InvalidPassword));
        Assert.That(await client.LoginAsync("test0", "test0").ConfigureAwait(false), Is.EqualTo(LoginResponse.LoginResult.Okay));
        Assert.That(await client.GetCharacterNamesAsync().ConfigureAwait(false), Is.SupersetOf(new[] { "test0Dk", "test0Dw", "test0Elf" }));
    }

    /// <summary>
    /// Tests that a spent level-up point is still spent at the next login.
    /// </summary>
    [Test]
    public async Task PlayerCanSpendLevelUpPointAsync()
    {
        const string account = "test9";
        const string character = "test9Dw";
        ushort strength;
        await using (var client = await TestClient.LoginAgainAsync(this._server, account).ConfigureAwait(false))
        {
            strength = (await client.EnterGameAsync(character).ConfigureAwait(false)).Strength;
            await client.Connection.SendIncreaseCharacterStatPointAsync(CharacterStatAttribute.Strength).ConfigureAwait(false);
            await client.WaitForAsync(CharacterStatIncreaseResponse.Code, CharacterStatIncreaseResponse.SubCode).ConfigureAwait(false);
        }

        await using var clientAfterwards = await TestClient.LoginAgainAsync(this._server, account).ConfigureAwait(false);
        Assert.That((await clientAfterwards.EnterGameAsync(character).ConfigureAwait(false)).Strength, Is.EqualTo(strength + 1));
    }

    /// <summary>
    /// Tests that players see each other, their movement and their chat messages.
    /// </summary>
    [Test]
    public async Task PlayersSeeEachOtherAsync()
    {
        await using var players = await this.EnterGameWithNeighborsAsync().ConfigureAwait(false);
        var (walker, observer) = (players.First, players.Second);
        var walkerId = await observer.Client.WaitForCharacterAsync(walker.Name).ConfigureAwait(false);
        await walker.Client.WaitForCharacterAsync(observer.Name).ConfigureAwait(false);

        // There may be an obstacle next to the character, so it tries all directions.
        var hasWalked = false;
        for (byte direction = 0; direction < 8 && !hasWalked; direction++)
        {
            await walker.Client.Connection.SendWalkRequest075Async(walker.State.X, walker.State.Y, 1, direction, new[] { (byte)(direction << 4) }).ConfigureAwait(false);
            await walker.Client.Connection.SendPublicChatMessageAsync(walker.Name, $"Step {direction}").ConfigureAwait(false);

            // The message comes after the movement, if there is one.
            ChatMessage message = await observer.Client.WaitForAsync(ChatMessage.Code, null, packet => ((ChatMessage)packet).Sender == walker.Name).ConfigureAwait(false);
            Assert.That(message.Message, Is.EqualTo($"Step {direction}"));
            hasWalked = observer.Client.HasReceivedPacket(ObjectWalked075.Code, null, packet => ((ObjectWalked075)packet).ObjectId == walkerId);
        }

        Assert.That(hasWalked, Is.True);
        ObjectWalked075 walked = await observer.Client.WaitForAsync(ObjectWalked075.Code, null, packet => ((ObjectWalked075)packet).ObjectId == walkerId).ConfigureAwait(false);
        Assert.That(Math.Max(Math.Abs(walked.TargetX - walker.State.X), Math.Abs(walked.TargetY - walker.State.Y)), Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that players can trade money, and that both have the right amount at the next login.
    /// </summary>
    [Test]
    public async Task PlayersCanTradeAsync()
    {
        const uint tradedMoney = 1000;
        await using var players = await this.EnterGameWithNeighborsAsync().ConfigureAwait(false);
        var (giver, receiver) = (players.First, players.Second);

        await giver.Client.Connection.SendTradeRequestAsync(await giver.Client.WaitForCharacterAsync(receiver.Name).ConfigureAwait(false)).ConfigureAwait(false);
        TradeRequest request = await receiver.Client.WaitForAsync(TradeRequest.Code).ConfigureAwait(false);
        Assert.That(request.Name, Is.EqualTo(giver.Name));
        await receiver.Client.Connection.SendTradeRequestResponseAsync(true).ConfigureAwait(false);
        TradeRequestAnswer answer = await giver.Client.WaitForAsync(TradeRequestAnswer.Code).ConfigureAwait(false);
        Assert.That(answer.Accepted, Is.True);

        await giver.Client.Connection.SendSetTradeMoneyAsync(tradedMoney).ConfigureAwait(false);
        TradeMoneyUpdate money = await receiver.Client.WaitForAsync(TradeMoneyUpdate.Code).ConfigureAwait(false);
        Assert.That(money.MoneyAmount, Is.EqualTo(tradedMoney));

        await giver.Client.Connection.SendTradeButtonStateChangeAsync(TradeButtonState.Checked).ConfigureAwait(false);
        await receiver.Client.WaitForAsync(TradeButtonStateChanged.Code, null, packet => ((TradeButtonStateChanged)packet).State == TradeButtonStateChanged.TradeButtonState.Checked).ConfigureAwait(false);
        await receiver.Client.Connection.SendTradeButtonStateChangeAsync(TradeButtonState.Checked).ConfigureAwait(false);
        foreach (var player in new[] { giver, receiver })
        {
            TradeFinished finished = await player.Client.WaitForAsync(TradeFinished.Code).ConfigureAwait(false);
            Assert.That(finished.Result, Is.EqualTo(TradeFinished.TradeResult.Success));
            await player.Client.DisposeAsync().ConfigureAwait(false);
        }

        Assert.That(await GetMoneyAsync(giver).ConfigureAwait(false), Is.EqualTo(giver.State.Money - tradedMoney));
        Assert.That(await GetMoneyAsync(receiver).ConfigureAwait(false), Is.EqualTo(receiver.State.Money + tradedMoney));

        async Task<uint> GetMoneyAsync(Player player)
        {
            await using var client = await TestClient.LoginAgainAsync(this._server, player.Account).ConfigureAwait(false);
            return (await client.EnterGameAsync(player.Name).ConfigureAwait(false)).Money;
        }
    }

    /// <summary>
    /// Lets players enter the game until two of them are near to each other. The data of the old versions has no game
    /// master who could bring them together, and the characters are at random places of the town. The place is so small
    /// that two of the ten accounts are always near enough.
    /// </summary>
    private async Task<Neighbors> EnterGameWithNeighborsAsync()
    {
        var clients = new List<TestClient>();
        Neighbors? neighbors = null;
        try
        {
            var players = new List<Player>();
            for (var i = 0; i < 10 && neighbors is null; i++)
            {
                var account = $"test{i}";
                var name = $"{account}Dk";
                var client = await TestClient.LoginAgainAsync(this._server, account).ConfigureAwait(false);
                clients.Add(client);
                var player = new Player(account, name, client, await client.EnterGameAsync(name).ConfigureAwait(false));
                if (players.Find(other => IsNear(other.State, player.State)) is { } neighbor)
                {
                    neighbors = new Neighbors(neighbor, player, clients);
                }

                players.Add(player);
            }

            return neighbors ?? throw new AssertionException("No characters are near to each other.");
        }
        finally
        {
            // Otherwise, the accounts would stay logged in, and the following tests would fail because of that.
            if (neighbors is null)
            {
                await DisposeAllAsync(clients).ConfigureAwait(false);
            }
        }
    }

    private static bool IsNear(TestCharacterState first, TestCharacterState second)
        => Math.Abs(first.X - second.X) <= NearDistance && Math.Abs(first.Y - second.Y) <= NearDistance;

    private static async ValueTask DisposeAllAsync(IEnumerable<TestClient> clients)
    {
        foreach (var client in clients)
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    private sealed record Player(string Account, string Name, TestClient Client, TestCharacterState State);

    private sealed record Neighbors(Player First, Player Second, IReadOnlyList<TestClient> Clients) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => DisposeAllAsync(this.Clients);
    }
}
