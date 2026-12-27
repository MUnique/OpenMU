// <copyright file="KalimaGate.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.Pathfinding;
using MonsterSpawnArea = MUnique.OpenMU.Persistence.BasicModel.MonsterSpawnArea;

/// <summary>
/// Opens a gate to Kalima, as the lost map and the kalima ticket do.
/// </summary>
internal static class KalimaGate
{
    /// <summary>
    /// The minimum duration of a gate. It checks every second if players can be warped, so a lower one makes no sense.
    /// </summary>
    private static readonly TimeSpan MinimumGateDuration = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The maximum duration of a gate. A higher configured value is most likely a mistake.
    /// </summary>
    private static readonly TimeSpan MaximumGateDuration = TimeSpan.FromDays(1);

    /// <summary>
    /// Gets the highest level of Kalima.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The highest level of Kalima.</returns>
    public static int GetMaximumLevel(IGameContext gameContext) => KalimaGateFeaturePlugIn.GetActiveConfiguration(gameContext).Levels.Count;

    /// <summary>
    /// Gets the level of Kalima of the specified map.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <param name="mapNumber">The map number.</param>
    /// <returns>The level of Kalima, beginning with 1, or 0 if the map is no Kalima map.</returns>
    public static int GetLevel(IGameContext gameContext, int mapNumber)
    {
        var levels = KalimaGateFeaturePlugIn.GetActiveConfiguration(gameContext).Levels;
        for (var index = 0; index < levels.Count; index++)
        {
            if (levels[index].MapNumber == mapNumber)
            {
                return index + 1;
            }
        }

        return 0;
    }

    /// <summary>
    /// Opens a gate to the specified level of Kalima at the target coordinates, which the player and its party can pass.
    /// The player gets a message, when it's not possible.
    /// </summary>
    /// <param name="player">The player who opens the gate.</param>
    /// <param name="kalimaLevel">The level of Kalima, from 1 to the result of <see cref="GetMaximumLevel"/>.</param>
    /// <param name="target">The coordinates of the gate.</param>
    /// <param name="warpDelay">The delay after which the gate starts to warp players.</param>
    /// <returns><c>true</c>, if the gate was opened.</returns>
    public static async ValueTask<bool> TryOpenAsync(Player player, int kalimaLevel, Point target, TimeSpan warpDelay = default)
    {
        if (player.CurrentMap is not { } currentMap)
        {
            return false;
        }

        if (player.CurrentMiniGame is not null)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.NoKalimaGateOnEventMap)).ConfigureAwait(false);
            return false;
        }

        if (player.IsAtSafezone() || currentMap.Terrain.SafezoneMap[target.X, target.Y])
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.NoKalimaGateInSafezone)).ConfigureAwait(false);
            return false;
        }

        var configuration = KalimaGateFeaturePlugIn.GetActiveConfiguration(player.GameContext);
        var level = configuration.Levels[kalimaLevel - 1];
        var gateNpcDef = player.GameContext.Configuration.Monsters.FirstOrDefault(def => def.Number == level.GateNpcNumber);
        if (gateNpcDef is null)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.UndefinedGateNpc)).ConfigureAwait(false);
            return false;
        }

        var spawnArea = new MonsterSpawnArea
        {
            Direction = Direction.West,
            Quantity = 1,
            MonsterDefinition = gateNpcDef,
            SpawnTrigger = SpawnTrigger.ManuallyForEvent,
            X1 = target.X,
            X2 = target.X,
            Y1 = target.Y,
            Y2 = target.Y,
        };

        var targetGate = player.GameContext.Configuration.Maps.FirstOrDefault(g => g.Number == level.MapNumber)?.ExitGates.FirstOrDefault();
        if (targetGate is null)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.KalimaEntranceNotFound)).ConfigureAwait(false);
            return false;
        }

        // It's limited to a valid range, so that a wrong value neither prevents the gate from opening, nor from closing.
        var gateDuration = TimeSpan.FromTicks(Math.Clamp(configuration.GateDuration.Ticks, MinimumGateDuration.Ticks, MaximumGateDuration.Ticks));
        var gate = new GateNpc(spawnArea, gateNpcDef, currentMap, player, targetGate, gateDuration, warpDelay);
        gate.Initialize();
        await currentMap.AddAsync(gate).ConfigureAwait(false);
        return true;
    }
}
