// <copyright file="RemotePlayerFactoryTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;
using Moq;

/// <summary>
/// Tests for the <see cref="RemotePlayerFactory"/> and the <see cref="RemotePlayerConnectionInfo"/>.
/// </summary>
[TestFixture]
public class RemotePlayerFactoryTest
{
    private static readonly ClientVersion ExpectedVersion = new(6, 3, ClientLanguage.English);

    /// <summary>
    /// The created player gets the connection, the client version and the expected serial of the endpoint.
    /// </summary>
    [Test]
    public void PlayerGetsTheValuesOfTheEndpoint()
    {
        var connection = new Mock<IConnection>().Object;
        byte[] serial = [1, 2, 3];

        var player = CreatePlayer(connection, serial);

        Assert.That(player.ExpectedClientSerial.ToArray(), Is.EqualTo(serial));
        Assert.That(player, Is.InstanceOf<IRemoteClient>());
        var client = (IRemoteClient)player;
        Assert.That(client.Connection, Is.SameAs(connection));
        Assert.That(client.ClientVersion, Is.EqualTo(ExpectedVersion));
    }

    /// <summary>
    /// The client version may change with the login, so the connection info always shows the current one.
    /// </summary>
    [Test]
    public void ConnectionInfoShowsTheCurrentClientVersion()
    {
        var connection = new Mock<IConnection>().Object;
        var player = (RemotePlayer)CreatePlayer(connection, []);
        var info = new RemotePlayerConnectionInfo(player, connection, player, 1, "Test Server");
        var newVersion = new ClientVersion(106, 3, ClientLanguage.English);

        player.ClientVersion = newVersion;

        Assert.That(info.ClientVersion, Is.EqualTo(newVersion));
    }

    private static Player CreatePlayer(IConnection connection, byte[] serial)
    {
        var gameContext = new Mock<IGameServerContext>();
        gameContext.Setup(c => c.PersistenceContextProvider).Returns(new Mock<IPersistenceContextProvider>().Object);
        gameContext.Setup(c => c.Configuration).Returns(new GameConfiguration());
        gameContext.Setup(c => c.PlugInManager).Returns(new PlugInManager(null, new NullLoggerFactory(), null, null));
        gameContext.Setup(c => c.LoggerFactory).Returns(new NullLoggerFactory());
        return new RemotePlayerFactory().CreatePlayer(gameContext.Object, connection, ExpectedVersion, serial);
    }
}
