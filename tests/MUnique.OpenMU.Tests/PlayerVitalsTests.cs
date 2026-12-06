// <copyright file="PlayerVitalsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests the atomic commit of the current values of a player.
/// </summary>
[TestFixture]
public class PlayerVitalsTests
{
    private const int SimultaneousChanges = 32;

    /// <summary>
    /// Simultaneous hits all reduce the health, instead of overwriting each other.
    /// </summary>
    [Test]
    public async Task SimultaneousHitsAreAllAppliedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentShield] = 0;

        await Task.WhenAll(
            Enumerable.Range(0, 64).Select(_ => Task.Run(() => player.Vitals.TakeHit(OneHealthDamage, 0, false)))).ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(36));
    }

    /// <summary>
    /// A heal which lands while hits are applied is kept, instead of being overwritten by them.
    /// </summary>
    [Test]
    public async Task HealDuringHitsIsKeptAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 50;
        player.Attributes[Stats.CurrentShield] = 0;
        Assert.That(player.Attributes[Stats.MaximumHealth], Is.GreaterThan(50 + SimultaneousChanges));

        await Task.WhenAll(
            Enumerable.Range(0, SimultaneousChanges).Select(_ => Task.Run(() => player.Vitals.TakeHit(OneHealthDamage, 0, false)))
                .Concat(Enumerable.Range(0, SimultaneousChanges).Select(_ => Task.Run(() => player.Vitals.Restore(Stats.CurrentHealth, 1))))).ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(50));
    }

    /// <summary>
    /// Only the first lethal commit takes the life, every later one is rejected.
    /// </summary>
    [Test]
    public async Task SecondLethalCommitIsRejectedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 10;
        player.Attributes[Stats.CurrentShield] = 0;

        var firstCommit = player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);
        var secondCommit = player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);

        Assert.Multiple(() =>
        {
            Assert.That(firstCommit.IsLethal, Is.True);
            Assert.That(firstCommit.IsRejected, Is.False);
            Assert.That(secondCommit.IsRejected, Is.True);
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.Zero);
        });
    }

    /// <summary>
    /// A heal between death and respawn is ignored; the revival starts the next life with full values.
    /// </summary>
    [Test]
    public async Task HealAfterDeathIsIgnoredUntilReviveAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 10;
        player.Attributes[Stats.CurrentShield] = 0;

        player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);
        player.Vitals.Restore(Stats.CurrentHealth, 50);

        Assert.That(player.Attributes[Stats.CurrentHealth], Is.Zero);

        player.Vitals.Revive();

        Assert.Multiple(() =>
        {
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(player.Attributes[Stats.MaximumHealth]));
            Assert.That(player.Vitals.TakeHit(OneHealthDamage, 0, false).IsRejected, Is.False);
        });
    }

    /// <summary>
    /// A heal doesn't exceed the maximum of the attribute.
    /// </summary>
    [Test]
    public async Task HealIsLimitedByMaximumAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var maximum = player.Attributes![Stats.MaximumHealth];
        player.Attributes[Stats.CurrentHealth] = maximum - 10;

        player.Vitals.Restore(Stats.CurrentHealth, maximum);

        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(maximum));
    }

    /// <summary>
    /// A health toll which takes the last health is lethal.
    /// </summary>
    [Test]
    public async Task LethalHealthTollIsReportedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 3;

        var commit = player.Vitals.TakeHealthToll(3);

        Assert.Multiple(() =>
        {
            Assert.That(commit.IsLethal, Is.True);
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.Zero);
        });
    }

    private static HitInfo OneHealthDamage => new(1, 0, DamageAttributes.Undefined);
}
