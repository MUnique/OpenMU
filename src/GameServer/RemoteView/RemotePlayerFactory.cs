// <copyright file="RemotePlayerFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.PlugIns;

/// <summary>
/// The factory which creates a <see cref="RemotePlayer"/> for each connection.
/// </summary>
public class RemotePlayerFactory : IRemotePlayerFactory
{
    /// <inheritdoc />
    public Player CreatePlayer(IGameServerContext gameContext, IConnection connection, ClientVersion clientVersion, ReadOnlyMemory<byte> expectedClientSerial)
    {
        return new RemotePlayer(gameContext, connection, clientVersion)
        {
            ExpectedClientSerial = expectedClientSerial,
        };
    }
}
