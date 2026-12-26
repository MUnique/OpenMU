// <copyright file="DuelRoomSpectatorTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the spectators of a <see cref="DuelRoom"/>.
/// </summary>
[TestFixture]
public class DuelRoomSpectatorTests
{
    /// <summary>
    /// A spectator joins a room and leaves it again: its duel room is set while it watches, so it can leave the
    /// stands, and another spectator stays in the room without an exception being thrown.
    /// </summary>
    [Test]
    public async Task SpectatorJoinsAndLeavesRoomAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = requester.GameContext;
        var opponent = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var otherSpectator = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var spectator = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        Mock.Get(gameContext.Configuration).Setup(c => c.MagicEffects).Returns(new List<MagicEffectDefinition>());

        var spectatorsGate = new BasicModel.ExitGate
        {
            Map = gameContext.Configuration.Maps.First(),
            X1 = 100,
            Y1 = 70,
            X2 = 100,
            Y2 = 70,
        };
        var duelRoom = new DuelRoom(new BasicModel.DuelArea { Index = 0, SpectatorsGate = spectatorsGate }, requester, opponent);

        Assert.That(await duelRoom.TryAddSpectatorAsync(otherSpectator).ConfigureAwait(false), Is.True);
        Assert.That(await duelRoom.TryAddSpectatorAsync(spectator).ConfigureAwait(false), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(spectator.DuelRoom, Is.SameAs(duelRoom), "The spectator needs its duel room to be able to leave the stands.");
            Assert.That(duelRoom.Spectators, Has.Count.EqualTo(2));
        });

        await duelRoom.RemoveSpectatorAsync(spectator).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(duelRoom.Spectators, Does.Not.Contain(spectator));
            Assert.That(duelRoom.Spectators, Does.Contain(otherSpectator));
            Assert.That(spectator.DuelRoom, Is.Null);
        });
    }
}
