// <copyright file="ChatCommandListViewPlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Text;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using CharacterStatus = MUnique.OpenMU.DataModel.Entities.CharacterStatus;

/// <summary>
/// Tests for sending the available chat commands to the client.
/// </summary>
[TestFixture]
public class ChatCommandListViewPlugInTest
{
    /// <summary>
    /// Tests that a description which is longer than the description field doesn't break the packet.
    /// </summary>
    [Test]
    public async Task LongDescriptionIsShortenedToFitThePacketAsync()
    {
        var (player, output) = PlayerTestHelper.CreateRemotePlayer();
        var view = new ChatCommandListViewPlugIn(player);
        var command = new ChatCommandInfo(
            "/test",
            "Test",
            new string('d', 300),
            CharacterStatus.GameMaster,
            "/test",
            []);

        await view.ShowChatCommandListAsync([command]).ConfigureAwait(false);

        var packet = new AvailableChatCommandRef(output.ToArray());
        Assert.That(Encoding.UTF8.GetByteCount(packet.Description), Is.EqualTo(256));
        Assert.That(packet.Description, Is.EqualTo(new string('d', 256)));
    }

    /// <summary>
    /// Tests that all textual fields of a command are shortened to the sizes of their packet fields.
    /// </summary>
    [Test]
    public async Task AllTextFieldsAreShortenedToFitThePacketAsync()
    {
        var (player, output) = PlayerTestHelper.CreateRemotePlayer();
        var view = new ChatCommandListViewPlugIn(player);
        var parameter = new ChatCommandParameterInfo(
            new string('p', 40),
            new string('s', 30),
            "String",
            true,
            [new string('v', 60)],
            ValueReferenceGroupWith: new string('g', 40));
        var command = new ChatCommandInfo(
            "/" + new string('c', 40),
            new string('n', 60),
            new string('d', 300),
            CharacterStatus.GameMaster,
            "usage",
            [parameter]);

        await view.ShowChatCommandListAsync([command]).ConfigureAwait(false);

        var packet = new AvailableChatCommandRef(output.ToArray());
        Assert.That(packet.Command, Is.EqualTo("/" + new string('c', 31)));
        Assert.That(packet.Name, Is.EqualTo(new string('n', 48)));
        Assert.That(packet.Description, Is.EqualTo(new string('d', 256)));
        Assert.That(packet[0].Name, Is.EqualTo(new string('p', 32)));
        Assert.That(packet[0].ShortName, Is.EqualTo(new string('s', 20)));
        Assert.That(packet[0].ValidValues, Is.EqualTo(new string('v', 48)));
        Assert.That(packet[0].ValueReferenceGroupWith, Is.EqualTo(new string('g', 32)));
    }

    /// <summary>
    /// Tests that shortening keeps whole characters instead of splitting a multi-byte character or surrogate pair.
    /// </summary>
    [Test]
    public void FitIntoFieldKeepsWholeCharacters()
    {
        var thirtyOne = new string('a', 31);

        Assert.That(ChatCommandListViewPlugIn.FitIntoField("Lorencia", 32), Is.EqualTo("Lorencia"));
        Assert.That(ChatCommandListViewPlugIn.FitIntoField(new string('a', 32), 32), Is.EqualTo(new string('a', 32)));
        Assert.That(ChatCommandListViewPlugIn.FitIntoField(thirtyOne + "é", 32), Is.EqualTo(thirtyOne), "'é' takes two bytes, which don't fit anymore");
        Assert.That(ChatCommandListViewPlugIn.FitIntoField(new string('洛', 11), 32), Is.EqualTo(new string('洛', 10)), "each takes three bytes");
        Assert.That(ChatCommandListViewPlugIn.FitIntoField("😀😀", 5), Is.EqualTo("😀"), "a surrogate pair must not be split");
    }
}
