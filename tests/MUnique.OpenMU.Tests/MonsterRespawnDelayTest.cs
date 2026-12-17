// <copyright file="MonsterRespawnDelayTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;

/// <summary>
/// Tests for the respawn delay of monsters, which can be overridden by their <see cref="MonsterSpawnArea"/>.
/// </summary>
[TestFixture]
public class MonsterRespawnDelayTest
{
    /// <summary>
    /// Tests that the respawn delay of the monster definition applies, when the spawn area doesn't override it.
    /// </summary>
    [Test]
    public async Task RespawnDelayOfDefinitionAppliesWithoutOverrideAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var monster = await CreateMonsterAsync(gameContext, TimeSpan.FromSeconds(10), null).ConfigureAwait(false);

        Assert.That(monster.RespawnDelay, Is.EqualTo(TimeSpan.FromSeconds(10)));
    }

    /// <summary>
    /// Tests that the respawn delay of the spawn area takes precedence over the one of the monster definition.
    /// </summary>
    [Test]
    public async Task RespawnDelayOfSpawnAreaTakesPrecedenceAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var monster = await CreateMonsterAsync(gameContext, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3)).ConfigureAwait(false);

        Assert.That(monster.RespawnDelay, Is.EqualTo(TimeSpan.FromSeconds(3)));
    }

    /// <summary>
    /// Tests that a killed monster respawns after the delay of its spawn area, and not after the much longer one of its definition.
    /// </summary>
    [Test]
    public async Task KilledMonsterRespawnsAfterTheDelayOfTheSpawnAreaAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var killer = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var monster = await CreateMonsterAsync(gameContext, TimeSpan.FromHours(1), TimeSpan.FromMilliseconds(100)).ConfigureAwait(false);

        await monster.ApplyDamageAsync(killer, 1_000_000).ConfigureAwait(false);
        Assert.That(monster.IsAlive, Is.False);

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!monster.IsAlive && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50).ConfigureAwait(false);
        }

        Assert.That(monster.IsAlive, Is.True);
    }

    private static async ValueTask<Monster> CreateMonsterAsync(IGameContext gameContext, TimeSpan definitionDelay, TimeSpan? spawnAreaDelay)
    {
        // A unique id, because the attributes of monster definitions are cached by their id.
        var monsterDefinition = new MonsterDefinition
        {
            Id = Guid.NewGuid(),
            ObjectKind = NpcObjectKind.Monster,
            RespawnDelay = definitionDelay,
        };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 100 });
        var dropGenerator = new Mock<IDropGenerator>();
        dropGenerator.Setup(g => g.GenerateItemDropsAsync(It.IsAny<DataModel.Configuration.MonsterDefinition>(), It.IsAny<int>(), It.IsAny<Player>()))
            .Returns(ValueTask.FromResult<(IEnumerable<Item> Items, uint? Money)>((Array.Empty<Item>(), null)));
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false);
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map!.Definition,
            X1 = 100,
            Y1 = 100,
            X2 = 100,
            Y2 = 100,
            Quantity = 1,
            SpawnTrigger = SpawnTrigger.Automatic,
            RespawnDelayOverride = spawnAreaDelay,
        };

        var monster = new Monster(
            spawnArea,
            monsterDefinition,
            map,
            dropGenerator.Object,
            new Mock<INpcIntelligence>().Object,
            gameContext.PlugInManager,
            gameContext.PathFinderPool);
        monster.Initialize();
        await map.AddAsync(monster).ConfigureAwait(false);
        return monster;
    }
}
