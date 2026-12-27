// <copyright file="MapEntranceConfigurationTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the configurations of the entrances to quest maps, Kalima and the market.
/// </summary>
[TestFixture]
public class MapEntranceConfigurationTest
{
    private const short NpcNumber = 1000;
    private const short MapNumber = 100;

    /// <summary>
    /// Tests that the default configurations have the values of the original game.
    /// </summary>
    [Test]
    public void DefaultValues()
    {
        Assert.That(new KalimaGateConfiguration().Levels.Select(l => (l.MapNumber, l.GateNpcNumber)), Is.EqualTo(new (short, short)[] { (24, 152), (25, 153), (26, 154), (27, 155), (28, 156), (29, 157), (36, 158) }));
        Assert.That(new KalimaGateConfiguration().GateDuration, Is.EqualTo(TimeSpan.FromMinutes(1)));
        Assert.That(
            new QuestMapEntranceConfiguration().Entrances.Select(e => $"{e.NpcNumber}->{e.MapNumber} {e.Price} {e.QuestGroup}/{string.Join(',', e.QuestNumbers)} {e.PartyRange}"),
            Is.EqualTo(new[] { "407->41 3000000 0/5,6 10", "408->42 0 0/6 10" }));
        Assert.That(new MarketPlaceConfiguration().MarketMapNumber, Is.EqualTo(79));
        Assert.That(new MarketPlaceConfiguration().ReturnMapNumber, Is.EqualTo(0));
    }

    /// <summary>
    /// Tests that a player can only enter a configured quest map with the right NPC, an active quest and enough money.
    /// </summary>
    /// <param name="npcNumber">The number of the opened NPC.</param>
    /// <param name="questNumber">The number of the active quest, or <c>null</c>.</param>
    /// <param name="money">The money of the player.</param>
    /// <param name="isEntered">If set to <c>true</c>, the player should enter the map.</param>
    [TestCase(NpcNumber, 8, 150, true)]
    [TestCase(NpcNumber, 9, 150, true)]
    [TestCase(NpcNumber, 7, 150, false)]
    [TestCase(NpcNumber, null, 150, false)]
    [TestCase(NpcNumber, 8, 99, false)]
    [TestCase((short)407, 8, 150, false)]
    public async Task EntersConfiguredQuestMapAsync(short npcNumber, int? questNumber, int money, bool isEntered)
    {
        var configuration = new QuestMapEntranceConfiguration
        {
            Entrances = [new QuestMapEntrance { NpcNumber = NpcNumber, MapNumber = MapNumber, Price = 100, QuestGroup = 3, QuestNumbers = [8, 9] }],
        };
        var player = await CreatePlayerAsync(CreatePlugInConfiguration<QuestMapEntranceFeaturePlugIn>(configuration)).ConfigureAwait(false);
        player.OpenedNpc = new NonPlayerCharacter(null!, new MonsterDefinition { Number = npcNumber }, null!);
        player.Money = money;
        var questState = new BasicModel.CharacterQuestState { Group = 3, ActiveQuest = questNumber is null ? null : new QuestDefinition { Number = (short)questNumber } };
        Mock.Get(player.SelectedCharacter!).Setup(c => c.QuestStates).Returns(new List<DataModel.Entities.CharacterQuestState> { questState });

        await new EnterQuestMapAction().TryEnterQuestMapAsync(player).ConfigureAwait(false);

        Assert.That(player.SelectedCharacter!.CurrentMap!.Number, Is.EqualTo(isEntered ? MapNumber : 0));
        Assert.That(player.Money, Is.EqualTo(isEntered ? money - 100 : money));
    }

    /// <summary>
    /// Tests that the configured gate NPC of Kalima leads to the configured map.
    /// </summary>
    [Test]
    public async Task OpensConfiguredKalimaGateAsync()
    {
        var configuration = new KalimaGateConfiguration
        {
            Levels = [new KalimaLevelConfiguration { MapNumber = 1, GateNpcNumber = 2 }, new KalimaLevelConfiguration { MapNumber = MapNumber, GateNpcNumber = NpcNumber }],
        };
        var player = await CreatePlayerAsync(CreatePlugInConfiguration<KalimaGateFeaturePlugIn>(configuration)).ConfigureAwait(false);
        player.GameContext.Configuration.Monsters.Add(new BasicModel.MonsterDefinition { Number = NpcNumber, ObjectKind = NpcObjectKind.Gate });

        Assert.That(KalimaGate.GetMaximumLevel(player.GameContext), Is.EqualTo(2));
        Assert.That(KalimaGate.GetLevel(player.GameContext, MapNumber), Is.EqualTo(2));
        Assert.That(KalimaGate.GetLevel(player.GameContext, 24), Is.EqualTo(0));

        var isOpened = await KalimaGate.TryOpenAsync(player, 2, player.Position).ConfigureAwait(false);

        Assert.That(isOpened, Is.True);
        var gate = player.CurrentMap!.GetNpcsInRange(player.Position, 2).OfType<GateNpc>().Single();
        Assert.That(gate.Definition.Number, Is.EqualTo(NpcNumber));
    }

    /// <summary>
    /// Tests that a gate opens and closes again, even if its configured duration is not valid.
    /// </summary>
    /// <param name="milliseconds">The configured duration in milliseconds.</param>
    [TestCase(-5000)]
    [TestCase(-1)]
    [TestCase(0)]
    public async Task GateWithInvalidDurationOpensAndClosesAsync(int milliseconds)
    {
        var configuration = new KalimaGateConfiguration
        {
            Levels = [new KalimaLevelConfiguration { MapNumber = MapNumber, GateNpcNumber = NpcNumber }],
            GateDuration = TimeSpan.FromMilliseconds(milliseconds),
        };
        var player = await CreatePlayerAsync(CreatePlugInConfiguration<KalimaGateFeaturePlugIn>(configuration)).ConfigureAwait(false);
        player.GameContext.Configuration.Monsters.Add(new BasicModel.MonsterDefinition { Number = NpcNumber, ObjectKind = NpcObjectKind.Gate });
        var map = player.CurrentMap!;
        var gatePosition = new Point((byte)(player.Position.X + 10), player.Position.Y);

        var isOpened = await KalimaGate.TryOpenAsync(player, 1, gatePosition).ConfigureAwait(false);

        Assert.That(isOpened, Is.True);
        Assert.That(map.GetNpcsInRange(gatePosition, 2).OfType<GateNpc>().Count(), Is.EqualTo(1));
        Assert.That(() => map.GetNpcsInRange(gatePosition, 2).OfType<GateNpc>().Count(), Is.Zero.After(10_000, 50));
    }

    /// <summary>
    /// Tests that the market NPC warps to the configured map, and back.
    /// </summary>
    [Test]
    public async Task WarpsToConfiguredMarketAsync()
    {
        var configuration = new MarketPlaceConfiguration { MarketMapNumber = MapNumber, ReturnMapNumber = 0 };
        var player = await CreatePlayerAsync(CreatePlugInConfiguration<MarketPlaceFeaturePlugIn>(configuration)).ConfigureAwait(false);
        var julia = new NonPlayerCharacter(null!, new MonsterDefinition { NpcWindow = NpcWindow.JuliaWarpMarketServer }, null!);

        player.OpenedNpc = julia;
        await new EnterMarketPlaceAction().WarpToMarketPlaceAsync(player).ConfigureAwait(false);
        Assert.That(player.SelectedCharacter!.CurrentMap!.Number, Is.EqualTo(MapNumber));

        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        player.OpenedNpc = julia;
        await new EnterMarketPlaceAction().WarpToMarketPlaceAsync(player).ConfigureAwait(false);
        Assert.That(player.SelectedCharacter!.CurrentMap!.Number, Is.EqualTo(0));
    }

    /// <summary>
    /// Creates the plugin configuration as it's stored in the database, so the tests also cover its serialization.
    /// </summary>
    private static PlugInConfiguration CreatePlugInConfiguration<TPlugIn>(object configuration)
    {
        var result = new PlugInConfiguration { TypeId = typeof(TPlugIn).GUID, IsActive = true };
        result.SetConfiguration(configuration, null);
        return result;
    }

    private static async ValueTask<Player> CreatePlayerAsync(PlugInConfiguration plugInConfiguration)
    {
        var gameContext = GameContextTestHelper.CreateGameContext([plugInConfiguration]);
        var configuration = gameContext.Configuration;
        AddExitGate(configuration.Maps.Single());
        var map = new BasicModel.GameMapDefinition { Number = MapNumber, IsActive = true, TerrainData = new byte[ushort.MaxValue + 3] };
        AddExitGate(map);
        configuration.Maps.Add(map);
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await player.WarpToAsync(configuration.Maps.First().ExitGates.First()).ConfigureAwait(false);
        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        return player;
    }

    private static void AddExitGate(GameMapDefinition map)
    {
        map.ExitGates.Add(new BasicModel.ExitGate { Id = Guid.NewGuid(), Map = map, IsSpawnGate = true, X1 = 10, Y1 = 10, X2 = 12, Y2 = 12 });
    }
}
