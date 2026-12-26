// <copyright file="TeleportIntoViewTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests that a player which teleports by skill is visible for the players at its destination.
/// </summary>
[TestFixture]
public class TeleportIntoViewTest
{
    /// <summary>
    /// The teleporting player starts in or out of the view of the observer and teleports next to it.
    /// It must be observed afterwards, also after it walked on into other buckets.
    /// </summary>
    /// <param name="startY">The start coordinate of the teleporting player.</param>
    [TestCase((byte)104, TestName = "Teleport_from_inside_the_view")]
    [TestCase((byte)120, TestName = "Teleport_from_outside_the_view")]
    public async ValueTask IsObservedAfterTeleportAsync(byte startY)
    {
        var observer = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        observer.GameContext.Configuration.InfoRange = 12;
        var map = observer.CurrentMap!;
        await map.RemoveAsync(observer).ConfigureAwait(false);

        observer = await PlayerTestHelper.CreatePlayerAsync(observer.GameContext).ConfigureAwait(false);
        var wizard = await PlayerTestHelper.CreatePlayerAsync(observer.GameContext).ConfigureAwait(false);
        observer.IsAlive = true;
        wizard.IsAlive = true;
        await observer.MoveAsync(new Point(100, 100)).ConfigureAwait(false);
        await wizard.MoveAsync(new Point(100, startY)).ConfigureAwait(false);
        Assert.That(wizard.Observers.Contains(observer), Is.EqualTo(startY == 104), "precondition");

        await wizard.TeleportAsync(new Point(100, 114), new Skill()).ConfigureAwait(false);
        Assert.That(wizard.Position, Is.EqualTo(new Point(100, 114)));
        Mock.Get(observer.ViewPlugIns.GetPlugIn<IObjectMovedPlugIn>()!).Verify(v => v.ObjectMovedAsync(wizard, MoveType.Teleport), Times.Once);
        var afterTeleport = wizard.Observers.Contains(observer);

        await wizard.MoveAsync(new Point(100, 98)).ConfigureAwait(false);
        var afterMovingOn = wizard.Observers.Contains(observer);

        Assert.That((afterTeleport, afterMovingOn), Is.EqualTo((true, true)));
    }
}
