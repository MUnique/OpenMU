// <copyright file="CombatBenchmarks.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Benchmarks;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Benchmarks.Helpers;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;

/// <summary>
/// Benchmarks the hit path of a player attacking a monster, including the
/// <see cref="IAttackerHitTargetPlugIn"/> point which phase 5 of the player refactoring introduced.
/// </summary>
/// <remarks>
/// The plugins of the point are registered, because the point is what the benchmark is about.
/// The other plugin points of a hit have no plugins registered, so both sides of the comparison
/// skip them. No weapon is equipped and the mace mastery chance is zero, so the wear and stun
/// plugins stop at their guards; the hit toll is zero and stops before the vitals.
/// </remarks>
[MemoryDiagnoser]
[ThreadingDiagnoser]
[InvocationCount(100)]
public class CombatBenchmarks
{
    private Player _attacker = null!;
    private Monster _monster = null!;

    /// <summary>
    /// Sets up the attacker, the target and the plugins of the attacker-side hit point.
    /// </summary>
    [GlobalSetup]
    public async Task Setup()
    {
        _attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await _attacker.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        _attacker.IsAlive = true;

        _attacker.Attributes!.AddElement(new SimpleElement(100, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
        _attacker.Attributes.AddElement(new SimpleElement(120, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);
        _attacker.Attributes.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.AttackRatePvm);

        var gameContext = _attacker.GameContext;
        var plugInManager = gameContext.PlugInManager;
        plugInManager.RegisterPlugInAtPlugInPoint<IAttackerHitTargetPlugIn>(new AttackerHitTollPlugIn());
        plugInManager.RegisterPlugInAtPlugInPoint<IAttackerHitTargetPlugIn>(new WeaponDurabilityPlugIn());
        plugInManager.RegisterPlugInAtPlugInPoint<IAttackerHitTargetPlugIn>(new MaceMasteryStunPlugIn());

        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The benchmark map is missing.");
        _attacker.SetCurrentMapSilently(map);
        _monster = CreateMonster(map, gameContext);

        var hitInfo = await this.HitMonsterAsync().ConfigureAwait(false);
        if (hitInfo is not { HealthDamage: > 0 })
        {
            throw new InvalidOperationException($"The benchmark hit was rejected: {hitInfo}");
        }
    }

    /// <summary>
    /// Benchmarks the hit of the player on the monster.
    /// </summary>
    /// <returns>The hit information of the hit.</returns>
    [Benchmark]
    public ValueTask<HitInfo?> PlayerHitsMonsterAsync() => this.HitMonsterAsync();

    private ValueTask<HitInfo?> HitMonsterAsync() => _monster.AttackByAsync(_attacker, null, false);

    private static Monster CreateMonster(GameMap map, IGameContext gameContext)
    {
        var monsterDefinition = new MonsterDefinition
        {
            ObjectKind = NpcObjectKind.Monster,
        };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.Level, Value = 50 });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.DefensePvm, Value = 0 });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.DefenseRatePvm, Value = 0 });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 1_000_000_000 });

        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map.Definition,
            X1 = 100,
            Y1 = 100,
            X2 = 100,
            Y2 = 100,
            Quantity = 1,
        };

        var monster = new Monster(
            spawnArea,
            monsterDefinition,
            map,
            NullDropGenerator.Instance,
            new Mock<INpcIntelligence>().Object,
            gameContext.PlugInManager,
            gameContext.PathFinderPool);
        monster.Initialize();

        return monster;
    }
}
