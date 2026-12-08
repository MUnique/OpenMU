// <copyright file="RavenCommandManagerTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.Pet;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for <see cref="RavenCommandManager"/>.
/// </summary>
[TestFixture]
public class RavenCommandManagerTest
{
    /// <summary>
    /// Tests that a Dark Raven without durability stays idle, whatever it is commanded to do.
    /// </summary>
    /// <param name="command">The requested behaviour.</param>
    [TestCase(PetBehaviour.AttackRandom)]
    [TestCase(PetBehaviour.AttackWithOwner)]
    public async ValueTask RavenWithoutDurabilityStaysIdleAsync(PetBehaviour command)
    {
        var owner = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var raven = CreateRaven(0);
        using var manager = new RavenCommandManager(owner, raven);

        await manager.SetBehaviourAsync(command, null).ConfigureAwait(false);

        var view = Mock.Get(owner.ViewPlugIns.GetPlugIn<IPetBehaviourChangedViewPlugIn>()!);
        view.Verify(v => v.PetBehaviourChangedAsync(raven, PetBehaviour.Idle, null), Times.Once);
        view.Verify(v => v.PetBehaviourChangedAsync(raven, command, null), Times.Never);
    }

    /// <summary>
    /// Tests that a Dark Raven with durability takes the command.
    /// </summary>
    /// <param name="command">The requested behaviour.</param>
    [TestCase(PetBehaviour.AttackRandom)]
    [TestCase(PetBehaviour.AttackWithOwner)]
    public async ValueTask RavenWithDurabilityTakesTheCommandAsync(PetBehaviour command)
    {
        var owner = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var raven = CreateRaven(1);
        using var manager = new RavenCommandManager(owner, raven);

        await manager.SetBehaviourAsync(command, null).ConfigureAwait(false);

        var view = Mock.Get(owner.ViewPlugIns.GetPlugIn<IPetBehaviourChangedViewPlugIn>()!);
        view.Verify(v => v.PetBehaviourChangedAsync(raven, command, null), Times.Once);
    }

    private static BasicModel.Item CreateRaven(double durability)
    {
        return new BasicModel.Item
        {
            Definition = new BasicModel.ItemDefinition(),
            Durability = durability,
        };
    }
}
