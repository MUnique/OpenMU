// <copyright file="ExtendedBaseStatsRemoteViewTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.IO;
using System.IO.Pipelines;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.GameServer.RemoteView.Character;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using Nito.AsyncEx;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that the extended client (MuMain) gets base stats above 65535 with their full value. The character
/// information only has 16-bit fields for them, so it carries 65535 and the 32-bit base stats packet follows.
/// </summary>
[TestFixture]
public class ExtendedBaseStatsRemoteViewTests
{
    private const byte CharacterCode = 0xF3;
    private const byte CharacterInformationSubCode = 0x03;
    private const byte BaseStatsSubCode = 0x32;

    private static ClientVersion ExtendedClient { get; } = new(106, 3, ClientLanguage.Invariant);

    /// <summary>
    /// A base stat above 65535 is sent as 65535 in the character information instead of wrapping around,
    /// and with its full value in the base stats packet which follows it.
    /// </summary>
    [Test]
    public async ValueTask BaseStatAbove16BitFollowsWithItsFullValueAsync()
    {
        var (player, output) = await CreatePlayerInWorldAsync().ConfigureAwait(false);
        player.Attributes![Stats.BaseStrength] = 70000;
        player.Attributes[Stats.BaseEnergy] = 1234;

        var packets = await SendCharacterStatsAsync(player, output).ConfigureAwait(false);

        Assert.That(packets, Has.Count.EqualTo(2));
        CharacterInformationExtended information = packets[0].AsMemory();
        Assert.That(packets[0][3], Is.EqualTo(CharacterInformationSubCode));
        Assert.That(information.Strength, Is.EqualTo(ushort.MaxValue));
        Assert.That(information.Energy, Is.EqualTo(1234));

        Assert.That(packets[1][3], Is.EqualTo(BaseStatsSubCode));
        BaseStatsExtended baseStats = packets[1].AsMemory();
        Assert.That(baseStats.Strength, Is.EqualTo(70000));
        Assert.That(baseStats.Energy, Is.EqualTo(1234));
    }

    /// <summary>
    /// Base stats which fit into 16 bits only need the character information.
    /// </summary>
    [Test]
    public async ValueTask BaseStatsWithin16BitOnlySendTheCharacterInformationAsync()
    {
        var (player, output) = await CreatePlayerInWorldAsync().ConfigureAwait(false);
        player.Attributes![Stats.BaseStrength] = ushort.MaxValue;

        var packets = await SendCharacterStatsAsync(player, output).ConfigureAwait(false);

        Assert.That(packets, Has.Count.EqualTo(1));
        CharacterInformationExtended information = packets[0].AsMemory();
        Assert.That(information.Strength, Is.EqualTo(ushort.MaxValue));
    }

    private static async ValueTask<List<byte[]>> SendCharacterStatsAsync(RemotePlayer player, MemoryStream output)
    {
        output.SetLength(0);
        await player.InvokeViewPlugInAsync<IUpdateCharacterStatsPlugIn>(p => p.UpdateCharacterStatsAsync()).ConfigureAwait(false);
        return ReadPackets(output).Where(p => p[2] == CharacterCode).ToList();
    }

    private static async ValueTask<(RemotePlayer Player, MemoryStream Output)> CreatePlayerInWorldAsync()
    {
        var configuration = PlayerTestHelper.CreateGameConfiguration();

        // The character information carries the experience of the next level and the maximum attack speed.
        configuration.MaximumLevel = 400;
        Mock.Get(configuration).Setup(c => c.Attributes).Returns(new List<AttributeDefinition>());

        var plugInManager = new PlugInManager(null, NullLoggerFactory.Instance, null, null);
        plugInManager.RegisterPlugIn<IViewPlugIn, UpdateCharacterStatsExtendedPlugIn>();
        plugInManager.RegisterPlugIn<IViewPlugIn, UpdateCharacterBaseStatsExtendedPlugIn>();

        var mapInitializer = new MapInitializer(configuration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var gameServerContext = new GameServerContext(
            new BasicModel.GameServerDefinition
            {
                GameConfiguration = configuration,
                ServerConfiguration = new BasicModel.GameServerConfiguration(),
            },
            new Mock<IGuildServer>().Object,
            new Mock<IEventPublisher>().Object,
            new Mock<ILoginServer>().Object,
            new Mock<IFriendServer>().Object,
            new InMemoryPersistenceContextProvider(),
            mapInitializer,
            NullLoggerFactory.Instance,
            plugInManager,
            NullDropGenerator.Instance,
            new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameServerContext.PlugInManager;
        mapInitializer.PathFinderPool = gameServerContext.PathFinderPool;

        var character = PlayerTestHelper.CreateCharacter(gameServerContext);

        // The fruit points of the character information are looked up by the level, which starts at 1.
        character.Attributes.First(a => a.Definition == Stats.Level).Value = 1;

        var output = new MemoryStream();
        var connection = new Mock<IConnection>();
        connection.SetupGet(c => c.Connected).Returns(true);
        connection.SetupGet(c => c.Output).Returns(PipeWriter.Create(output, new StreamPipeWriterOptions(leaveOpen: true)));
        connection.SetupGet(c => c.OutputLock).Returns(new AsyncLock());
        var player = new RemotePlayer(gameServerContext, connection.Object, ExtendedClient);
        await PlayerTestHelper.EnterWorldAsync(player, character).ConfigureAwait(false);
        return (player, output);
    }

    private static List<byte[]> ReadPackets(MemoryStream output)
    {
        var data = output.ToArray();
        var packets = new List<byte[]>();
        var offset = 0;
        while (offset < data.Length)
        {
            var length = data.AsSpan(offset).GetPacketSize();
            if (length <= 0)
            {
                Assert.Fail($"No packet header at offset {offset}.");
            }

            packets.Add(data[offset..(offset + length)]);
            offset += length;
        }

        return packets;
    }
}
