// <copyright file="SpawnRules.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.NPC;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The rules which decide where a monster or NPC can spawn.
/// </summary>
public static class SpawnRules
{
    /// <summary>
    /// Determines whether a kind of NPC can spawn in a safezone.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns><c>true</c>, if it can.</returns>
    public static bool CanSpawnInSafezone(NpcObjectKind kind) => kind is not (NpcObjectKind.Monster or NpcObjectKind.Trap);

    /// <summary>
    /// Determines whether a kind of NPC can spawn at a point.
    /// </summary>
    /// <param name="terrain">The terrain of the map.</param>
    /// <param name="kind">The kind of NPC.</param>
    /// <param name="isSafezoneAllowed">If set to <c>true</c>, it can spawn in a safezone.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <returns><c>true</c>, if it can spawn there.</returns>
    public static bool IsValidSpawnPoint(GameMapTerrain terrain, NpcObjectKind kind, bool isSafezoneAllowed, byte x, byte y)
    {
        var canWalk = kind is NpcObjectKind.Monster or NpcObjectKind.Guard;
        return (isSafezoneAllowed || !terrain.SafezoneMap[x, y]) && (!canWalk || terrain.WalkMap[x, y]);
    }

    /// <summary>
    /// Counts the points of a spawn area.
    /// </summary>
    /// <param name="terrain">The terrain of the map.</param>
    /// <param name="kind">The kind of NPC.</param>
    /// <param name="x1">The first x coordinate.</param>
    /// <param name="y1">The first y coordinate.</param>
    /// <param name="x2">The second x coordinate.</param>
    /// <param name="y2">The second y coordinate.</param>
    /// <returns>The number of points, and how many of them can be used.</returns>
    public static (int Total, int Usable) CountPoints(GameMapTerrain terrain, NpcObjectKind kind, byte x1, byte y1, byte x2, byte y2)
    {
        var isSafezoneAllowed = CanSpawnInSafezone(kind);
        var total = 0;
        var usable = 0;
        for (int x = Math.Min(x1, x2); x <= Math.Max(x1, x2); x++)
        {
            for (int y = Math.Min(y1, y2); y <= Math.Max(y1, y2); y++)
            {
                total++;
                if (IsValidSpawnPoint(terrain, kind, isSafezoneAllowed, (byte)x, (byte)y))
                {
                    usable++;
                }
            }
        }

        return (total, usable);
    }
}
