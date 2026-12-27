// <copyright file="ServerFlowTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.Packets.ConnectServer;
using MUnique.OpenMU.Network.Packets.ServerToClient;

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
        await using var gameMaster = await TestClient.LoginAsync(this._server, "testgm").ConfigureAwait(false);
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
    protected virtual Task<TestServer> CreateServerAsync() => TestServer.StartWithDemoDataAsync();

    /// <summary>
    /// Cleans up the data of the server, after it was stopped.
    /// </summary>
    protected virtual Task CleanUpDataAsync() => Task.CompletedTask;
}
