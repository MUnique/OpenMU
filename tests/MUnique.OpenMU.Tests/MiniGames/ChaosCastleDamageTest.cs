// <copyright file="ChaosCastleDamageTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.MiniGames;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MiniGames;

/// <summary>
/// Tests the damage between players in the Chaos Castle.
/// </summary>
[TestFixture]
public class ChaosCastleDamageTest
{
    private const int DamageBonus = 100_000;

    /// <summary>
    /// Tests that the damage is halved in the Chaos Castle, and halved again if the target has no shield.
    /// </summary>
    /// <param name="isInChaosCastle">If set to <c>true</c>, the attacker plays in the Chaos Castle.</param>
    /// <param name="maximumShield">The maximum shield of the target.</param>
    /// <param name="expectedFactor">The expected factor of the damage.</param>
    [TestCase(false, 0, 1.0)]
    [TestCase(false, 100, 1.0)]
    [TestCase(true, 0, 0.25)]
    [TestCase(true, 100, 0.5)]
    public async Task DamageBetweenPlayersAsync(bool isInChaosCastle, int maximumShield, double expectedFactor)
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);
        await using var game = CreateGame(attacker.GameContext);
        attacker.CurrentMiniGame = isInChaosCastle ? game : null;
        attacker.Attributes!.AddElement(new SimpleElement(100, AggregateType.AddRaw), Stats.AttackRatePvp);
        attacker.Attributes.AddElement(new SimpleElement(DamageBonus, AggregateType.AddRaw), Stats.FinalDamageBonus);
        target.Attributes!.AddElement(new SimpleElement(0, AggregateType.Multiplicate), Stats.MaximumShield);
        target.Attributes.AddElement(new SimpleElement(maximumShield, AggregateType.AddFinal), Stats.MaximumShield);
        Assert.That(target.Attributes[Stats.MaximumShield], Is.EqualTo(maximumShield));

        var hitInfo = await attacker.CalculateDamageAsync(target, null, false).ConfigureAwait(false);

        // The base damage is random, but it's very small compared to the bonus.
        Assert.That((double)(hitInfo.HealthDamage + hitInfo.ShieldDamage) / DamageBonus, Is.EqualTo(expectedFactor).Within(0.01));
    }

    private static ChaosCastleContext CreateGame(IGameContext gameContext)
    {
        var definitionMock = new Mock<MiniGameDefinition>();
        definitionMock.SetupGet(d => d.Rewards).Returns(new List<MiniGameReward>());
        definitionMock.SetupGet(d => d.SpawnWaves).Returns(new List<MiniGameSpawnWave>());
        definitionMock.SetupGet(d => d.ChangeEvents).Returns(new List<MiniGameChangeEvent>());
        definitionMock.SetupGet(d => d.Entrance).Returns(new ExitGate { Map = gameContext.Configuration.Maps.First(m => m.Number == 0) });
        var definition = definitionMock.Object;
        definition.Type = MiniGameType.ChaosCastle;
        definition.EnterDuration = TimeSpan.FromMinutes(1);
        definition.GameDuration = TimeSpan.FromMinutes(5);
        definition.ExitDuration = TimeSpan.FromMinutes(1);

        var mapInitializerMock = new Mock<IMapInitializer>();
        mapInitializerMock.Setup(m => m.CreateGameMap(It.IsAny<GameMapDefinition>()))
            .Returns<GameMapDefinition>(map => new GameMap(map, TimeSpan.FromMinutes(1), 16));
        return new ChaosCastleContext(new MiniGameMapKey(0, 0, string.Empty), definition, gameContext, mapInitializerMock.Object);
    }
}
