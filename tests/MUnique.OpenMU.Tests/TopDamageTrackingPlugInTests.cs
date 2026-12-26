// <copyright file="TopDamageTrackingPlugInTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;
using MonsterSpawnArea = MUnique.OpenMU.Persistence.BasicModel.MonsterSpawnArea;

/// <summary>
/// Tests the <see cref="TopDamageTrackingPlugIn"/>.
/// </summary>
[TestFixture]
public class TopDamageTrackingPlugInTests
{
    private const short TrackedNumber = 42;

    /// <summary>
    /// Tests that the hits on a configured monster are tracked from its first hit on, and forgotten when it dies.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ConfiguredMonsterIsTrackedUntilItDiesAsync()
    {
        var (plugIn, monster, a, b) = await CreateSetupAsync(TrackedNumber).ConfigureAwait(false);

        await plugIn.AttackableGotHitAsync(monster, a, new HitInfo(300, 0, default)).ConfigureAwait(false);
        await plugIn.AttackableGotHitAsync(monster, b, new HitInfo(200, 0, default)).ConfigureAwait(false);
        await plugIn.AttackableGotHitAsync(monster, b, new HitInfo(50, 0, default)).ConfigureAwait(false);
        Assert.That(plugIn.Tracker.GetTopDamagePlayer(monster), Is.SameAs(a));
        Assert.That(plugIn.Tracker.GetDamage(monster, b), Is.EqualTo(250));

        await plugIn.AttackableGotKilledAsync(monster, b).ConfigureAwait(false);
        Assert.That(plugIn.Tracker.GetTopDamagePlayer(monster), Is.Null);
        Assert.That(plugIn.Tracker.GetDamage(monster, a), Is.Zero);
    }

    /// <summary>
    /// Tests that the hits on a monster which isn't configured aren't tracked.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task OtherMonsterIsNotTrackedAsync()
    {
        var (plugIn, monster, a, _) = await CreateSetupAsync(TrackedNumber + 1).ConfigureAwait(false);

        await plugIn.AttackableGotHitAsync(monster, a, new HitInfo(300, 0, default)).ConfigureAwait(false);

        Assert.That(plugIn.Tracker.GetDamage(monster, a), Is.Zero);
    }

    private static async ValueTask<(TopDamageTrackingPlugIn PlugIn, Monster Monster, Player A, Player B)> CreateSetupAsync(short monsterNumber)
    {
        var a = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = a.GameContext;
        var map = a.CurrentMap!;
        var b = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        b.SetCurrentMapSilently(map);
        b.Position = a.Position;

        var definition = new MonsterDefinition { Id = Guid.NewGuid(), Number = monsterNumber, ObjectKind = NpcObjectKind.Monster };
        definition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 10_000 });
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = definition,
            GameMap = map.Definition,
            X1 = a.Position.X,
            X2 = a.Position.X,
            Y1 = a.Position.Y,
            Y2 = a.Position.Y,
            Quantity = 1,
        };
        var monster = new Monster(spawnArea, definition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool);
        monster.Initialize();

        var plugIn = new TopDamageTrackingPlugIn
        {
            Configuration = new TopDamageTrackingPlugInConfiguration { MonsterNumbers = [TrackedNumber] },
        };
        return (plugIn, monster, a, b);
    }
}
