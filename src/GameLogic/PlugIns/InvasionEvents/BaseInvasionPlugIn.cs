// <copyright file="BaseInvasionPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.InvasionEvents;

using Microsoft.Extensions.Logging;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;
using MUnique.OpenMU.GameLogic.Properties;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Base class for invasion plugins.
/// </summary>
/// <typeparam name="TConfiguration">The concrete configuration type.</typeparam>
public abstract class BaseInvasionPlugIn<TConfiguration> : PeriodicTaskBasePlugIn<TConfiguration, InvasionGameServerState>, IPeriodicTaskPlugIn, IObjectAddedToMapPlugIn, ISupportCustomConfiguration<TConfiguration>
    where TConfiguration : PeriodicInvasionConfiguration
{
    /// <summary>
    /// Gets the map-event type used for UI state broadcasts.
    /// Override to enable map-event state updates for a specific event type.
    /// When <c>null</c>, map-event state updates are disabled.
    /// </summary>
    protected virtual MapEventType? EventType => null;

    /// <summary>
    /// Gets the list of map IDs from which the event display map is randomly selected.
    /// When non-empty, <see cref="InvasionGameServerState.MapId"/> is chosen from this
    /// list and map-event UI is shown only on that single map.
    /// When <c>null</c>, <see cref="InvasionGameServerState.MapId"/> falls back to the
    /// minimum of <see cref="InvasionGameServerState.MapIds"/>.
    /// </summary>
    protected virtual IReadOnlyList<ushort>? EventDisplayMapIds => null;

    /// <summary>
    /// Gets the monster ID of the featured monster whose actual spawn map(s) are named in the
    /// start/end broadcast (e.g. the Golden Dragon for the Golden Invasion). When set, the
    /// announcement always points at the map(s) where this monster really spawned this run -
    /// the single chosen map for <see cref="SpawnMapStrategy.RandomMap"/>, or all its maps for
    /// <see cref="SpawnMapStrategy.AllMaps"/>. When <c>null</c>, the display map falls back to
    /// <see cref="EventDisplayMapIds"/>.
    /// </summary>
    protected virtual ushort? AnnouncedMonsterId => null;

    /// <inheritdoc />
    public virtual async ValueTask ObjectAddedToMapAsync(GameMap map, ILocateable addedObject)
    {
        if (this.EventType is not null && addedObject is Player player)
        {
            var state = this.GetStateByGameContext(player.GameContext);
            await this.TrySendMapEventStateUpdateAsync(player, state).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Spawns <paramref name="quantity"/> instances of <paramref name="monsterDefinition"/> on
    /// <paramref name="gameMap"/>, each placed at a random walkable coordinate (or a fixed
    /// coordinate when <paramref name="x"/> and <paramref name="y"/> are provided).
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="gameMap">The game map.</param>
    /// <param name="monsterDefinition">The monster definition.</param>
    /// <param name="quantity">The quantity.</param>
    /// <param name="announceDeath">If set, a death-broadcast handler is attached to each spawned monster.</param>
    /// <param name="x">The optional fixed X coordinate.</param>
    /// <param name="y">The optional fixed Y coordinate.</param>
    protected async ValueTask CreateMonstersAsync(IGameContext gameContext, ILogger logger, GameMap gameMap, MonsterDefinition monsterDefinition, ushort quantity, bool announceDeath = false, byte? x = null, byte? y = null)
    {
        for (var i = 0; i < quantity; i++)
        {
            Point? spawnPoint = (x.HasValue && y.HasValue)
                ? new Point(x.Value, y.Value)
                : gameMap.Terrain.RandomWalkableCoordinate;

            if (spawnPoint is null)
            {
                logger.LogDebug("Skipping one {Monster} on {Map}: no walkable cell found.", monsterDefinition.Designation, gameMap.Definition.Name);
                continue;
            }

            var area = new MonsterSpawnArea
            {
                GameMap = gameMap.Definition,
                MonsterDefinition = monsterDefinition,
                SpawnTrigger = SpawnTrigger.OnceAtEventStart,
                Quantity = 1,
                X1 = spawnPoint.Value.X,
                X2 = spawnPoint.Value.X,
                Y1 = spawnPoint.Value.Y,
                Y2 = spawnPoint.Value.Y,
            };

            var intelligence = new BasicMonsterIntelligence();
            var monster = new Monster(
                area,
                monsterDefinition,
                gameMap,
                gameContext.DropGenerator,
                intelligence,
                gameContext.PlugInManager,
                gameContext.PathFinderPool)
            {
                LimitRandomMovesToSpawnArea = gameContext.Configuration.LimitMonsterRandomMovesToSpawnArea,
            };

            monster.Initialize();
            await gameMap.AddAsync(monster).ConfigureAwait(false);
            monster.OnSpawn();

            var state = this.GetStateByGameContext(gameContext);
            state.AddMonster(monster);

            if (announceDeath)
            {
                this.AttachDeathBroadcast(monster, state);
            }
        }
    }

    /// <summary>
    /// Spawns all configured mobs for the given <paramref name="mapId"/>.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <param name="mapId">The map id.</param>
    /// <param name="spawns">The spawn configurations.</param>
    protected async ValueTask SpawnMobsAsync(IGameContext gameContext, ushort mapId, IEnumerable<InvasionSpawnConfiguration> spawns)
    {
        var gameMap = await gameContext.GetMapAsync(mapId).ConfigureAwait(false);
        if (gameMap is null)
        {
            return;
        }

        var logger = gameContext.LoggerFactory.CreateLogger(this.GetType());

        foreach (var spawn in spawns)
        {
            if (gameContext.Configuration.Monsters.FirstOrDefault(m => m.Number == spawn.MonsterId) is { } monsterDefinition)
            {
                await this.CreateMonstersAsync(gameContext, logger, gameMap, monsterDefinition, spawn.Count, spawn.AnnounceDeath, spawn.X, spawn.Y).ConfigureAwait(false);
            }
            else
            {
                logger.LogDebug("Skipping monster {MobId}: definition not found.", spawn.MonsterId);
            }
        }
    }

    /// <inheritdoc />
    protected override async ValueTask OnPrepareEventAsync(InvasionGameServerState state)
    {
        var config = this.Configuration;
        if (config is null || this.GetActiveMobs(state.Context) is not { Count: > 0 } mobs)
        {
            return;
        }

        if (config.ForceSingleMap)
        {
            this.SelectSingleMap(state, mobs);
            return;
        }

        this.SelectSpawnMaps(mobs, state);
        this.SelectDisplayMap(state);
    }

    /// <inheritdoc />
    protected override InvasionGameServerState CreateState(IGameContext gameContext)
        => new(gameContext);

    /// <summary>
    /// Sends the invasion start message to a single player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="state">The server state.</param>
    protected async Task TrySendStartMessageAsync(Player player, InvasionGameServerState state)
    {
        var configuration = this.Configuration;
        if (configuration is null || state.MapIds.Count == 0)
        {
            return;
        }

        var mapName = BuildAnnouncedMapNames(state, player);

        var message = (configuration.StartMessage.GetTranslation(player.Culture)
                       ?? PlugInResources.BaseInvasionPlugIn_DefaultStartMessage)
            .Replace("{mapName}", mapName, StringComparison.InvariantCulture);

        try
        {
            await player.InvokeViewPlugInAsync<IShowMessagePlugIn>(p => p.ShowMessageAsync(message, MessageType.GoldenCenter)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            player.Logger.LogDebug(ex, "Unexpected error sending invasion start message.");
        }
    }

    /// <summary>
    /// Sends the invasion end message to a single player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="state">The server state.</param>
    protected async Task TrySendEndMessageAsync(Player player, InvasionGameServerState state)
    {
        var configuration = this.Configuration;
        if (configuration is null || state.MapIds.Count == 0 || string.IsNullOrWhiteSpace(configuration.EndMessage))
        {
            return;
        }

        var mapName = BuildAnnouncedMapNames(state, player);

        var message = (configuration.EndMessage.GetTranslation(player.Culture) ?? string.Empty)
            .Replace("{mapName}", mapName, StringComparison.InvariantCulture);

        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        try
        {
            await player.InvokeViewPlugInAsync<IShowMessagePlugIn>(p => p.ShowMessageAsync(message, MessageType.GoldenCenter)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            player.Logger.LogDebug(ex, "Unexpected error sending invasion end message.");
        }
    }

    /// <inheritdoc />
    protected override async ValueTask OnPreparedAsync(InvasionGameServerState state)
    {
        await state.Context.ForEachPlayerAsync(p => this.TrySendStartMessageAsync(p, state)).ConfigureAwait(false);

        if (this.EventType is not null)
        {
            await state.Context.ForEachPlayerAsync(p => this.TrySendMapEventStateUpdateAsync(p, state)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    protected override async ValueTask OnStartedAsync(InvasionGameServerState state)
    {
        await this.SpawnMobsOnMapsAsync(state).ConfigureAwait(false);

        var maps = GetAnnouncedMapDefinitions(state);
        await state.Context.PlugInManager.NotifyPlugInsAsync<IInvasionStartedPlugIn>(
            p => p.InvasionStartedAsync(state.Context, this, maps),
            state.Context.LoggerFactory.CreateLogger(this.GetType())).ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override async ValueTask OnFinishedAsync(InvasionGameServerState state)
    {
        var maps = GetAnnouncedMapDefinitions(state);
        await state.Context.PlugInManager.NotifyPlugInsAsync<IInvasionEndedPlugIn>(
            p => p.InvasionEndedAsync(state.Context, this, maps),
            state.Context.LoggerFactory.CreateLogger(this.GetType())).ConfigureAwait(false);

        await state.Context.ForEachPlayerAsync(p => this.TrySendEndMessageAsync(p, state)).ConfigureAwait(false);

        if (this.EventType is not null)
        {
            await state.Context.ForEachPlayerAsync(p => this.TrySendMapEventStateUpdateAsync(p, state)).ConfigureAwait(false);
        }

        await state.CleanUpMonstersAsync().ConfigureAwait(false);
        state.Reset();
    }

    /// <summary>
    /// Spawns mobs on the maps that were selected during <see cref="OnPrepareEventAsync"/>.
    /// </summary>
    /// <param name="state">The state.</param>
    protected virtual async ValueTask SpawnMobsOnMapsAsync(InvasionGameServerState state)
    {
        if (this.GetActiveMobs(state.Context) is not { Count: > 0 } spawns)
        {
            return;
        }

        var gameContext = state.Context;

        foreach (var spawn in spawns)
        {
            if (spawn.IsSpawnOnAllMaps)
            {
                foreach (var mapId in spawn.MapIds)
                {
                    await this.SpawnMobsAsync(gameContext, mapId, [spawn]).ConfigureAwait(false);
                }
            }
            else if (state.SelectedMaps.TryGetValue(spawn.MonsterId, out var selectedMapId))
            {
                await this.SpawnMobsAsync(gameContext, selectedMapId, [spawn]).ConfigureAwait(false);
            }
            else
            {
                // This indicates an unexpected state or configuration mismatch.
            }
        }
    }

    /// <summary>
    /// Gets the definitions of the maps which are announced to the players as invaded.
    /// </summary>
    /// <param name="state">The current invasion state.</param>
    /// <returns>The definitions of the announced maps.</returns>
    private static List<GameMapDefinition> GetAnnouncedMapDefinitions(InvasionGameServerState state)
    {
        return state.Context.Configuration.Maps
            .Where(map => state.AnnouncedMapIds.Contains((ushort)map.Number))
            .ToList();
    }

    /// <summary>
    /// Builds the comma-separated, localized list of map names announced in the broadcast.
    /// </summary>
    /// <param name="state">The current invasion state.</param>
    /// <param name="player">The player whose culture is used for translation.</param>
    private static string BuildAnnouncedMapNames(InvasionGameServerState state, Player player)
    {
        var names = state.AnnouncedMapIds
            .Select(id => state.Context.Configuration.Maps
                .FirstOrDefault(m => m.Number == id)
                ?.Name.GetTranslation(player.Culture))
            .Where(name => !string.IsNullOrEmpty(name));

        return string.Join(", ", names);
    }

    private static async Task BroadcastMonsterDeathAsync(Monster monster, GameMapDefinition? mapDefinition, DeathInformation e, IGameContext gameContext)
    {
        if (mapDefinition is null)
        {
            return;
        }

        try
        {
            var mapName = mapDefinition.Name;
            await gameContext.ForEachPlayerAsync(async player =>
            {
                var translatedMapName = mapName.GetTranslation(player.Culture);
                var monsterName = monster.Definition.Designation.GetTranslation(player.Culture);

                try
                {
                    await player.ShowLocalizedGoldenMessageAsync(nameof(PlayerMessage.InvasionMonsterDefeated), e.KillerName, translatedMapName, monsterName).ConfigureAwait(false);
                }
                catch
                {
                    // Ignore view invocation errors
                }
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            gameContext.LoggerFactory.CreateLogger(typeof(BaseInvasionPlugIn<TConfiguration>)).LogError(ex, "Error during invasion monster death broadcast.");
        }
    }

    /// <summary>
    /// Selects a single map from the first mob's configuration and registers all mobs on it.
    /// Used when <see cref="PeriodicInvasionConfiguration.ForceSingleMap"/> is <c>true</c>.
    /// </summary>
    /// <param name="state">The invasion state.</param>
    /// <param name="mobs">The mob spawn configurations.</param>
    private void SelectSingleMap(InvasionGameServerState state, IList<InvasionSpawnConfiguration> mobs)
    {
        var source = this.AnnouncedMonsterId is { } announcedId
            ? mobs.FirstOrDefault(m => m.MonsterId == announcedId)
            : null;
        source ??= mobs[0];

        if (source.MapIds.Count == 0)
        {
            return;
        }

        var chosenMap = source.MapIds.Count == 1
            ? source.MapIds[0]
            : source.MapIds[Rand.NextInt(0, source.MapIds.Count)];

        foreach (var mob in mobs)
        {
            state.RegisterMap(chosenMap, mob.MonsterId);
        }

        state.SetAnnouncedMaps([chosenMap]);
    }

    /// <summary>
    /// Iterates the mob configurations and registers the selected spawn maps into the state.
    /// For mobs configured with <see cref="SpawnMapStrategy.AllMaps"/>, all map IDs are registered.
    /// For mobs configured with <see cref="SpawnMapStrategy.RandomMap"/>, a single map is picked at random.
    /// </summary>
    /// <param name="mobs">The mob spawn configurations.</param>
    /// <param name="state">The current invasion state.</param>
    private void SelectSpawnMaps(IList<InvasionSpawnConfiguration> mobs, InvasionGameServerState state)
    {
        foreach (var mob in mobs)
        {
            if (mob.MapIds.Count == 0)
            {
                continue;
            }

            if (mob.IsSpawnOnAllMaps)
            {
                foreach (var mapId in mob.MapIds)
                {
                    state.RegisterMap(mapId);
                }
            }
            else
            {
                var randomMapId = mob.MapIds.Count == 1
                    ? mob.MapIds[0]
                    : mob.MapIds[Rand.NextInt(0, mob.MapIds.Count)];

                state.RegisterMap(randomMapId, mob.MonsterId);
            }
        }
    }

    /// <summary>
    /// Selects the single map used for UI event display and message broadcast from
    /// the maps that were actually selected for spawning during <see cref="SelectSpawnMaps"/>.
    /// When <see cref="EventDisplayMapIds"/> is configured, the display map is restricted
    /// to the intersection of <see cref="EventDisplayMapIds"/> and the selected spawn maps,
    /// ensuring the announced map always has active monsters.
    /// Falls back to the minimum map ID if no intersection exists or no display maps are configured.
    /// </summary>
    /// <param name="state">The current invasion state.</param>
    private void SelectDisplayMap(InvasionGameServerState state)
    {
        if (state.MapIds.Count == 0)
        {
            return;
        }

        var announcedMaps = this.GetAnnouncedMaps(state);
        if (announcedMaps.Count > 0)
        {
            state.SetAnnouncedMaps(announcedMaps);
            return;
        }

        if (this.EventDisplayMapIds is { Count: > 0 } displayMaps)
        {
            var eligible = state.MapIds
                .Where(displayMaps.Contains)
                .ToList();

            var mapId = eligible.Count switch
            {
                0 => state.MapIds.Min(),
                1 => eligible[0],
                _ => eligible[Rand.NextInt(0, eligible.Count)],
            };
            state.SetAnnouncedMaps([mapId]);
        }
        else
        {
            state.SetAnnouncedMaps([state.MapIds.Min()]);
        }
    }

    /// <summary>
    /// Gets the maps where the featured <see cref="AnnouncedMonsterId"/> actually spawns this run,
    /// so the broadcast names a map that really contains it. Returns an empty list when no announced
    /// monster is configured or it did not spawn, in which case the caller falls back to
    /// <see cref="EventDisplayMapIds"/>.
    /// </summary>
    /// <param name="state">The current invasion state.</param>
    private IReadOnlyList<ushort> GetAnnouncedMaps(InvasionGameServerState state)
    {
        if (this.AnnouncedMonsterId is not { } monsterId)
        {
            return [];
        }

        // RandomMap: the single chosen map was recorded in SelectedMaps during SelectSpawnMaps.
        if (state.SelectedMaps.TryGetValue(monsterId, out var selectedMapId))
        {
            return [selectedMapId];
        }

        // AllMaps: the monster spawns on every configured map, so name them all.
        var mob = this.GetActiveMobs(state.Context).FirstOrDefault(m => m.MonsterId == monsterId);
        return mob is { IsSpawnOnAllMaps: true, MapIds.Count: > 0 }
            ? mob.MapIds.ToArray()
            : [];
    }

    /// <summary>
    /// Gets the configured mobs which can be spawned: mobs of inactive monsters are left out,
    /// as well as the inactive maps (<see cref="GameMapDefinition.IsActive"/>) of the mobs.
    /// Mobs without any active map are left out, too.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The mobs which can be spawned.</returns>
    private IList<InvasionSpawnConfiguration> GetActiveMobs(IGameContext gameContext)
    {
        var gameConfiguration = gameContext.Configuration;
        return (this.Configuration?.Mobs ?? [])
            .Where(mob => !gameConfiguration.Monsters.Any(m => m.Number == mob.MonsterId && !m.IsActive))
            .Select(mob => new InvasionSpawnConfiguration(
                mob.MonsterId,
                mob.Count,
                mob.MapIds.Where(mapId => gameConfiguration.Maps.Any(m => m.Number == mapId && m.IsActive)).ToList(),
                mob.MapStrategy,
                mob.X,
                mob.Y,
                mob.AnnounceDeath))
            .Where(mob => mob.MapIds.Count > 0)
            .ToList();
    }

    private bool IsPlayerOnRelevantMap(Player player, InvasionGameServerState state)
        => state.MapId.HasValue
           && player.CurrentMap is { } map
           && !player.PlayerState.CurrentState.IsDisconnectedOrFinished()
           && map.MapId == state.MapId.Value
           && (this.EventDisplayMapIds is null || this.EventDisplayMapIds.Contains(state.MapId.Value));

    private async Task TrySendMapEventStateUpdateAsync(Player player, InvasionGameServerState state)
    {
        if (this.EventType is null || !this.IsPlayerOnRelevantMap(player, state))
        {
            return;
        }

        try
        {
            var enabled = state.State != PeriodicTaskState.NotStarted;
            await player.InvokeViewPlugInAsync<IMapEventStateUpdatePlugIn>(p => p.UpdateStateAsync(enabled, this.EventType.Value)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            player.Logger.LogDebug(
                ex,
                "Unexpected error sending map event state update, event type: {MapEventType}",
                this.EventType);
        }
    }

    private void AttachDeathBroadcast(Monster monster, InvasionGameServerState state)
    {
        var context = state.Context;
        void Handler(object? sender, DeathInformation e)
        {
            if (sender is Monster m)
            {
                m.Died -= Handler;
                var mapDefinition = m.CurrentMap?.Definition;
                _ = Task.Run(() => BroadcastMonsterDeathAsync(m, mapDefinition, e, context));
            }
        }

        monster.Died += Handler;
    }
}
