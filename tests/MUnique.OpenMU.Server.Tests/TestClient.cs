// <copyright file="TestClient.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using System.Buffers;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.Packets.ConnectServer;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.Network.Xor;
using Pipelines.Sockets.Unofficial;

/// <summary>
/// A scripted game client, which talks to the server like a real client of the <see cref="TestClientVersion"/>.
/// </summary>
internal sealed class TestClient : IAsyncDisposable
{
    private const int LoginNameLength = 10;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly TestClientVersion _version;
    private readonly Connection _connection;
    private readonly TaskCompletionSource _disconnected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _lock = new();
    private readonly List<byte[]> _receivedPackets = [];
    private TaskCompletionSource _packetReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _lastUnknownReceiver;

    private TestClient(TestClientVersion version, Connection connection)
    {
        this._version = version;
        this._connection = connection;
        connection.PacketReceived += this.OnPacketReceivedAsync;
        connection.Disconnected += this.OnDisconnectedAsync;
        _ = connection.BeginReceiveAsync();
    }

    /// <summary>
    /// Gets the connection to send packets.
    /// </summary>
    public IConnection Connection => this._connection;

    /// <summary>
    /// Connects to the connect server and waits for its greeting.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>The connected client.</returns>
    public static async Task<TestClient> ConnectToConnectServerAsync(TestServer server)
    {
        // The connect server doesn't encrypt its packets.
        var client = await ConnectAsync(server.ClientVersion, new IPEndPoint(IPAddress.Loopback, server.ConnectServerPort), null).ConfigureAwait(false);
        await client.WaitForAsync(Hello.Code, Hello.SubCode).ConfigureAwait(false);
        return client;
    }

    /// <summary>
    /// Connects to a game server in the same way as the real client: it gets the address from the connect server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="gameServerId">The identifier of the game server.</param>
    /// <returns>The connected client.</returns>
    public static async Task<TestClient> ConnectToGameServerAsync(TestServer server, ushort gameServerId = 0)
    {
        IPEndPoint endPoint;
        await using (var connectClient = await ConnectToConnectServerAsync(server).ConfigureAwait(false))
        {
            await connectClient.Connection.SendConnectionInfoRequestAsync(gameServerId).ConfigureAwait(false);
            ConnectionInfo info = await connectClient.WaitForAsync(ConnectionInfo.Code, ConnectionInfo.SubCode).ConfigureAwait(false);
            endPoint = new IPEndPoint(IPAddress.Parse(info.IpAddress), info.Port);
        }

        var client = await ConnectAsync(server.ClientVersion, endPoint, server.ClientVersion.Encryption).ConfigureAwait(false);
        await client.WaitForAsync(GameServerEntered.Code, GameServerEntered.SubCode).ConfigureAwait(false);
        return client;
    }

    /// <summary>
    /// Connects to a game server and logs in.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="account">The name of the test account, which is also its password.</param>
    /// <param name="gameServerId">The identifier of the game server.</param>
    /// <returns>The client, which is ready to select a character.</returns>
    public static async Task<TestClient> LoginAsync(TestServer server, string account, ushort gameServerId = 0)
    {
        var client = await ConnectToGameServerAsync(server, gameServerId).ConfigureAwait(false);
        var result = await client.LoginAsync(account, account).ConfigureAwait(false);
        Assert.That(result, Is.EqualTo(LoginResponse.LoginResult.Okay), $"Login of {account}");
        return client;
    }

    /// <summary>
    /// Connects to a game server and logs in, after the previous connection of the account was closed.
    /// The server needs a moment to save and to log off the account, during which it refuses the login.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <param name="account">The name of the test account, which is also its password.</param>
    /// <param name="gameServerId">The identifier of the game server.</param>
    /// <returns>The client, which is ready to select a character.</returns>
    public static async Task<TestClient> LoginAgainAsync(TestServer server, string account, ushort gameServerId = 0)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (true)
        {
            var client = await ConnectToGameServerAsync(server, gameServerId).ConfigureAwait(false);
            var result = await client.LoginAsync(account, account).ConfigureAwait(false);
            if (result == LoginResponse.LoginResult.Okay)
            {
                return client;
            }

            await client.DisposeAsync().ConfigureAwait(false);
            Assert.That(result, Is.EqualTo(LoginResponse.LoginResult.AccountAlreadyConnected), $"Repeated login of {account}");
            Assert.That(timeout.IsCancellationRequested, Is.False, $"The server didn't log off {account} in time.");
            await Task.Delay(50).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sends the credentials.
    /// </summary>
    /// <param name="account">The login name.</param>
    /// <param name="password">The password.</param>
    /// <returns>The answer of the server.</returns>
    public async Task<LoginResponse.LoginResult> LoginAsync(string account, string password)
    {
        await this._version.LoginAsync(this.Connection, Encrypt(account, LoginNameLength), Encrypt(password, this._version.PasswordLength)).ConfigureAwait(false);
        LoginResponse response = await this.WaitForAsync(LoginResponse.Code, LoginResponse.SubCode).ConfigureAwait(false);
        return response.Success;
    }

    /// <summary>
    /// Requests the characters of the account. The server sends them only once after the login or after the player left the game.
    /// </summary>
    /// <returns>The names of the characters, ordered by their slots.</returns>
    public async Task<IReadOnlyList<string>> GetCharacterNamesAsync()
    {
        await this.Connection.SendRequestCharacterListAsync(0).ConfigureAwait(false);
        return this._version.GetCharacterNames(await this.WaitForAsync(CharacterList.Code, CharacterList.SubCode).ConfigureAwait(false));
    }

    /// <summary>
    /// Enters the game world. Afterwards, the character is on the map and can be found by other players.
    /// </summary>
    /// <param name="characterName">The name of the character.</param>
    /// <returns>The state of the character.</returns>
    public async Task<TestCharacterState> EnterGameAsync(string characterName)
    {
        await this.GetCharacterNamesAsync().ConfigureAwait(false);
        await this.Connection.SendSelectCharacterAsync(characterName).ConfigureAwait(false);
        var state = this._version.GetCharacterState(await this.WaitForAsync(CharacterInformation.Code, CharacterInformation.SubCode).ConfigureAwait(false));

        // The server sends the data of the character before others can find it by its name.
        await this.WaitUntilHandledAsync().ConfigureAwait(false);

        // The server moves a character which enters on a blocked field, so that the client loads the map twice.
        Assert.That(this.HasReceivedPacket(MapChanged.Code), Is.False, $"{characterName} was moved right after entering the game.");
        return state;
    }

    /// <summary>
    /// Waits until the server handled everything this client sent before. It handles the packets of a connection one
    /// after another, so the answer to another request tells that. All client versions can send a message to an unknown character.
    /// </summary>
    public async Task WaitUntilHandledAsync()
    {
        var receiver = $"?{++this._lastUnknownReceiver}?";
        await this.Connection.SendWhisperMessageAsync(receiver, "Hello?").ConfigureAwait(false);
        await this.WaitForAsync(ServerMessage.Code, null, packet => ((ServerMessage)packet).Message.Contains(receiver)).ConfigureAwait(false);
    }

    /// <summary>
    /// Waits until the character of another player appears.
    /// </summary>
    /// <param name="characterName">The name of the character.</param>
    /// <returns>The identifier of the character on the map.</returns>
    public async Task<ushort> WaitForCharacterAsync(string characterName)
    {
        // The highest bit only tells that the character just appeared.
        const int idMask = 0x7FFF;
        var packet = await this.WaitForAsync(AddCharactersToScopeRef.Code, null, packet => this._version.GetAppearedCharacters(packet).Any(character => character.Name == characterName)).ConfigureAwait(false);
        return (ushort)(this._version.GetAppearedCharacters(packet).First(character => character.Name == characterName).Id & idMask);
    }

    /// <summary>
    /// Waits until an NPC appears.
    /// </summary>
    /// <param name="number">The number of the NPC.</param>
    /// <returns>The identifier of the NPC on the map.</returns>
    public async Task<ushort> WaitForNpcAsync(ushort number)
    {
        AddNpcsToScope npcs = await this.WaitForAsync(AddNpcsToScope.Code, null, packet => GetNpcs(packet).Any(npc => npc.TypeNumber == number)).ConfigureAwait(false);
        return (ushort)(GetNpcs(npcs).First(npc => npc.TypeNumber == number).Id & 0x7FFF);

        static IEnumerable<AddNpcsToScope.NpcData> GetNpcs(AddNpcsToScope packet) => Enumerable.Range(0, packet.NpcCount).Select(i => packet[i]);
    }

    /// <summary>
    /// Takes the inventory which the server sent when the character entered the game.
    /// </summary>
    /// <returns>The slots of the inventory which contain an item.</returns>
    public async Task<IReadOnlyList<byte>> GetInventorySlotsAsync()
    {
        CharacterInventory inventory = await this.WaitForAsync(CharacterInventory.Code, CharacterInventory.SubCode).ConfigureAwait(false);
        const int storedItemLength = 13;
        return Enumerable.Range(0, inventory.ItemCount).Select(i => inventory[i, storedItemLength].ItemSlot).ToList();
    }

    /// <summary>
    /// Waits until a packet was received, and takes it. Packets which don't match are kept, so that the order in which
    /// a test waits for different packets doesn't matter.
    /// </summary>
    /// <param name="code">The code of the packet.</param>
    /// <param name="subCode">The sub code of the packet, if it has one.</param>
    /// <param name="predicate">An additional condition.</param>
    /// <returns>The packet.</returns>
    public async Task<Memory<byte>> WaitForAsync(byte code, byte? subCode = null, Func<Memory<byte>, bool>? predicate = null)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (true)
        {
            Task packetReceived;
            lock (this._lock)
            {
                var index = this._receivedPackets.FindIndex(packet => IsMatch(packet, code, subCode) && predicate?.Invoke(packet) is not false);
                if (index >= 0)
                {
                    var result = this._receivedPackets[index];
                    this._receivedPackets.RemoveAt(index);
                    return result;
                }

                packetReceived = this._packetReceived.Task;
            }

            try
            {
                var completed = await Task.WhenAny(packetReceived, this._disconnected.Task).WaitAsync(timeout.Token).ConfigureAwait(false);
                if (completed == this._disconnected.Task && !packetReceived.IsCompleted)
                {
                    throw new AssertionException($"The server disconnected, before it sent {Describe(code, subCode)}. {this.DescribeReceivedPackets()}");
                }
            }
            catch (OperationCanceledException)
            {
                throw new AssertionException($"The server didn't send {Describe(code, subCode)} in time. {this.DescribeReceivedPackets()}");
            }
        }
    }

    /// <summary>
    /// Determines whether a packet was received which wasn't taken yet.
    /// </summary>
    /// <param name="code">The code of the packet.</param>
    /// <param name="subCode">The sub code of the packet, if it has one.</param>
    /// <param name="predicate">An additional condition.</param>
    /// <returns><c>true</c>, if there is one.</returns>
    public bool HasReceivedPacket(byte code, byte? subCode = null, Func<Memory<byte>, bool>? predicate = null)
    {
        lock (this._lock)
        {
            return this._receivedPackets.Exists(packet => IsMatch(packet, code, subCode) && predicate?.Invoke(packet) is not false);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await this._connection.DisconnectAsync().ConfigureAwait(false);
        this._connection.Dispose();
    }

    private static async Task<TestClient> ConnectAsync(TestClientVersion version, IPEndPoint endPoint, INetworkEncryptionFactoryPlugIn? encryption)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(endPoint).WaitAsync(Timeout).ConfigureAwait(false);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        var socketConnection = SocketConnection.Create(socket);
        return new TestClient(version, new Connection(
            socketConnection,
            encryption?.CreateDecryptor(socketConnection.Input, DataDirection.ServerToClient),
            encryption?.CreateEncryptor(socketConnection.Output, DataDirection.ClientToServer),
            NullLogger<Connection>.Instance));
    }

    private static byte[] Encrypt(string credential, int length)
    {
        var buffer = new byte[length];
        Encoding.ASCII.GetBytes(credential, buffer);
        new Xor3Encryptor(0).Encrypt(buffer);
        return buffer;
    }

    private static bool IsMatch(byte[] packet, byte code, byte? subCode)
    {
        var codeIndex = GetCodeIndex(packet);
        return packet[codeIndex] == code
               && (subCode is null || (packet.Length > codeIndex + 1 && packet[codeIndex + 1] == subCode));
    }

    private static int GetCodeIndex(byte[] packet) => packet[0] is 0xC1 or 0xC3 ? 2 : 3;

    private static string Describe(byte code, byte? subCode) => subCode is null ? $"a packet {code:X2}" : $"a packet {code:X2} {subCode:X2}";

    private static string DescribePacket(byte[] packet)
    {
        var codeIndex = GetCodeIndex(packet);
        var codes = Convert.ToHexString(packet.AsSpan(codeIndex..Math.Min(packet.Length, codeIndex + 2)));

        // The text often tells why the server didn't do what the test expected, e.g. that a character wasn't found.
        return IsMatch(packet, ServerMessage.Code, null) ? $"{codes} \"{((ServerMessage)packet.AsMemory()).Message}\"" : codes;
    }

    private string DescribeReceivedPackets()
    {
        lock (this._lock)
        {
            return "Other received packets: " + string.Join(", ", this._receivedPackets.Select(DescribePacket));
        }
    }

    private async ValueTask OnPacketReceivedAsync(ReadOnlySequence<byte> packet)
    {
        var data = packet.ToArray();
        if (IsMatch(data, MapChanged.Code, MapChanged.SubCode))
        {
            // The real client confirms every map change after it loaded the map. Until then, its character isn't on the map.
            await this.Connection.SendClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        }

        TaskCompletionSource packetReceived;
        lock (this._lock)
        {
            if (IsMatch(data, MapChanged.Code, MapChanged.SubCode))
            {
                // The objects around the previous place are gone, and get other identifiers when they appear again.
                this._receivedPackets.RemoveAll(p => IsMatch(p, AddCharactersToScopeRef.Code, null) || IsMatch(p, AddNpcsToScope.Code, null));
            }

            this._receivedPackets.Add(data);
            packetReceived = this._packetReceived;
            this._packetReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        packetReceived.SetResult();
    }

    private ValueTask OnDisconnectedAsync()
    {
        this._disconnected.TrySetResult();
        return ValueTask.CompletedTask;
    }
}
