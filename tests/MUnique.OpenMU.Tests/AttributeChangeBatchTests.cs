// <copyright file="AttributeChangeBatchTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests for deferring the attribute change notifications of an <see cref="ItemAwareAttributeSystem"/>.
/// </summary>
[TestFixture]
public class AttributeChangeBatchTests
{
    /// <summary>
    /// Tests that the changes are collected instead of raised, and that they are available when the
    /// batch ends.
    /// </summary>
    [Test]
    public async Task ChangesAreReturnedWhenTheBatchEndsAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;
        var raised = new List<AttributeDefinition>();
        attributes.AttributeValueChanged += (_, attribute) => raised.Add(attribute.Definition);

        var batch = attributes.DeferNotifications();
        try
        {
            attributes[Stats.CurrentHealth] = 90;
            attributes[Stats.CurrentMana] = 10;

            Assert.Multiple(() =>
            {
                Assert.That(raised, Is.Empty, "No notification is raised while the deferral is active.");
                Assert.That(batch.Changes, Is.Empty, "The changes are final only after the batch ended.");
            });
        }
        finally
        {
            batch.Dispose();
        }

        Assert.Multiple(() =>
        {
            Assert.That(batch.Changes.Select(a => a.Definition), Is.EqualTo(new[] { Stats.CurrentHealth, Stats.CurrentMana }));
            Assert.That(batch.Changes[0].Value, Is.EqualTo(90));
            Assert.That(raised, Is.Empty, "The batch collects; publishing the changes is the caller's job.");
        });

        attributes[Stats.CurrentHealth] = 80;
        Assert.That(raised, Is.EqualTo(new[] { Stats.CurrentHealth }), "Changes are raised again after the deferral ended.");
    }

    /// <summary>
    /// Tests that an attribute which changed several times is reported once, at the position of its
    /// first change, and with its latest value.
    /// </summary>
    [Test]
    public async Task RepeatedChangesOfOneAttributeAreReportedOnceAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;

        var batch = attributes.DeferNotifications();
        try
        {
            attributes[Stats.CurrentHealth] = 90;
            attributes[Stats.CurrentMana] = 10;
            attributes[Stats.CurrentHealth] = 70;
        }
        finally
        {
            batch.Dispose();
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                batch.Changes.Select(a => a.Definition),
                Is.EqualTo(new[] { Stats.CurrentHealth, Stats.CurrentMana }),
                "The attribute keeps the position of its first change.");
            Assert.That(batch.Changes[0].Value, Is.EqualTo(70), "It carries the latest value.");
        });
    }

    /// <summary>
    /// Tests that a second deferral is rejected while one is active, and that a new one can start
    /// after the previous one ended.
    /// </summary>
    [Test]
    public async Task OnlyOneDeferralIsActiveAtATimeAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;

        var first = attributes.DeferNotifications();
        Assert.Throws<InvalidOperationException>(() => attributes.DeferNotifications());
        first.Dispose();

        var second = attributes.DeferNotifications();
        try
        {
            attributes[Stats.CurrentHealth] = 80;
        }
        finally
        {
            second.Dispose();
        }

        Assert.That(second.Changes.Single().Value, Is.EqualTo(80));
    }

    /// <summary>
    /// Tests that a batch still ends when its attribute system got disposed, e.g. because the player
    /// left the game while a hit was in flight.
    /// </summary>
    [Test]
    public async Task BatchEndsWhenItsAttributeSystemIsDisposedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;
        var batch = attributes.DeferNotifications();
        attributes[Stats.CurrentHealth] = 90;

        await player.DisposeAsync().ConfigureAwait(false);
        batch.Dispose();

        Assert.That(batch.Changes.Single().Definition, Is.EqualTo(Stats.CurrentHealth));
    }
}
