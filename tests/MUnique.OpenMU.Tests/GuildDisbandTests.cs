// <copyright file="GuildDisbandTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.GameLogic.Views.Guild;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Tests what a game server does when a guild is disbanded.
/// </summary>
[TestFixture]
public class GuildDisbandTests
{
    /// <summary>
    /// The online members of the guild lose it immediately, but not the members of other guilds.
    /// </summary>
    [Test]
    public async ValueTask OnlineMembersLeaveTheGuildAsync()
    {
        await using var server = TestGameServers.Create(TestGameServers.CreateStartableConfiguration());
        var member = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var otherPlayer = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        member.GuildStatus = new GuildMemberStatus(1, GuildPosition.NormalMember);
        otherPlayer.GuildStatus = new GuildMemberStatus(2, GuildPosition.NormalMember);
        await server.Context.RegisterGuildMemberAsync(member).ConfigureAwait(false);
        await server.Context.RegisterGuildMemberAsync(otherPlayer).ConfigureAwait(false);

        await server.GuildDeletedAsync(1).ConfigureAwait(false);

        Assert.That(member.GuildStatus, Is.Null);
        Assert.That(otherPlayer.GuildStatus, Is.Not.Null);
        Mock.Get(member.ViewPlugIns.GetPlugIn<IGuildKickResultPlugIn>()!).Verify(p => p.GuildKickResultAsync(GuildKickSuccess.KickSucceeded), Times.Once);
        var remainingMembers = 0;
        await server.Context.ForEachGuildPlayerAsync(
            1,
            _ =>
            {
                remainingMembers++;
                return Task.CompletedTask;
            }).ConfigureAwait(false);
        Assert.That(remainingMembers, Is.Zero);
    }
}
