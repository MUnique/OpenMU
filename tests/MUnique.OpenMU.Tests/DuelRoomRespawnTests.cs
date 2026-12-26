// <copyright file="DuelRoomRespawnTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the round reset of a <see cref="DuelRoom"/>.
/// </summary>
[TestFixture]
public class DuelRoomRespawnTests
{
    /// <summary>
    /// Verifies that the surviving duelist is revived and placed back at its side of the duel area
    /// after the other duelist died.
    /// </summary>
    [Test]
    public async Task SurvivingDuelistIsRespawnedAtItsGateAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var opponent = await PlayerTestHelper.CreatePlayerAsync(requester.GameContext).ConfigureAwait(false);
        var map = requester.CurrentMap!.Definition;
        var opponentGate = new BasicModel.ExitGate
        {
            Map = map,
            X1 = 30,
            X2 = 30,
            Y1 = 40,
            Y2 = 40,
        };

        var duelRoom = new DuelRoom(
            new BasicModel.DuelArea
            {
                Index = 0,
                FirstPlayerGate = new BasicModel.ExitGate { Map = map, X1 = 10, Y1 = 10, X2 = 10, Y2 = 10 },
                SecondPlayerGate = opponentGate,
            },
            requester,
            opponent)
        {
            State = DuelState.DuelStarted,
        };

        requester.DuelRoom = duelRoom;
        opponent.DuelRoom = duelRoom;
        opponent.SelectedCharacter!.PositionX = 1;
        opponent.SelectedCharacter.PositionY = 1;
        opponent.Attributes![Stats.CurrentHealth] = 1;

        await duelRoom.RespawnSurvivingDuelistAsync(requester).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(opponent.IsAlive, Is.True);
            Assert.That(opponent.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
            Assert.That(opponent.SelectedCharacter.PositionX, Is.EqualTo(opponentGate.X1));
            Assert.That(opponent.SelectedCharacter.PositionY, Is.EqualTo(opponentGate.Y1));
            Assert.That(opponent.Attributes[Stats.CurrentHealth], Is.EqualTo(opponent.Attributes[Stats.MaximumHealth]));
        });
    }

    /// <summary>
    /// Verifies that a room which is not in a started duel leaves the other duelist untouched.
    /// </summary>
    [Test]
    public async Task SurvivingDuelistIsNotRespawnedBeforeDuelStartsAsync()
    {
        var requester = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var opponent = await PlayerTestHelper.CreatePlayerAsync(requester.GameContext).ConfigureAwait(false);
        var map = requester.CurrentMap!.Definition;
        var duelRoom = new DuelRoom(
            new BasicModel.DuelArea
            {
                Index = 0,
                FirstPlayerGate = new BasicModel.ExitGate { Map = map, X1 = 10, Y1 = 10, X2 = 10, Y2 = 10 },
                SecondPlayerGate = new BasicModel.ExitGate { Map = map, X1 = 30, Y1 = 40, X2 = 30, Y2 = 40 },
            },
            requester,
            opponent);

        requester.DuelRoom = duelRoom;
        opponent.DuelRoom = duelRoom;
        opponent.SelectedCharacter!.PositionX = 1;
        opponent.SelectedCharacter.PositionY = 1;
        opponent.Attributes![Stats.CurrentHealth] = 1;

        await duelRoom.RespawnSurvivingDuelistAsync(requester).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(opponent.SelectedCharacter.PositionX, Is.EqualTo(1));
            Assert.That(opponent.SelectedCharacter.PositionY, Is.EqualTo(1));
            Assert.That(opponent.Attributes[Stats.CurrentHealth], Is.EqualTo(1));
        });
    }
}
