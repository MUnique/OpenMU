// <copyright file="RavenRangeAttackTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Reflection;
using System.Threading;
using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Pet;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the range attack of the <see cref="RavenCommandManager"/>.
/// </summary>
[TestFixture]
public class RavenRangeAttackTest
{
    /// <summary>
    /// Tests that the three hits of a range attack stop at a target which died, because hitting it would only wear down the raven.
    /// </summary>
    [Test]
    public async ValueTask RangeAttackDoesntHitADeadTargetAsync()
    {
        var owner = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var raven = new BasicModel.Item { Definition = new BasicModel.ItemDefinition(), Durability = 1 };
        using var manager = new RavenCommandManager(owner, raven);
        var isAlive = true;
        var target = new Mock<IAttackable>();
        target.Setup(t => t.IsAlive).Returns(() => isAlive);
        target.Setup(t => t.CurrentMap).Returns(owner.CurrentMap);
        target.Setup(t => t.AttackByAsync(It.IsAny<IAttacker>(), null, false, 1.0, null))
            .Callback(() => isAlive = false)
            .Returns(ValueTask.FromResult<HitInfo?>(null));

        var rangeAttack = typeof(RavenCommandManager).GetMethod("RangeAttackAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await ((ValueTask)rangeAttack.Invoke(manager, [target.Object, CancellationToken.None])!).ConfigureAwait(false);

        target.Verify(t => t.AttackByAsync(It.IsAny<IAttacker>(), null, false, 1.0, null), Times.Once);
    }
}
