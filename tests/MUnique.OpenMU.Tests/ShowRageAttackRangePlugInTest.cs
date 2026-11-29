// <copyright file="ShowRageAttackRangePlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameServer.RemoteView.World;
using MUnique.OpenMU.Network.Packets.ServerToClient;

/// <summary>
/// Tests the <see cref="ShowRageAttackRangePlugIn"/> with the real packet serialization.
/// </summary>
[TestFixture]
internal class ShowRageAttackRangePlugInTest
{
    /// <summary>
    /// Tests that more targets than the packet holds are cut to its five targets instead of failing the packet.
    /// </summary>
    [Test]
    public async Task MoreThanFiveTargetsAreCutToFiveAsync()
    {
        var (player, output) = CastleSiegeRemoteViewTestHelper.CreatePlayer();
        var targets = Enumerable.Range(1, 6).Select(id => Mock.Of<IIdentifiable>(t => t.Id == (ushort)(100 + id))).ToList();

        await new ShowRageAttackRangePlugIn(player).ShowRageAttackRangeAsync(263, targets).ConfigureAwait(false);

        var data = output.ToArray();
        Assert.That(data, Has.Length.EqualTo(RageAttackRangeResponse.Length));
        var packet = new RageAttackRangeResponse(data);
        Assert.That(packet.SkillId, Is.EqualTo(263));
        Assert.That(Enumerable.Range(0, 5).Select(i => packet[i].TargetId), Is.EqualTo(new ushort[] { 101, 102, 103, 104, 105 }));
    }
}
