// <copyright file="TestClientVersion.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;

/// <summary>
/// The differences between the game clients which the <see cref="TestClient"/> can play like.
/// </summary>
internal sealed class TestClientVersion
{
    /// <summary>
    /// The english client of season 6 episode 3.
    /// </summary>
    public static readonly TestClientVersion Season6 = new()
    {
        DataVersion = "season6",
        Encryption = new Season6Episode3NetworkEncryptionFactoryPlugIn(),
        PasswordLength = 20,
        LoginAsync = (connection, name, password) => connection.SendLoginLongPasswordAsync(name, password, (uint)Environment.TickCount, "10404"u8.ToArray(), "k1Pk2jcET48mxL3b"u8.ToArray()),
        GetCharacterNames = packet => ReadNames(((CharacterList)packet).CharacterCount, i => (((CharacterList)packet)[i].SlotIndex, ((CharacterList)packet)[i].Name)),
        GetCharacterState = packet => ReadState(packet),
        GetAppearedCharacters = packet => ReadAppearedCharacters(packet),
    };

    /// <summary>
    /// The client of version 0.75.
    /// </summary>
    public static readonly TestClientVersion Version075 = new()
    {
        DataVersion = "0.75",
        Encryption = new Version075NetworkEncryptionFactoryPlugIn(),
        PasswordLength = 10,
        LoginAsync = (connection, name, password) => connection.SendLogin075Async(name, password, (uint)Environment.TickCount, "075"u8.ToArray(), "sudv(*40ds7lkN2n"u8.ToArray()),
        GetCharacterNames = packet => ReadNames(((CharacterList075)packet).CharacterCount, i => (((CharacterList075)packet)[i].SlotIndex, ((CharacterList075)packet)[i].Name)),
        GetCharacterState = ReadState075,
        GetAppearedCharacters = packet =>
        {
            AddCharactersToScope075 characters = packet;
            return Enumerable.Range(0, characters.CharacterCount).Select(i => (characters[i].Id, characters[i].Name)).ToList();
        },
    };

    /// <summary>
    /// The client of version 0.95d.
    /// </summary>
    public static readonly TestClientVersion Version095d = new()
    {
        DataVersion = "0.95d",
        Encryption = new PreSeason6NetworkEncryptionFactoryPlugIn(),
        PasswordLength = 10,
        LoginAsync = (connection, name, password) => connection.SendLoginShortPasswordAsync(name, password, (uint)Environment.TickCount, "09504"u8.ToArray(), "4zYGWgYggf9ZENHc"u8.ToArray()),
        GetCharacterNames = ReadNames095,
        GetCharacterState = ReadState075,
        GetAppearedCharacters = ReadAppearedCharacters095,
    };

    /// <summary>
    /// The korean client of version 0.97k.
    /// </summary>
    public static readonly TestClientVersion Version097k = new()
    {
        DataVersion = "0.97k",
        Encryption = new PreSeason6NetworkEncryptionFactoryPlugIn(),
        PasswordLength = 10,
        LoginAsync = (connection, name, password) => connection.SendLoginShortPasswordAsync(name, password, (uint)Environment.TickCount, "09711"u8.ToArray(), "TbYehR2hFUPBKgZj"u8.ToArray()),
        GetCharacterNames = ReadNames095,
        GetCharacterState = packet =>
        {
            CharacterInformation097 information = packet;
            return new(information.MapId, information.X, information.Y, information.Strength, information.Money);
        },
        GetAppearedCharacters = ReadAppearedCharacters095,
    };

    /// <summary>
    /// Gets the key of the data with which the server supports this client.
    /// </summary>
    public required string DataVersion { get; init; }

    /// <summary>
    /// Gets the encryption of the connection to the game server.
    /// </summary>
    public required INetworkEncryptionFactoryPlugIn Encryption { get; init; }

    /// <summary>
    /// Gets the length of the password in the login packet.
    /// </summary>
    public required int PasswordLength { get; init; }

    /// <summary>
    /// Gets the function which sends the login packet with the encrypted name and password.
    /// </summary>
    public required Func<IConnection, byte[], byte[], ValueTask> LoginAsync { get; init; }

    /// <summary>
    /// Gets the function which reads the names of the character list, ordered by their slots.
    /// </summary>
    public required Func<Memory<byte>, IReadOnlyList<string>> GetCharacterNames { get; init; }

    /// <summary>
    /// Gets the function which reads the state of the character which entered the game.
    /// </summary>
    public required Func<Memory<byte>, TestCharacterState> GetCharacterState { get; init; }

    /// <summary>
    /// Gets the function which reads the characters which came into view.
    /// </summary>
    public required Func<Memory<byte>, IReadOnlyList<(ushort Id, string Name)>> GetAppearedCharacters { get; init; }

    /// <inheritdoc />
    public override string ToString() => this.DataVersion;

    private static List<string> ReadNames(int count, Func<int, (byte Slot, string Name)> getCharacter)
        => Enumerable.Range(0, count).Select(getCharacter).OrderBy(character => character.Slot).Select(character => character.Name).ToList();

    private static List<string> ReadNames095(Memory<byte> packet)
        => ReadNames(((CharacterList095)packet).CharacterCount, i => (((CharacterList095)packet)[i].SlotIndex, ((CharacterList095)packet)[i].Name));

    private static TestCharacterState ReadState(CharacterInformation information)
        => new(information.MapId, information.X, information.Y, information.Strength, information.Money);

    private static TestCharacterState ReadState075(Memory<byte> packet)
    {
        CharacterInformation075 information = packet;
        return new(information.MapId, information.X, information.Y, information.Strength, information.Money);
    }

    private static List<(ushort Id, string Name)> ReadAppearedCharacters(Memory<byte> packet)
    {
        AddCharactersToScopeRef characters = packet.Span;
        Assert.That(characters.CharacterCount, Is.EqualTo(1), "The server sends every character in its own packet.");
        return [(characters[0].Id, characters[0].Name)];
    }

    private static List<(ushort Id, string Name)> ReadAppearedCharacters095(Memory<byte> packet)
    {
        AddCharactersToScope095 characters = packet;
        return Enumerable.Range(0, characters.CharacterCount).Select(i => (characters[i].Id, characters[i].Name)).ToList();
    }
}
