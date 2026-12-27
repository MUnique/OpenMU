// <copyright file="DamageConfigurationTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that the damage calculation uses the values of the <see cref="GameConfiguration"/>.
/// </summary>
[TestFixture]
public class DamageConfigurationTest
{
    private const int BaseDamage = 100_000;

    private const int MonsterDamage = 1000;

    /// <summary>
    /// Tests that the default values are the ones of the original game.
    /// </summary>
    [Test]
    public void DefaultValues()
    {
        var configuration = new GameConfiguration();

        Assert.That(configuration.ExcellentDamageMultiplier, Is.EqualTo(1.2));
        Assert.That(configuration.OverrateDamageMultiplier, Is.EqualTo(0.3));
        Assert.That(configuration.MinimumDamageLevelDivisor, Is.EqualTo(10));
        Assert.That(configuration.MinimumHitChance, Is.EqualTo(0.03));
        Assert.That(new DuelConfiguration().ClassicPvpDamageMultiplier, Is.EqualTo(0.6));
    }

    /// <summary>
    /// Tests the damage of excellent hits.
    /// </summary>
    /// <param name="multiplier">The configured multiplier.</param>
    [TestCase(1.2)]
    [TestCase(3.0)]
    public async Task ExcellentDamageAsync(double multiplier)
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        attacker.GameContext.Configuration.ExcellentDamageMultiplier = multiplier;
        attacker.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.ExcellentDamageChance);

        Assert.That(await GetDamageFactorAsync(attacker, target).ConfigureAwait(false), Is.EqualTo(multiplier).Within(0.01));
    }

    /// <summary>
    /// Tests the damage between duelists without shields.
    /// </summary>
    /// <param name="multiplier">The configured multiplier, or <c>null</c> if there is no duel configuration.</param>
    /// <param name="expectedMultiplier">The expected multiplier.</param>
    [TestCase(null, 0.6)]
    [TestCase(0.8, 0.8)]
    public async Task DuelDamageAsync(double? multiplier, double expectedMultiplier)
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        attacker.GameContext.Configuration.DuelConfiguration = multiplier is null ? null : new BasicModel.DuelConfiguration { ClassicPvpDamageMultiplier = multiplier.Value };
        target.Attributes!.AddElement(new SimpleElement(0, AggregateType.Multiplicate), Stats.MaximumShield);
        attacker.DuelRoom = target.DuelRoom = new DuelRoom(null, attacker, target) { State = DuelState.DuelStarted };

        Assert.That(await GetDamageFactorAsync(attacker, target).ConfigureAwait(false), Is.EqualTo(expectedMultiplier).Within(0.01));
    }

    /// <summary>
    /// Tests the chance and the damage of hits on a target with a higher defense rate.
    /// </summary>
    /// <param name="hitChance">The configured chance.</param>
    /// <param name="multiplier">The configured multiplier.</param>
    /// <param name="expectedFactor">The expected factor of the damage.</param>
    [TestCase(1, 0.3, 0.3)]
    [TestCase(1, 0.5, 0.5)]
    [TestCase(0, 0.5, 0)]
    public async Task OverratedTargetAsync(double hitChance, double multiplier, double expectedFactor)
    {
        var (attacker, _) = await CreatePlayersAsync().ConfigureAwait(false);
        var configuration = attacker.GameContext.Configuration;
        configuration.MinimumHitChance = hitChance;
        configuration.OverrateDamageMultiplier = multiplier;
        var target = CreateMonster(attacker.GameContext, new GameMap(new GameMapDefinition(), TimeSpan.FromMinutes(1), 8, configuration), 1_000_000);

        Assert.That(await GetDamageFactorAsync(attacker, target).ConfigureAwait(false), Is.EqualTo(expectedFactor).Within(0.01));
    }

    /// <summary>
    /// Tests the minimum damage, which depends on the level of the attacker.
    /// </summary>
    /// <param name="divisor">The configured divisor.</param>
    /// <param name="expectedDamage">The expected damage of an attacker with level 400.</param>
    [TestCase(10, 40)]
    [TestCase(4, 100)]
    [TestCase(0, 1)]
    public async Task MinimumDamageAsync(int divisor, int expectedDamage)
    {
        var (attacker, target) = await CreatePlayersAsync().ConfigureAwait(false);
        attacker.GameContext.Configuration.MinimumDamageLevelDivisor = divisor;
        attacker.Attributes!.AddElement(new SimpleElement(400, AggregateType.AddRaw), Stats.TotalLevel);
        target.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.DefenseDecrement);
        target.Attributes.AddElement(new SimpleElement(10 * BaseDamage, AggregateType.AddRaw), Stats.DefensePvp);

        var hitInfo = await attacker.CalculateDamageAsync(target, null, false).ConfigureAwait(false);

        Assert.That(hitInfo.HealthDamage + hitInfo.ShieldDamage, Is.EqualTo(expectedDamage));
    }

    /// <summary>
    /// Tests that the configured values are also used, when no player is involved.
    /// </summary>
    /// <param name="hitChance">The configured chance.</param>
    /// <param name="multiplier">The configured multiplier.</param>
    /// <param name="expectedDamage">The expected damage.</param>
    [TestCase(1, 0.5, 500)]
    [TestCase(0, 0.5, 0)]
    public async Task MonsterAttacksMonsterAsync(double hitChance, double multiplier, int expectedDamage)
    {
        var gameContext = (await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false)).GameContext;
        gameContext.Configuration.MinimumHitChance = hitChance;
        gameContext.Configuration.OverrateDamageMultiplier = multiplier;
        var map = (await gameContext.GetMapAsync(0).ConfigureAwait(false))!;

        var hitInfo = await CreateMonster(gameContext, map, 0).CalculateDamageAsync(CreateMonster(gameContext, map, 1_000_000), null, false).ConfigureAwait(false);

        Assert.That(hitInfo.HealthDamage, Is.EqualTo(expectedDamage));
    }

    private static async ValueTask<(Player Attacker, Player Target)> CreatePlayersAsync()
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);
        attacker.Attributes!.AddElement(new SimpleElement(1_000_000, AggregateType.AddRaw), Stats.AttackRatePvp);
        attacker.Attributes.AddElement(new SimpleElement(BaseDamage, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
        attacker.Attributes.AddElement(new SimpleElement(BaseDamage, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);
        return (attacker, target);
    }

    private static async ValueTask<double> GetDamageFactorAsync(Player attacker, IAttackable target)
    {
        var hitInfo = await attacker.CalculateDamageAsync(target, null, false).ConfigureAwait(false);
        return (double)(hitInfo.HealthDamage + hitInfo.ShieldDamage) / BaseDamage;
    }

    private static Monster CreateMonster(IGameContext gameContext, GameMap map, int defenseRate)
    {
        var definition = new BasicModel.MonsterDefinition { ObjectKind = NpcObjectKind.Monster };
        void AddAttribute(AttributeDefinition attribute, float value) => definition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = attribute, Value = value });
        AddAttribute(Stats.MaximumHealth, 1000);
        AddAttribute(Stats.DefenseRatePvm, defenseRate);
        AddAttribute(Stats.AttackRatePvm, 1);
        AddAttribute(Stats.MinimumPhysBaseDmg, MonsterDamage);
        AddAttribute(Stats.MaximumPhysBaseDmg, MonsterDamage);
        return new Monster(new MonsterSpawnArea { Quantity = 1 }, definition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool);
    }
}
