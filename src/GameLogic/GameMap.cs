// <copyright file="GameMap.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Collections.Concurrent;
using System.Threading;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;
using Nito.AsyncEx;

/// <summary>
/// The game map which contains instances of players, npcs, drops, and more.
/// </summary>
public class GameMap
{
    private readonly IDictionary<ushort, ILocateable> _objectsInMap = new ConcurrentDictionary<ushort, ILocateable>();

    private readonly IAreaOfInterestManager _areaOfInterestManager;

    private readonly IdGenerator _objectIdGenerator;

    private readonly IdGenerator _dropIdGenerator;

    private readonly ExitGate? _safezoneSpawnGate;

    /// <summary>
    /// The registrations which live as long as this map instance, released by <see cref="TearDownAsync"/>.
    /// </summary>
    private readonly ConcurrentBag<IDisposable> _ownedRegistrations = new();

    /// <summary>
    /// Whether the map has been torn down, see <see cref="TearDownAsync"/>.
    /// </summary>
    private volatile bool _isTornDown;

    private int _playerCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameMap" /> class.
    /// </summary>
    /// <param name="mapDefinition">The map definition.</param>
    /// <param name="itemDropDuration">Duration of the item drop.</param>
    /// <param name="chunkSize">Size of the chunk.</param>
    /// <param name="gameConfiguration">The game configuration. If it's <c>null</c>, the default values are used.</param>
    public GameMap(GameMapDefinition mapDefinition, TimeSpan itemDropDuration, byte chunkSize, GameConfiguration? gameConfiguration = null)
    {
        this.GameConfiguration = gameConfiguration ?? new GameConfiguration();
        this.Id = Guid.NewGuid();
        this.Definition = mapDefinition;
        this.ItemDropDuration = itemDropDuration;
        this.Terrain = new GameMapTerrain(this.Definition);

        this._areaOfInterestManager = new BucketAreaOfInterestManager(chunkSize);
        this._objectIdGenerator = new IdGenerator(ViewExtensions.ConstantPlayerId + 1, 0x7FFF);
        this._dropIdGenerator = new IdGenerator(0, ViewExtensions.ConstantPlayerId - 1);

        this._safezoneSpawnGate = this.Definition.GetSafezoneGate(this.Terrain);
    }

    /// <summary>
    /// Occurs when an object was added to the map.
    /// </summary>
    public event AsyncEventHandler<(GameMap Map, ILocateable Object)>? ObjectAdded;

    /// <summary>
    /// Occurs when an object was removed from the map.
    /// </summary>
    public event AsyncEventHandler<(GameMap Map, ILocateable Object)>? ObjectRemoved;

    /// <summary>
    /// Gets the map identifier.
    /// </summary>
    public ushort MapId => this.Definition.Number.ToUnsigned();

    /// <summary>
    /// Gets the terrain of the map.
    /// </summary>
    public GameMapTerrain Terrain { get; }

    /// <summary>
    /// Gets the safe zone spawn gate.
    /// </summary>
    public ExitGate? SafeZoneSpawnGate => this._safezoneSpawnGate;

    /// <summary>
    /// Gets the duration about how long drops are laying on the ground until they are disappearing.
    /// </summary>
    public TimeSpan ItemDropDuration { get; }

    /// <summary>
    /// Gets the definition of the map.
    /// </summary>
    public GameMapDefinition Definition { get; }

    /// <summary>
    /// Gets the configuration of the game to which this map belongs.
    /// </summary>
    public GameConfiguration GameConfiguration { get; }

    /// <summary>
    /// Gets the unique identifier of this map instance.
    /// </summary>
    public Guid Id { get; }

    /// <summary>
    /// Gets a value indicating whether the map has been torn down, see <see cref="TearDownAsync"/>.
    /// </summary>
    public bool IsTornDown => this._isTornDown;

    /// <summary>
    /// Gets the object with the specified identifier.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <returns>The object with the specified identifier.</returns>
    public ILocateable? GetObject(ushort id)
    {
        this._objectsInMap.TryGetValue(id, out var result);
        return result;
    }

    /// <summary>
    /// Gets the players which are currently on this map.
    /// </summary>
    /// <returns>The players which are currently on this map.</returns>
    public IList<Player> GetPlayers()
    {
        return this._objectsInMap.Values.OfType<Player>().ToList();
    }

    /// <summary>
    /// Gets the attackables in range of the specified coordinates.
    /// </summary>
    /// <param name="point">The coordinates.</param>
    /// <param name="range">The range.</param>
    /// <returns>The attackables in range of the specified coordinate.</returns>
    public IList<IAttackable> GetAttackablesInRange(Point point, int range)
    {
        return this._areaOfInterestManager.GetInRange(point, range).OfType<IAttackable>().ToList();
    }

    /// <summary>
    /// Gets all non-player characters (e.g. merchants) within the specified range of a point.
    /// </summary>
    /// <param name="point">The coordinates.</param>
    /// <param name="range">The range.</param>
    /// <returns>The non-player characters in range of the specified coordinate.</returns>
    public IList<NonPlayerCharacter> GetNpcsInRange(Point point, int range)
    {
        return this._areaOfInterestManager.GetInRange(point, range).OfType<NonPlayerCharacter>().ToList();
    }

    /// <summary>
    /// Gets all dropped items and money within the specified range of a point.
    /// </summary>
    /// <param name="point">The coordinates.</param>
    /// <param name="range">The range.</param>
    /// <returns>Dropped items and money in range.</returns>
    public IList<ILocateable> GetDropsInRange(Point point, int range)
    {
        return this._areaOfInterestManager.GetInRange(point, range)
            .Where(l => l is DroppedItem or DroppedMoney)
            .ToList();
    }

    /// <summary>
    /// Gets the drop by id.
    /// </summary>
    /// <param name="dropId">The drop identifier.</param>
    /// <returns>The dropped item.</returns>
    public ILocateable? GetDrop(ushort dropId)
    {
        this._objectsInMap.TryGetValue(dropId, out var item);
        return item;
    }

    /// <summary>
    /// Removes the locateable from the map.
    /// It always leaves the area of interest; the id is given back and <see cref="ObjectRemoved"/> is raised
    /// only when the map held this same instance under its id, so removing an object which is not on the map
    /// leaves another object with the same id in place.
    /// </summary>
    /// <param name="locateable">The locateable.</param>
    public async ValueTask RemoveAsync(ILocateable locateable)
    {
        await this._areaOfInterestManager.RemoveObjectAsync(locateable).ConfigureAwait(false);
        if (this._objectsInMap.Remove(new KeyValuePair<ushort, ILocateable>(locateable.Id, locateable)))
        {
            if (locateable is DroppedItem
                || locateable is DroppedMoney)
            {
                this._dropIdGenerator.GiveBack(locateable.Id);
            }
            else
            {
                this._objectIdGenerator.GiveBack(locateable.Id);
            }

            if (locateable is Player player)
            {
                player.Id = 0;
                Interlocked.Decrement(ref this._playerCount);
            }

            if (this.ObjectRemoved is { } eventHandler)
            {
                await eventHandler((this, locateable)).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Adds the locateable to the map.
    /// The remove timer of a <see cref="DroppedItem"/> or <see cref="DroppedMoney"/> starts at the end, once the drop is on the map.
    /// </summary>
    /// <param name="locateable">The locateable object.</param>
    public async ValueTask AddAsync(ILocateable locateable)
    {
        if (!this._objectsInMap.TryGetValue(locateable.Id, out var existing)
            || existing != locateable)
        {
            switch (locateable)
            {
                case DroppedItem droppedItem:
                    droppedItem.Id = (ushort)this._dropIdGenerator.GenerateId();
                    break;
                case DroppedMoney droppedMoney:
                    droppedMoney.Id = (ushort)this._dropIdGenerator.GenerateId();
                    break;
                case Player player:
                    player.Id = (ushort)this._objectIdGenerator.GenerateId();
                    Interlocked.Increment(ref this._playerCount);
                    break;
                case NonPlayerCharacter npc:
                    npc.Id = (ushort)this._objectIdGenerator.GenerateId();
                    break;
                case ISupportIdUpdate idUpdate:
                    idUpdate.Id = (ushort)this._objectIdGenerator.GenerateId();
                    break;
                default:
                    throw new ArgumentException($"Adding an object of type {locateable.GetType()} is not supported.");
            }

            this._objectsInMap.Add(locateable.Id, locateable);
        }

        await this._areaOfInterestManager.AddObjectAsync(locateable).ConfigureAwait(false);
        if (this.ObjectAdded is { } eventHandler)
        {
            await eventHandler((this, locateable)).ConfigureAwait(false);
        }

        if (locateable is DroppedItem addedItem)
        {
            addedItem.StartRemoveTimer();
        }

        if (locateable is DroppedMoney addedMoney)
        {
            addedMoney.StartRemoveTimer();
        }
    }

    /// <summary>
    /// Moves the locatable on the map.
    /// </summary>
    /// <param name="locatable">The monster.</param>
    /// <param name="target">The new coordinates.</param>
    /// <param name="moveLock">The move lock.</param>
    /// <param name="moveType">Type of the move.</param>
    /// <param name="notifyMovedObject">
    /// If set to <c>true</c>, the moved object is notified about its own move as well.
    /// Pass <c>false</c> when the move only confirms a position the object already reported itself.
    /// </param>
    /// <param name="notifyObservers">
    /// If set to <c>false</c>, nobody is notified about the move. Pass <c>false</c> when the
    /// move is followed by another one which tells the observers the same, e.g. a walk.
    /// </param>
    public ValueTask MoveAsync(ILocateable locatable, Point target, AsyncLock moveLock, MoveType moveType, bool notifyMovedObject = true, bool notifyObservers = true)
    {
        return this._areaOfInterestManager.MoveObjectAsync(locatable, target, moveLock, moveType, notifyMovedObject, notifyObservers);
    }

    /// <summary>
    /// Initializes a respawn for the specified locateable.
    /// </summary>
    /// <param name="locateable">The locateable.</param>
    public async ValueTask InitRespawnAsync(ILocateable locateable)
    {
        await this._areaOfInterestManager.RemoveObjectAsync(locateable).ConfigureAwait(false);
    }

    /// <summary>
    /// Respawns the specified locateable.
    /// </summary>
    /// <param name="locateable">The locateable.</param>
    public async ValueTask RespawnAsync(ILocateable locateable)
    {
        await this._areaOfInterestManager.RemoveObjectAsync(locateable).ConfigureAwait(false);
        await this._areaOfInterestManager.AddObjectAsync(locateable).ConfigureAwait(false);
    }

    /// <summary>
    /// Clears event NPCs.
    /// </summary>
    public async ValueTask ClearEventSpawnedNpcsAsync()
    {
        var eventMonsters = this._objectsInMap.Values
            .OfType<NonPlayerCharacter>()
            .Where(n => n.SpawnArea.SpawnTrigger is not SpawnTrigger.Automatic)
            .ToList();
        foreach (var monster in eventMonsters)
        {
            await monster.CurrentMap.RemoveAsync(monster).ConfigureAwait(false);
            monster.Dispose();
        }
    }

    /// <summary>
    /// Ties a registration to the lifetime of this map instance: it's released when the map is torn down.
    /// </summary>
    /// <param name="registration">The registration, e.g. of a configuration change handler.</param>
    public void RegisterOwnedRegistration(IDisposable registration)
    {
        this._ownedRegistrations.Add(registration);
        if (this._isTornDown)
        {
            // Registered while (or after) the map got torn down, e.g. by a spawn which raced the teardown.
            this.ReleaseOwnedRegistrations();
        }
    }

    /// <summary>
    /// Tears down a map instance which is no longer used, e.g. the map of a finished mini game: its NPCs and
    /// drops are disposed and the registrations it owns are released, so that nothing keeps it alive.
    /// The players have to be moved off the map before. Afterwards, the map accepts no spawns anymore.
    /// </summary>
    public async ValueTask TearDownAsync()
    {
        this._isTornDown = true;
        try
        {
            foreach (var npc in this._objectsInMap.Values.OfType<NonPlayerCharacter>().ToList())
            {
                if (npc is ISupportWalk walkingNpc)
                {
                    await walkingNpc.StopWalkingAsync().ConfigureAwait(false);
                }

                await npc.DisposeAsync().ConfigureAwait(false);
            }

            foreach (var drop in this._objectsInMap.Values.Where(o => o is DroppedItem or DroppedMoney).Cast<IAsyncDisposable>().ToList())
            {
                await drop.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            this.ReleaseOwnedRegistrations();
        }
    }

    /// <summary>
    /// Clears the drops on invalid terrain.
    /// </summary>
    public async ValueTask ClearDropsOnInvalidTerrainAsync()
    {
        var drops = this._objectsInMap.Values
            .OfType<DroppedItem>()
            .Where(d => !this.Terrain.WalkMap[d.Position.X, d.Position.Y])
            .ToList();

        foreach (var drop in drops)
        {
            await drop.DisposeAsync().ConfigureAwait(false);
        }
    }

    private void ReleaseOwnedRegistrations()
    {
        while (this._ownedRegistrations.TryTake(out var registration))
        {
            registration.Dispose();
        }
    }
}