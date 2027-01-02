// <copyright file="IRemoteClient.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer;

using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.PlugIns;

/// <summary>
/// Interface for a player which plays through a network connection, so that its traffic can be observed.
/// </summary>
public interface IRemoteClient
{
    /// <summary>
    /// Gets the connection; <c>null</c>, if the player is disconnected.
    /// </summary>
    IConnection? Connection { get; }

    /// <summary>
    /// Gets the client version.
    /// </summary>
    ClientVersion ClientVersion { get; }
}
