// <copyright file="NpcHealthTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.Pathfinding;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;

/// <summary>
/// Tests that NPC damage is atomic and that exactly one hit owns the death.
/// </summary>
[TestFixture]
public class NpcHealthTests
{
    private static readonly Point SpawnPoint = new(100, 100);

    /// <summary>
    /// Tests that assigning or restoring health doesn't revive a dead NPC.
    /// </summary>
    [Test]
    public void AssignmentAndRestorationDoNotReviveADeadNpc()
    {
        var health = new NpcHealth();
        health.Initialize(10);
        Assert.That(health.ApplyDamage(10), Is.EqualTo(NpcHealth.DamageOutcome.Lethal));

        health.Assign(100);

        Assert.Multiple(() =>
        {
            Assert.That(health.IsAlive, Is.False);
            Assert.That(health.Value, Is.Zero);
            Assert.That(health.Restore(10, 100), Is.Zero);
        });
    }

    /// <summary>
    /// Tests that a fresh life may have zero health, which the next hit still kills.
    /// </summary>
    [Test]
    public void InitializeStartsAFreshLifeEvenWithoutHealth()
    {
        var health = new NpcHealth();
        Assert.That(health.IsAlive, Is.False, "An NPC is not alive before its first life is initialized.");

        health.Initialize(0);

        Assert.That(health.IsAlive, Is.True);
        Assert.That(health.ApplyDamage(0), Is.EqualTo(NpcHealth.DamageOutcome.Lethal));

        health.Initialize(5);

        Assert.Multiple(() =>
        {
            Assert.That(health.IsAlive, Is.True);
            Assert.That(health.Value, Is.EqualTo(5));
            Assert.That(health.ApplyDamage(5), Is.EqualTo(NpcHealth.DamageOutcome.Lethal), "A new life can die again.");
        });
    }

    /// <summary>
    /// Tests that restoration stops at the maximum.
    /// </summary>
    [Test]
    public void RestoreStopsAtTheMaximum()
    {
        var health = new NpcHealth();
        health.Initialize(4);

        Assert.Multiple(() =>
        {
            Assert.That(health.Restore(10, 6), Is.EqualTo(2));
            Assert.That(health.Value, Is.EqualTo(6));
            Assert.That(health.Restore(10, 6), Is.Zero);
        });
    }

    /// <summary>
    /// Tests that only one of several simultaneously lethal hits owns the death of an NPC.
    /// </summary>
    [Test]
    public async Task OnlyOneOfConcurrentlyLethalHitsOwnsTheDeathAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await using var npc = await CreateNpcAsync(gameContext, 10).ConfigureAwait(false);
        try
        {
            await ApplyConcurrentlyAsync(16, () => npc.ApplyDamageAsync(player, 10).AsTask()).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(npc.Deaths, Is.EqualTo(1));
                Assert.That(npc.IsAlive, Is.False);
                Assert.That(npc.Health, Is.Zero);
            });
        }
        finally
        {
            await player.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that simultaneous non-lethal hits are all applied.
    /// </summary>
    [Test]
    public async Task ConcurrentHitsAreNotLostAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await using var npc = await CreateNpcAsync(gameContext, 100).ConfigureAwait(false);
        try
        {
            await ApplyConcurrentlyAsync(64, () => npc.ApplyDamageAsync(player, 1).AsTask()).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(npc.Health, Is.EqualTo(36));
                Assert.That(npc.IsAlive, Is.True);
                Assert.That(npc.Deaths, Is.Zero);
            });
        }
        finally
        {
            await player.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async ValueTask<TestNpc> CreateNpcAsync(IGameContext gameContext, int health)
    {
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false)
                  ?? throw new InvalidOperationException("The test map is not available.");
        return new TestNpc(gameContext, map, health);
    }

    private static async Task ApplyConcurrentlyAsync(int count, Func<Task> hit)
    {
        using var start = new ManualResetEventSlim();
        var hits = Enumerable.Range(0, count)
            .Select(_ => Task.Run(() =>
            {
                start.Wait();
                return hit();
            }))
            .ToArray();

        start.Set();
        await Task.WhenAll(hits).ConfigureAwait(false);
    }

    private sealed class TestNpc : AttackableNpcBase
    {
        private int _deaths;

        public TestNpc(IGameContext gameContext, GameMap map, int health)
            : this(gameContext, map, CreateDefinition(health))
        {
        }

        private TestNpc(IGameContext gameContext, GameMap map, MonsterDefinition definition)
            : base(
                new MonsterSpawnArea
                {
                    MonsterDefinition = definition,
                    GameMap = map.Definition,
                    SpawnTrigger = SpawnTrigger.Automatic,
                    X1 = SpawnPoint.X,
                    Y1 = SpawnPoint.Y,
                    X2 = SpawnPoint.X,
                    Y2 = SpawnPoint.Y,
                    Quantity = 1,
                },
                definition,
                map,
                null,
                Mock.Of<IDropGenerator>(),
                gameContext.PlugInManager)
        {
            this.Initialize();
        }

        public int Deaths => this._deaths;

        public override ValueTask ApplyDamageAsync(IAttacker attacker, uint damage, DamageAttributes damageAttributes = DamageAttributes.Undefined)
        {
            return this.HitAsync(new HitInfo(damage, 0, damageAttributes), attacker, null);
        }

        protected override Player? GetHitNotificationTarget(IAttacker attacker) => null;

        protected override ValueTask OnDeathAsync(IAttacker attacker)
        {
            Interlocked.Increment(ref this._deaths);
            return ValueTask.CompletedTask;
        }

        private static MonsterDefinition CreateDefinition(int health)
        {
            // A unique id, because the attributes of monster definitions are cached by their id.
            var definition = new MonsterDefinition
            {
                Id = Guid.NewGuid(),
                ObjectKind = NpcObjectKind.Monster,
            };
            definition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = health });
            return definition;
        }
    }
}
