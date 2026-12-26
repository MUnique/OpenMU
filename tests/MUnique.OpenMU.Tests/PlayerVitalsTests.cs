// <copyright file="PlayerVitalsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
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
    /// Simultaneous hits split their damage between shield and health exactly: every hit takes its
    /// shield part, and only the part which the shield can't absorb reaches the health of that hit.
    /// </summary>
    [Test]
    public async Task SimultaneousShieldHitsAreAppliedExactlyAsync()
    {
        const int initialShield = 100;
        const int hitCount = 120;
        const uint damagePerPart = 1;

        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 10_000;
        player.Attributes[Stats.CurrentShield] = initialShield;

        await Task.WhenAll(
            Enumerable.Range(0, hitCount)
                .Select(_ => Task.Run(() => player.Vitals.TakeHit(new HitInfo(damagePerPart, damagePerPart, DamageAttributes.Undefined), 0, false))))
            .ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.Attributes[Stats.CurrentShield], Is.Zero, "The hits have to consume the shield exactly.");

            // The first 100 hits are absorbed by the shield, but each of them still deals its one point
            // of health damage. The last 20 hits find no shield, so their shield part falls through to
            // the health as well: 100 * 1 + 20 * (1 + 1).
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(10_000 - 140));
        });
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

        var hits = Enumerable.Range(0, SimultaneousChanges).Select(_ => Task.Run(() => player.Vitals.TakeHit(OneHealthDamage, 0, false)));
        var heals = Enumerable.Range(0, SimultaneousChanges).Select(_ => Task.Run(() => player.Vitals.Restore(Stats.CurrentHealth, 1)));
        await Task.WhenAll(hits.Cast<Task>().Concat(heals)).ConfigureAwait(false);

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

        var (firstCommit, _) = player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);
        var (secondCommit, _) = player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);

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
            Assert.That(player.Vitals.TakeHit(OneHealthDamage, 0, false).Commit.IsRejected, Is.False);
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
    /// A recovery at the maximum changes nothing and reports no change, so that a regeneration tick
    /// of a full player doesn't take the lock and allocate a change batch.
    /// </summary>
    [Test]
    public async Task RestoreAtMaximumChangesNothingAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;
        attributes[Stats.CurrentHealth] = attributes[Stats.MaximumHealth];

        var changes = player.Vitals.Restore(Stats.CurrentHealth, 10);

        Assert.Multiple(() =>
        {
            Assert.That(changes, Is.Empty);
            Assert.That(attributes[Stats.CurrentHealth], Is.EqualTo(attributes[Stats.MaximumHealth]));
        });
    }

    /// <summary>
    /// A health toll which takes the last health is lethal.
    /// </summary>
    [Test]
    public async Task LethalHealthTollIsReportedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 3;

        var (commit, _) = player.Vitals.TakeHealthToll(3);

        Assert.Multiple(() =>
        {
            Assert.That(commit.IsLethal, Is.True);
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.Zero);
        });
    }

    /// <summary>
    /// Concurrent <see cref="Player.AttackByAsync"/> calls from multiple attackers do not collide on
    /// attribute notification deferral and apply all damage to health.
    /// </summary>
    [Test]
    public async Task ConcurrentAttacksDoNotCollideOnDeferralAsync()
    {
        const int attackerCount = 8;
        const int rounds = 20;

        await using var target = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        target.GameContext.Configuration.Maps.Single().BattleZone = new BattleZoneDefinition();
        target.IsAlive = true;
        target.Attributes!.AddElement(new SimpleElement(10_000, AggregateType.AddRaw), Stats.MaximumHealth);
        target.Attributes[Stats.CurrentHealth] = target.Attributes[Stats.MaximumHealth];
        target.Attributes[Stats.CurrentShield] = 0;

        var attackers = new Player[attackerCount];
        for (var i = 0; i < attackerCount; i++)
        {
            var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
            attacker.Attributes!.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.AttackRatePvp);
            attacker.Attributes.AddElement(new SimpleElement(50, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
            attacker.Attributes.AddElement(new SimpleElement(50, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);
            attackers[i] = attacker;
        }

        try
        {
            var initialHealth = target.Attributes[Stats.CurrentHealth];
            long totalDamage = 0;

            for (var round = 0; round < rounds; round++)
            {
                using var barrier = new Barrier(attackerCount);
                var hits = await Task.WhenAll(
                    attackers.Select(attacker => Task.Run(async () =>
                    {
                        barrier.SignalAndWait();
                        return await target.AttackByAsync(attacker, null, false).ConfigureAwait(false);
                    }))).ConfigureAwait(false);

                totalDamage += hits.Sum(hit => hit?.HealthDamage ?? 0);
            }

            Assert.Multiple(() =>
            {
                Assert.That(totalDamage, Is.GreaterThan(0), "The test must apply hits, otherwise it can't prove anything about their collision.");
                Assert.That(target.Attributes[Stats.CurrentHealth], Is.EqualTo(initialHealth - totalDamage));
            });
        }
        finally
        {
            foreach (var attacker in attackers)
            {
                await attacker.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// A hit which loses the race for the death is not reported as a hit, so that its caller applies
    /// no effect to the target anymore.
    /// </summary>
    [Test]
    public async Task RejectedHitIsNotReportedAsHitAsync()
    {
        await using var target = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        target.GameContext.Configuration.Maps.Single().BattleZone = new BattleZoneDefinition();
        target.IsAlive = true;
        target.Attributes![Stats.CurrentHealth] = 10;
        target.Attributes[Stats.CurrentShield] = 0;

        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        attacker.Attributes!.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.AttackRatePvp);
        attacker.Attributes.AddElement(new SimpleElement(50, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
        attacker.Attributes.AddElement(new SimpleElement(50, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);

        try
        {
            // The death is owned already, but its handling did not clear IsAlive yet - which is the
            // window in which a concurrent hit still reaches the vitals.
            var (lethalCommit, _) = target.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);
            Assert.That(lethalCommit.IsLethal, Is.True);

            var rejectedHit = await target.AttackByAsync(attacker, null, false).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(target.IsAlive, Is.True, "The test needs the window before the death handling clears IsAlive.");
                Assert.That(rejectedHit, Is.Null, "A rejected hit must not be reported as a hit.");
                Assert.That(target.Attributes[Stats.CurrentHealth], Is.Zero);
            });
        }
        finally
        {
            await attacker.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Simultaneous lethal hits record their death only once: <see cref="Player.LastDeath"/> names the
    /// attacker whose hit owned the death.
    /// </summary>
    [Test]
    public async Task ConcurrentLethalHitsRecordTheWinningAttackerAsync()
    {
        const int attackerCount = 8;

        var target = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        target.GameContext.Configuration.Maps.Single().BattleZone = new BattleZoneDefinition();
        target.IsAlive = true;
        target.Attributes![Stats.CurrentHealth] = 10;
        target.Attributes[Stats.CurrentShield] = 0;

        var attackers = new Player[attackerCount];
        for (var i = 0; i < attackerCount; i++)
        {
            var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
            attacker.Attributes!.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.AttackRatePvp);
            attacker.Attributes.AddElement(new SimpleElement(50, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
            attacker.Attributes.AddElement(new SimpleElement(50, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);
            attackers[i] = attacker;
        }

        try
        {
            using var barrier = new Barrier(attackerCount);
            var results = await Task.WhenAll(
                attackers.Select(attacker => Task.Run(async () =>
                {
                    barrier.SignalAndWait();
                    return (Attacker: attacker, Hit: await target.AttackByAsync(attacker, null, false).ConfigureAwait(false));
                }))).ConfigureAwait(false);

            var winners = results.Where(result => result.Hit is not null).ToList();
            Assert.That(winners, Has.Count.EqualTo(1), "Only the hit which owns the death may be reported as a hit.");

            Assert.Multiple(() =>
            {
                Assert.That(target.LastDeath, Is.Not.Null);
                Assert.That(target.LastDeath!.KillerId, Is.EqualTo(winners[0].Attacker.Id), "The death has to name the attacker of the lethal hit.");
                Assert.That(target.Attributes[Stats.CurrentHealth], Is.Zero);
            });
        }
        finally
        {
            foreach (var attacker in attackers)
            {
                await attacker.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Entering the game starts shield and mana at their maximum and limits the restored health by
    /// its maximum.
    /// </summary>
    [Test]
    public async Task ResetForEnterGameSetsCurrentValuesAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;
        attributes[Stats.CurrentShield] = 0;
        attributes[Stats.CurrentMana] = 0;
        attributes[Stats.CurrentHealth] = attributes[Stats.MaximumHealth] + 50;

        player.Vitals.ResetForEnterGame();

        Assert.Multiple(() =>
        {
            Assert.That(attributes[Stats.CurrentShield], Is.EqualTo(attributes[Stats.MaximumShield]));
            Assert.That(attributes[Stats.CurrentMana], Is.EqualTo(attributes[Stats.MaximumMana]));
            Assert.That(attributes[Stats.CurrentHealth], Is.EqualTo(attributes[Stats.MaximumHealth]));
        });
    }

    /// <summary>
    /// Mutators on <see cref="PlayerVitals"/> defer attribute notifications until after the lock is
    /// released and return the changed attributes to the caller.
    /// </summary>
    [Test]
    public async Task MutatorsDeferNotificationsAndReturnChangesAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;
        attributes[Stats.CurrentHealth] = 100;
        attributes[Stats.CurrentShield] = 0;

        var raisedSynchronously = new List<AttributeDefinition>();
        attributes.AttributeValueChanged += (_, attribute) => raisedSynchronously.Add(attribute.Definition);

        var (_, hitChanges) = player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);
        var restoreChanges = player.Vitals.Restore(Stats.CurrentHealth, 5);
        var (_, tollChanges) = player.Vitals.TakeHealthToll(5);
        var (killCommit, killChanges) = player.Vitals.Kill();
        var reviveChanges = player.Vitals.Revive();

        Assert.Multiple(() =>
        {
            Assert.That(raisedSynchronously, Is.Empty, "No synchronous AttributeValueChanged event should fire inside the vitals lock.");
            Assert.That(hitChanges.Select(a => a.Definition), Contains.Item(Stats.CurrentHealth));
            Assert.That(restoreChanges.Select(a => a.Definition), Is.EqualTo(new[] { Stats.CurrentHealth }));
            Assert.That(tollChanges.Select(a => a.Definition), Is.EqualTo(new[] { Stats.CurrentHealth }));
            Assert.That(killCommit.IsLethal, Is.True);
            Assert.That(killChanges.Select(a => a.Definition), Is.EqualTo(new[] { Stats.CurrentHealth }));
            Assert.That(reviveChanges.Select(a => a.Definition), Contains.Item(Stats.CurrentHealth));
        });
    }

    /// <summary>
    /// A second kill is rejected, so a death is handled only once.
    /// </summary>
    [Test]
    public async Task SecondKillIsRejectedAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 10;

        var (firstCommit, _) = player.Vitals.Kill();
        var (secondCommit, _) = player.Vitals.Kill();

        Assert.Multiple(() =>
        {
            Assert.That(firstCommit.IsLethal, Is.True);
            Assert.That(firstCommit.IsRejected, Is.False);
            Assert.That(secondCommit.IsRejected, Is.True);
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.Zero);
        });
    }

    /// <summary>
    /// Scaling health is not lethal: it can't take a living player below one point, because that
    /// range is reserved for a lethal commit.
    /// </summary>
    [Test]
    public async Task ScaleKeepsLivingHealthAtLeastOneAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 1;
        player.Attributes[Stats.CurrentShield] = 0;

        player.Vitals.Scale(Stats.CurrentHealth, 0.8f);

        Assert.Multiple(() =>
        {
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(1));
            Assert.That(player.Vitals.TakeHit(OneHealthDamage, 0, false).Commit.IsRejected, Is.False);
        });
    }

    /// <summary>
    /// A scaling effect doesn't change a corpse, because its life is already over.
    /// </summary>
    [Test]
    public async Task ScaleOnDeadPlayerChangesNothingAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 10;
        player.Attributes[Stats.CurrentShield] = 0;
        player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);

        Assert.Multiple(() =>
        {
            Assert.That(player.Vitals.Scale(Stats.CurrentHealth, 0.8f), Is.Empty);
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.Zero);
        });
    }

    /// <summary>
    /// Setting the values to their maximums after death doesn't revive the vitals: the death stays
    /// owned, so hits are still rejected and heals are still ignored until <see cref="PlayerVitals.Revive"/>.
    /// </summary>
    [Test]
    public async Task HealAfterSetToMaximumsWhileDeadIsIgnoredAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 10;
        player.Attributes[Stats.CurrentShield] = 0;
        player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);

        player.Vitals.SetToMaximums();
        var changes = player.Vitals.Restore(Stats.CurrentHealth, 10);

        Assert.Multiple(() =>
        {
            Assert.That(changes, Is.Empty);
            Assert.That(player.Vitals.IsDeathOwned, Is.True);
            Assert.That(player.Vitals.TakeHit(OneHealthDamage, 0, false).Commit.IsRejected, Is.True);
        });
    }

    /// <summary>
    /// A delayed continuation can outlive the character leaving the game. Then the vitals are no
    /// longer available, and <see cref="Player.TryGetVitals"/> tells that without throwing.
    /// </summary>
    [Test]
    public async Task VitalsAreNotAvailableAfterReleaseAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);

        await player.DisposeAsync().ConfigureAwait(false);

        Assert.That(player.TryGetVitals(out _), Is.False);
    }

    /// <summary>
    /// A second instant kill must not take the already owned death again.
    /// </summary>
    [Test]
    public async Task SecondInstantKillIsRejectedAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 10;
        player.Attributes[Stats.CurrentShield] = 0;

        await player.KillInstantlyAsync().ConfigureAwait(false);
        await player.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.Zero);
            Assert.That(player.Vitals.IsDeathOwned, Is.True);
        });
    }

    /// <summary>
    /// A health toll which takes the last health owns the death like a hit does.
    /// </summary>
    [Test]
    public async Task HealthTollCanOwnTheDeathAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 5;

        await player.ApplyHealthTollAsync(10).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.Vitals.IsDeathOwned, Is.True);
            Assert.That(player.IsAlive, Is.False);
        });
    }

    /// <summary>
    /// A mana toll is paid even after the mana was fully recovered by the same hit, so that the
    /// recovery never overwrites the toll.
    /// </summary>
    [Test]
    public async Task ManaTollIsAppliedAfterFullRecoveryAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = 5;
        var maximumMana = player.Attributes[Stats.MaximumMana];

        player.Vitals.ApplyManaAfterHit(20, fullyRecover: true);

        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(Math.Max(0, maximumMana - 20)));
    }

    /// <summary>
    /// A conditional revive starts the next life only while the current one is still alive; a lethal
    /// hit which already owns the life is not erased.
    /// </summary>
    [Test]
    public async Task TryReviveIfNotDeathOwnedDoesNotEraseALethalHitAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attributes = player.Attributes!;
        attributes[Stats.CurrentHealth] = 10;
        attributes[Stats.CurrentShield] = 0;

        var revived = player.Vitals.TryReviveIfNotDeathOwned(out var reviveChanges);
        Assert.Multiple(() =>
        {
            Assert.That(revived, Is.True);
            Assert.That(reviveChanges, Is.Not.Empty);
            Assert.That(attributes[Stats.CurrentHealth], Is.EqualTo(attributes[Stats.MaximumHealth]));
        });

        attributes[Stats.CurrentHealth] = 10;
        player.Vitals.TakeHit(new HitInfo(10, 0, DamageAttributes.Undefined), 0, false);
        var revivedAfterHit = player.Vitals.TryReviveIfNotDeathOwned(out var changesAfterHit);

        Assert.Multiple(() =>
        {
            Assert.That(revivedAfterHit, Is.False);
            Assert.That(changesAfterHit, Is.Empty);
            Assert.That(attributes[Stats.CurrentHealth], Is.Zero);
            Assert.That(player.Vitals.IsDeathOwned, Is.True);
        });
    }

    private static HitInfo OneHealthDamage => new(1, 0, DamageAttributes.Undefined);
}
