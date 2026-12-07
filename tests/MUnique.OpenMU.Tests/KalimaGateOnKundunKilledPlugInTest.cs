// <copyright file="KalimaGateOnKundunKilledPlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests the <see cref="KalimaGateOnKundunKilledPlugIn"/>.
/// </summary>
[TestFixture]
public class KalimaGateOnKundunKilledPlugInTest
{
    private const short FirstGateNpcNumber = 152;

    private const short DevilSquareMapNumber = 9;

    private static readonly short[] KalimaMapNumbers = [24, 25, 26, 27, 28, 29, 36];

    private static readonly short[] IllusionOfKundunNumbers = [161, 181, 189, 197, 267, 338];

    /// <summary>
    /// Tests that killing the Illusion of Kundun of Kalima 1 to 5 opens a gate to the next level where it died,
    /// owned by the killer.
    /// </summary>
    /// <param name="kalimaLevel">The level of Kalima where the Illusion of Kundun is killed.</param>
    [TestCase(1)]
    [TestCase(3)]
    [TestCase(5)]
    public async Task KillingIllusionOpensGateToNextLevelAsync(int kalimaLevel)
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(KalimaMapNumbers[kalimaLevel - 1], IllusionOfKundunNumbers[kalimaLevel - 1]).ConfigureAwait(false);

        await new KalimaGateOnKundunKilledPlugIn().AttackableGotKilledAsync(monster, player).ConfigureAwait(false);

        var gate = monster.CurrentMap.GetNpcsInRange(monster.Position, 2).OfType<GateNpc>().Single();
        Assert.That(gate.Definition.Number, Is.EqualTo(FirstGateNpcNumber + kalimaLevel));
        Assert.That(gate.WarpDelay, Is.EqualTo(new KalimaGateOnKundunKilledPlugInConfiguration().WarpDelay));
    }

    /// <summary>
    /// Tests that the gate doesn't warp the killer standing at the corpse before the configured delay is over,
    /// so that he can pick up the drop first, and that it warps him to the next level afterwards.
    /// </summary>
    [Test]
    public async Task GateWarpsKillerAtCorpseOnlyAfterDelayAsync()
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(KalimaMapNumbers[0], IllusionOfKundunNumbers[0], atPlayer: true).ConfigureAwait(false);
        var plugIn = new KalimaGateOnKundunKilledPlugIn
        {
            Configuration = new KalimaGateOnKundunKilledPlugInConfiguration { WarpDelay = TimeSpan.FromSeconds(3) },
        };

        await plugIn.AttackableGotKilledAsync(monster, player).ConfigureAwait(false);
        Assert.That(monster.CurrentMap.GetNpcsInRange(monster.Position, 2).OfType<GateNpc>(), Is.Not.Empty);

        // The gate checks once per second; without the delay, it would have warped him already.
        await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        Assert.That(player.SelectedCharacter!.CurrentMap!.Number, Is.EqualTo(KalimaMapNumbers[0]), "The killer was warped before he could pick up the drop.");

        for (var i = 0; i < 50 && player.SelectedCharacter!.CurrentMap!.Number == KalimaMapNumbers[0]; i++)
        {
            await Task.Delay(100).ConfigureAwait(false);
        }

        Assert.That(player.SelectedCharacter!.CurrentMap!.Number, Is.EqualTo(KalimaMapNumbers[1]), "The killer wasn't warped to the next level after the delay.");
    }

    /// <summary>
    /// Tests that the Illusion of Kundun of Kalima 6 opens no gate, so that Kalima 7 needs a lost map or a ticket.
    /// </summary>
    [Test]
    public async Task KillingIllusionOfKalimaSixOpensNoGateAsync()
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(KalimaMapNumbers[5], IllusionOfKundunNumbers[5]).ConfigureAwait(false);

        await new KalimaGateOnKundunKilledPlugIn().AttackableGotKilledAsync(monster, player).ConfigureAwait(false);

        Assert.That(monster.CurrentMap.GetNpcsInRange(monster.Position, 5).OfType<GateNpc>(), Is.Empty);
    }

    /// <summary>
    /// Tests that the Illusion of Kundun which also spawns in Devil Square opens no gate there.
    /// </summary>
    [Test]
    public async Task KillingIllusionOutsideOfKalimaOpensNoGateAsync()
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(DevilSquareMapNumber, IllusionOfKundunNumbers[3]).ConfigureAwait(false);

        await new KalimaGateOnKundunKilledPlugIn().AttackableGotKilledAsync(monster, player).ConfigureAwait(false);

        Assert.That(monster.CurrentMap.GetNpcsInRange(monster.Position, 5).OfType<GateNpc>(), Is.Empty);
    }

    /// <summary>
    /// Tests that another monster of Kalima opens no gate.
    /// </summary>
    [Test]
    public async Task KillingOtherMonsterOpensNoGateAsync()
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(KalimaMapNumbers[0], 144).ConfigureAwait(false);

        await new KalimaGateOnKundunKilledPlugIn().AttackableGotKilledAsync(monster, player).ConfigureAwait(false);

        Assert.That(monster.CurrentMap.GetNpcsInRange(monster.Position, 5).OfType<GateNpc>(), Is.Empty);
    }

    private static async ValueTask<(Player Player, Monster Monster)> CreatePlayerAndMonsterAsync(short mapNumber, short monsterNumber, bool atPlayer = false)
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var configuration = gameContext.Configuration;
        for (var i = 0; i < KalimaMapNumbers.Length; i++)
        {
            configuration.Monsters.Add(new MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition
            {
                Number = (short)(FirstGateNpcNumber + i),
                ObjectKind = NpcObjectKind.Gate,
            });

            configuration.Maps.Add(CreateMap(KalimaMapNumbers[i]));
        }

        if (!KalimaMapNumbers.Contains(mapNumber))
        {
            configuration.Maps.Add(CreateMap(mapNumber));
        }

        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        await player.WarpToAsync(configuration.Maps.First(m => m.Number == mapNumber).ExitGates.First()).ConfigureAwait(false);
        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);

        var map = player.CurrentMap!;
        var monsterPosition = atPlayer ? player.Position : new Point(52, 52);
        var monsterDefinition = new MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition { Id = Guid.NewGuid(), Number = monsterNumber, ObjectKind = NpcObjectKind.Monster };
        var spawnArea = new MUnique.OpenMU.Persistence.BasicModel.MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map.Definition,
            X1 = monsterPosition.X,
            Y1 = monsterPosition.Y,
            X2 = monsterPosition.X,
            Y2 = monsterPosition.Y,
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
        return (player, monster);
    }

    private static GameMapDefinition CreateMap(short number)
    {
        var map = new MUnique.OpenMU.Persistence.BasicModel.GameMapDefinition
        {
            Number = number,
            TerrainData = new byte[ushort.MaxValue + 3],
        };
        map.ExitGates.Add(new MUnique.OpenMU.Persistence.BasicModel.ExitGate
        {
            Id = Guid.NewGuid(),
            Map = map,
            X1 = 10,
            Y1 = 10,
            X2 = 12,
            Y2 = 12,
        });
        return map;
    }
}
