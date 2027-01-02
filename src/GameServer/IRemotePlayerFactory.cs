// <copyright file="IRemotePlayerFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.PlugIns;

/// <summary>
/// A factory which creates the players for the accepted connections of a <see cref="IGameServerListener"/>.
/// It decouples the game server from the protocol of the game client.
/// </summary>
public interface IRemotePlayerFactory
{
    /// <summary>
    /// Creates the player for the connection. The player handles the received packets and
    /// disconnects itself when the connection gets disconnected.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <param name="connection">The accepted connection.</param>
    /// <param name="clientVersion">The expected client version of the connected player.</param>
    /// <param name="expectedClientSerial">The expected serial of the client; empty, if none is configured.</param>
    /// <returns>The created player.</returns>
    Player CreatePlayer(IGameServerContext gameContext, IConnection connection, ClientVersion clientVersion, ReadOnlyMemory<byte> expectedClientSerial);
}
