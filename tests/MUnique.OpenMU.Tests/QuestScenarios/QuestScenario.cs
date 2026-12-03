// <copyright file="QuestScenario.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.QuestScenarios;

using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using Nito.AsyncEx;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Plays a quest like a player of the season 6 client does: on a game server with the complete season 6 configuration,
/// in memory. The player talks to the quest NPC, kills monsters and picks up their drops by the packets of the client,
/// which the packet handlers of the server process. The packets which the server sends back can be read with
/// <see cref="GetSentPackets()"/>.
/// </summary>
/// <remarks>
/// Deterministic by design: the drops come from a <see cref="DefaultDropGenerator"/> with a <see cref="SeededRandomizer"/>
/// and without <see cref="AttackableNpcBase.DropDelay"/>, so the same seed drops the same items at the same kills. That's why
/// the maps have no monsters of their own: they would attack the player and use up random values of the drop generator.
/// The monsters are spawned by <see cref="KillUntilItemDropsAsync"/> instead, one at a time and without an intelligence.
/// The periodic tasks of the game are stopped, because they run by time. That's why a wandering NPC, which the wandering
/// merchants move between their spawns by time, stands on each of its spawns.
/// Travelling is done by warps to the destination, and attacks don't go through the packet handler, which
/// would refuse the hits of a test because of their speed. The kill itself is the one of a server.
/// </remarks>
public sealed class QuestScenario : IAsyncDisposable
{
    /// <summary>
    /// The default seed of the drops.
    /// </summary>
    public const int DefaultSeed = 1;

    private const int MaximumHitsPerKill = 1000;

    private const int NpcTalkDistance = 3;

    private static readonly ClientVersion Season6Client = new(6, 3, ClientLanguage.English);

    private static readonly AsyncLazy<(InMemoryPersistenceContextProvider ContextProvider, GameConfiguration Configuration)> Season6Data = new(LoadSeason6DataAsync);

    private readonly IDropGenerator _dropGenerator;
    private readonly MemoryStream _output;
    private readonly int _seed;

    private QuestScenario(GameServerContext gameContext, IDropGenerator dropGenerator, RemotePlayer player, MemoryStream output, int seed)
    {
        this.GameContext = gameContext;
        this._dropGenerator = dropGenerator;
        this.Player = player;
        this._output = output;
        this._seed = seed;
    }

    /// <summary>
    /// Gets the game server context with the season 6 configuration.
    /// </summary>
    public GameServerContext GameContext { get; }

    /// <summary>
    /// Gets the player.
    /// </summary>
    public RemotePlayer Player { get; }

    /// <summary>
    /// Gets the character of the player.
    /// </summary>
    public Character Character => this.Player.SelectedCharacter ?? throw new InvalidOperationException("The player has no character.");

    /// <summary>
    /// Gets the season 6 configuration. It's shared by all scenarios, so it must not be changed.
    /// </summary>
    public GameConfiguration Configuration => this.GameContext.Configuration;

    /// <summary>
    /// Creates a scenario with a player of the specified class and level, which entered the world on the home map of its class.
    /// </summary>
    /// <param name="characterClassNumber">The number of the character class.</param>
    /// <param name="level">The level of the character.</param>
    /// <param name="prepareCharacter">Prepares the character before it enters the world, e.g. its stats or money.</param>
    /// <param name="seed">The seed of the drops.</param>
    /// <returns>The scenario.</returns>
    public static async ValueTask<QuestScenario> CreateAsync(byte characterClassNumber, short level, Action<Character>? prepareCharacter = null, int seed = DefaultSeed)
    {
        var (contextProvider, configuration) = await Season6Data.Task.ConfigureAwait(false);
        var dropGenerator = new DefaultDropGenerator(configuration, new SeededRandomizer(seed));
        var mapInitializer = new MapInitializer(configuration, new NullLogger<MapInitializer>(), dropGenerator, null);
        var gameContext = new GameServerContext(
            new BasicModel.GameServerDefinition
            {
                GameConfiguration = configuration,
                ServerConfiguration = new BasicModel.GameServerConfiguration(),
                ExperienceRate = 1,
            },
            new Mock<IGuildServer>().Object,
            new Mock<IEventPublisher>().Object,
            new Mock<ILoginServer>().Object,
            new Mock<IFriendServer>().Object,
            contextProvider,
            new WithoutMonstersMapInitializer(mapInitializer),
            NullLoggerFactory.Instance,
            new PlugInManager(configuration.PlugInConfigurations.ToList(), NullLoggerFactory.Instance, null, null),
            dropGenerator,
            new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;
        gameContext.StopPeriodicTasks();

        var (player, output) = PlayerTestHelper.CreateRemotePlayer(gameContext, Season6Client);

        var characterClass = configuration.CharacterClasses.Single(c => c.Number == characterClassNumber);
        var character = player.PersistenceContext.CreateNew<Character>();
        character.Name = "Scenario";
        player.PersistenceContext.InitializeNewCharacter(character, characterClass);
        character.Attributes.First(a => a.Definition == Stats.Level).Value = level;
        character.Experience = gameContext.ExperienceTable[level];
        prepareCharacter?.Invoke(character);

        await PlayerTestHelper.EnterWorldAsync(player, character).ConfigureAwait(false);
        await gameContext.AddPlayerAsync(player).ConfigureAwait(false);
        return new QuestScenario(gameContext, dropGenerator, player, output, seed);
    }

    /// <summary>
    /// Sends a packet of the client to the server, like the connection does when it received it.
    /// </summary>
    /// <param name="packet">The packet.</param>
    public async ValueTask SendAsync(Memory<byte> packet)
    {
        await this.Player.MainPacketHandler.HandlePacketAsync(this.Player, packet).ConfigureAwait(false);
    }

    /// <summary>
    /// Warps the player to the specified coordinates, and lets it enter the map like the client does after loading it.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public async ValueTask WarpToAsync(GameMapDefinition map, byte x, byte y)
    {
        await this.Player.WarpToAsync(new ExitGate { Map = map, X1 = x, X2 = x, Y1 = y, Y2 = y }).ConfigureAwait(false);
        var ready = new byte[ClientReadyAfterMapChange.Length];
        _ = new ClientReadyAfterMapChange(ready);
        await this.SendAsync(ready).ConfigureAwait(false);
        Assert.That(this.Player.CurrentMap?.Definition, Is.SameAs(map), $"The player should have entered the map {map.Name}.");
    }

    /// <summary>
    /// Goes to the NPC of the specified number and talks to it. Whether its dialog opened is shown by
    /// <see cref="Player.OpenedNpc"/>: an NPC which has nothing to offer closes it again.
    /// </summary>
    /// <param name="npcNumber">The number of the NPC.</param>
    /// <returns>The NPC.</returns>
    public async ValueTask<NonPlayerCharacter> TalkToNpcAsync(short npcNumber)
    {
        var spawn = this.Configuration.Maps
            .SelectMany(map => map.MonsterSpawns)
            .FirstOrDefault(spawn => spawn.MonsterDefinition?.Number == npcNumber && spawn.SpawnTrigger is SpawnTrigger.Automatic or SpawnTrigger.Wandering)
            ?? throw new AssertionException($"The NPC {npcNumber} isn't spawned on any map.");
        var npcPosition = new Point(spawn.X1, spawn.Y1);
        var standingPoint = await this.FindStandingPointAsync(spawn.GameMap!, GetPointsAround(npcPosition, NpcTalkDistance), outsideSafezone: false).ConfigureAwait(false)
                            ?? throw new AssertionException($"There is no walkable point next to the NPC {npcNumber}.");
        await this.WarpToAsync(spawn.GameMap!, standingPoint.X, standingPoint.Y).ConfigureAwait(false);
        var npc = this.Player.CurrentMap!.GetNpcsInRange(this.Player.Position, NpcTalkDistance).FirstOrDefault(n => n.Definition.Number == npcNumber)
                  ?? throw new AssertionException($"The NPC {npcNumber} isn't on the map {spawn.GameMap!.Name}.");

        var packet = new byte[TalkToNpcRequest.Length];
        _ = new TalkToNpcRequest(packet) { NpcId = npc.Id };
        await this.SendAsync(packet).ConfigureAwait(false);
        return npc;
    }

    /// <summary>
    /// Closes the dialog of the NPC which the player talks to.
    /// </summary>
    public async ValueTask CloseNpcDialogAsync()
    {
        var packet = new byte[CloseNpcRequest.Length];
        _ = new CloseNpcRequest(packet);
        await this.SendAsync(packet).ConfigureAwait(false);
    }

    /// <summary>
    /// Requests a new state for a quest of the legacy quest system, like the client does in the dialog of the quest NPC:
    /// <see cref="LegacyQuestState.Active"/> starts a quest, and completes it when it's already active.
    /// </summary>
    /// <param name="questNumber">The number of the quest.</param>
    /// <param name="state">The requested state.</param>
    public async ValueTask SetLegacyQuestStateAsync(byte questNumber, LegacyQuestState state)
    {
        var packet = new byte[LegacyQuestStateSetRequest.Length];
        _ = new LegacyQuestStateSetRequest(packet) { QuestNumber = questNumber, NewState = state };
        await this.SendAsync(packet).ConfigureAwait(false);
    }

    /// <summary>
    /// Goes to a spawn point of the monster and kills it until the item drops. One monster is spawned at a time, at the
    /// position of the player.
    /// </summary>
    /// <param name="monsterNumber">The number of the monster.</param>
    /// <param name="itemGroup">The group of the item.</param>
    /// <param name="itemNumber">The number of the item.</param>
    /// <param name="maximumKills">The maximum number of kills; the test fails when the item didn't drop until then.</param>
    /// <returns>The dropped item, which lies at the position of the player.</returns>
    public async ValueTask<DroppedItem> KillUntilItemDropsAsync(short monsterNumber, byte itemGroup, short itemNumber, int maximumKills)
    {
        var monsterDefinition = this.Configuration.Monsters.Single(m => m.Number == monsterNumber);
        await this.GoToHuntingSpotAsync(monsterDefinition).ConfigureAwait(false);
        for (var kill = 1; kill <= maximumKills; kill++)
        {
            await this.SpawnAndKillAsync(monsterDefinition).ConfigureAwait(false);
            var drops = this.Player.CurrentMap!.GetDropsInRange(this.Player.Position, PickupItemAction.MaximumPickupDistance);
            var wantedDrop = drops.OfType<DroppedItem>().FirstOrDefault(d => d.Item.Definition?.Group == itemGroup && d.Item.Definition.Number == itemNumber);
            await RemoveDropsAsync(drops.Where(d => d != wantedDrop)).ConfigureAwait(false);

            if (wantedDrop is not null)
            {
                return wantedDrop;
            }
        }

        var itemName = this.Configuration.Items.FirstOrDefault(i => i.Group == itemGroup && i.Number == itemNumber)?.GetNameForLevel(0) ?? $"{itemGroup}/{itemNumber}";
        throw new AssertionException($"{itemName} didn't drop in {maximumKills} kills of {monsterDefinition.Designation} (level {monsterDefinition[Stats.Level]}) with the seed {this._seed}.");
    }

    /// <summary>
    /// Goes to a spawn point of the monster and kills it the specified number of times. One monster is spawned at a time, at the
    /// position of the player; its drops are removed.
    /// </summary>
    /// <param name="monsterNumber">The number of the monster.</param>
    /// <param name="kills">The number of kills.</param>
    public async ValueTask KillAsync(short monsterNumber, int kills)
    {
        var monsterDefinition = this.Configuration.Monsters.Single(m => m.Number == monsterNumber);
        await this.GoToHuntingSpotAsync(monsterDefinition).ConfigureAwait(false);
        for (var kill = 0; kill < kills; kill++)
        {
            await this.SpawnAndKillAsync(monsterDefinition).ConfigureAwait(false);
            await RemoveDropsAsync(this.Player.CurrentMap!.GetDropsInRange(this.Player.Position, PickupItemAction.MaximumPickupDistance)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Picks up the dropped item, like the client does.
    /// </summary>
    /// <param name="droppedItem">The dropped item.</param>
    public async ValueTask PickUpAsync(DroppedItem droppedItem)
    {
        var packet = new byte[PickupItemRequest.Length];
        _ = new PickupItemRequest(packet) { ItemId = droppedItem.Id };
        await this.SendAsync(packet).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the inventory of the player holds an item of the specified definition.
    /// </summary>
    /// <param name="itemGroup">The group of the item.</param>
    /// <param name="itemNumber">The number of the item.</param>
    /// <returns><c>true</c>, if the inventory holds the item; Otherwise, <c>false</c>.</returns>
    public bool HasItem(byte itemGroup, short itemNumber)
    {
        return this.Player.Inventory?.Items.Any(item => item.Definition?.Group == itemGroup && item.Definition.Number == itemNumber) is true;
    }

    /// <summary>
    /// Gets the packets of a code which the server sent since the start or the last <see cref="ClearSentPackets"/>.
    /// </summary>
    /// <param name="headerType">The header type of the packets.</param>
    /// <param name="code">The code of the packets.</param>
    /// <returns>The packets.</returns>
    public IReadOnlyList<byte[]> GetSentPackets(byte headerType, byte code)
    {
        var codeIndex = headerType is 0xC1 or 0xC3 ? 2 : 3;
        return this.GetSentPackets().Where(p => p[0] == headerType && p[codeIndex] == code).ToList();
    }

    /// <summary>
    /// Gets the packets which the server sent to the client since the start or the last <see cref="ClearSentPackets"/>.
    /// </summary>
    /// <returns>The packets.</returns>
    public IReadOnlyList<byte[]> GetSentPackets()
    {
        var data = this._output.ToArray();
        var packets = new List<byte[]>();
        var offset = 0;
        while (offset < data.Length)
        {
            var length = data.AsSpan(offset).GetPacketSize();
            if (length <= 0)
            {
                Assert.Fail($"No packet header at offset {offset}.");
            }

            packets.Add(data[offset..(offset + length)]);
            offset += length;
        }

        return packets;
    }

    /// <summary>
    /// Forgets the packets which the server sent so far.
    /// </summary>
    public void ClearSentPackets()
    {
        this._output.SetLength(0);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await this.Player.DisposeAsync().ConfigureAwait(false);
        await this.GameContext.DisposeAsync().ConfigureAwait(false);
        await this._output.DisposeAsync().ConfigureAwait(false);
    }

    private static async Task<(InMemoryPersistenceContextProvider ContextProvider, GameConfiguration Configuration)> LoadSeason6DataAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, NullLoggerFactory.Instance)
            .CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewConfigurationContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (contextProvider, configuration);
    }

    /// <summary>
    /// Removes the drops. On a server, the drops vanish after a while; thousands of kills in a moment would use up the drop ids of the map.
    /// </summary>
    private static async ValueTask RemoveDropsAsync(IEnumerable<ILocateable> drops)
    {
        foreach (var drop in drops.OfType<IAsyncDisposable>().ToList())
        {
            await drop.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static IEnumerable<Point> GetPointsAround(Point center, int maximumDistance)
    {
        for (var distance = 1; distance <= maximumDistance; distance++)
        {
            for (var x = center.X - distance; x <= center.X + distance; x++)
            {
                for (var y = center.Y - distance; y <= center.Y + distance; y++)
                {
                    if (Math.Max(Math.Abs(x - center.X), Math.Abs(y - center.Y)) == distance && x is >= 0 and <= byte.MaxValue && y is >= 0 and <= byte.MaxValue)
                    {
                        yield return new Point((byte)x, (byte)y);
                    }
                }
            }
        }
    }

    private static IEnumerable<Point> GetPointsOf(MonsterSpawnArea spawn)
    {
        for (int x = Math.Min(spawn.X1, spawn.X2); x <= Math.Max(spawn.X1, spawn.X2); x++)
        {
            for (int y = Math.Min(spawn.Y1, spawn.Y2); y <= Math.Max(spawn.Y1, spawn.Y2); y++)
            {
                yield return new Point((byte)x, (byte)y);
            }
        }
    }

    /// <summary>
    /// Finds the first of the points on which the player can stand. A player which enters a map on a point which isn't walkable
    /// is warped away, to the safezone.
    /// </summary>
    private async ValueTask<Point?> FindStandingPointAsync(GameMapDefinition mapDefinition, IEnumerable<Point> points, bool outsideSafezone)
    {
        var terrain = (await this.GameContext.GetMapAsync((ushort)mapDefinition.Number).ConfigureAwait(false))!.Terrain;
        return points
            .Where(p => terrain.WalkMap[p.X, p.Y] && !(outsideSafezone && terrain.SafezoneMap[p.X, p.Y]))
            .Select(p => (Point?)p)
            .FirstOrDefault();
    }

    private async ValueTask GoToHuntingSpotAsync(MonsterDefinition monsterDefinition)
    {
        foreach (var spawn in this.Configuration.Maps.SelectMany(map => map.MonsterSpawns).Where(spawn => spawn.MonsterDefinition == monsterDefinition && spawn.SpawnTrigger == SpawnTrigger.Automatic))
        {
            if (await this.FindStandingPointAsync(spawn.GameMap!, GetPointsOf(spawn), outsideSafezone: true).ConfigureAwait(false) is { } point)
            {
                await this.WarpToAsync(spawn.GameMap!, point.X, point.Y).ConfigureAwait(false);
                return;
            }
        }

        Assert.Fail($"{monsterDefinition.Designation} has no spawn point outside of a safezone.");
    }

    private async ValueTask SpawnAndKillAsync(MonsterDefinition monsterDefinition)
    {
        var map = this.Player.CurrentMap!;
        var position = this.Player.Position;
        var spawnArea = new BasicModel.MonsterSpawnArea
        {
            GameMap = map.Definition,
            MonsterDefinition = monsterDefinition,
            X1 = position.X,
            X2 = position.X,
            Y1 = position.Y,
            Y2 = position.Y,
            Quantity = 1,
            SpawnTrigger = SpawnTrigger.OnceAtEventStart,
        };
        var monster = new Monster(spawnArea, monsterDefinition, map, this._dropGenerator, new NullMonsterIntelligence(), this.GameContext.PlugInManager, this.GameContext.PathFinderPool)
        {
            DropDelay = TimeSpan.Zero,
        };
        monster.Initialize();
        await map.AddAsync(monster).ConfigureAwait(false);
        monster.OnSpawn();

        for (var hit = 0; hit < MaximumHitsPerKill && monster.IsAlive; hit++)
        {
            await monster.AttackByAsync(this.Player, null, false).ConfigureAwait(false);
        }

        Assert.That(monster.IsAlive, Is.False, $"{monsterDefinition.Designation} survived {MaximumHitsPerKill} hits of the player.");
    }

    /// <summary>
    /// Initializes the maps like the <see cref="MapInitializer"/>, but without their monsters.
    /// </summary>
    private sealed class WithoutMonstersMapInitializer : IMapInitializer
    {
        private readonly MapInitializer _mapInitializer;

        public WithoutMonstersMapInitializer(MapInitializer mapInitializer)
        {
            this._mapInitializer = mapInitializer;
        }

        public GameMap? CreateGameMap(ushort mapNumber) => this._mapInitializer.CreateGameMap(mapNumber);

        public GameMap CreateGameMap(GameMapDefinition mapDefinition) => this._mapInitializer.CreateGameMap(mapDefinition);

        public async ValueTask InitializeStateAsync(GameMap createdMap)
        {
            var npcSpawns = createdMap.Definition.MonsterSpawns
                .Where(spawn => spawn.SpawnTrigger is SpawnTrigger.Automatic or SpawnTrigger.Wandering)
                .Where(spawn => spawn.MonsterDefinition is { IsActive: true, ObjectKind: NpcObjectKind.PassiveNpc });
            foreach (var spawn in npcSpawns)
            {
                for (var i = 0; i < spawn.Quantity; i++)
                {
                    await this._mapInitializer.InitializeSpawnAsync(i, createdMap, spawn).ConfigureAwait(false);
                }
            }
        }

        public ValueTask<NonPlayerCharacter?> InitializeSpawnAsync(int spawnIndex, GameMap gameMap, MonsterSpawnArea spawnArea, IEventStateProvider? eventStateProvider = null, IDropGenerator? dropGenerator = null)
            => this._mapInitializer.InitializeSpawnAsync(spawnIndex, gameMap, spawnArea, eventStateProvider, dropGenerator);

        public ValueTask InitializeNpcsOnEventStartAsync(GameMap createdMap, IEventStateProvider eventStateProvider)
            => this._mapInitializer.InitializeNpcsOnEventStartAsync(createdMap, eventStateProvider);

        public ValueTask InitializeNpcsOnWaveStartAsync(GameMap createdMap, IEventStateProvider eventStateProvider, byte waveNumber)
            => this._mapInitializer.InitializeNpcsOnWaveStartAsync(createdMap, eventStateProvider, waveNumber);
    }
}
