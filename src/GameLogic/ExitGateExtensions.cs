// <copyright file="ExitGateExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Extensions for <see cref="ExitGate"/>.
/// </summary>
public static class ExitGateExtensions
{
    /// <summary>
    /// Gets a random point at the exit gate, on which a player can stand.
    /// </summary>
    /// <param name="gate">The gate.</param>
    /// <returns>The random point. It's only blocked, if the gate has no walkable point at all.</returns>
    /// <remarks>
    /// Some gates contain blocked points, e.g. the spawn gate of Lorencia. A player who is placed on one would be
    /// warped again as soon as the client loaded the map, see <see cref="PlayerMapTransitions"/>.
    /// The point is checked with the terrain of the map definition, because the map may not be running yet.
    /// This preserves the existing placement convention: differing upper bounds are exclusive, while
    /// equal lower and upper bounds describe one coordinate. Other gate operations, such as containment
    /// checks and terrain painting, treat the upper bounds as inclusive; this convention applies only
    /// to random placement.
    /// </remarks>
    public static Point GetRandomPoint(this ExitGate gate) => gate.GetRandomPoint(Rand.GetRandomizer());

    /// <summary>
    /// Gets a random point at the exit gate, on which a player can stand, using the specified randomizer.
    /// </summary>
    /// <param name="gate">The gate.</param>
    /// <param name="randomizer">The randomizer.</param>
    /// <returns>The random point. It's only blocked, if the gate has no walkable point at all.</returns>
    internal static Point GetRandomPoint(this ExitGate gate, IRandomizer randomizer)
    {
        var points = gate.GetPossibleLandingPoints().ToList();
        if (gate.Map?.TerrainData is { } terrainData)
        {
            var walkablePoints = points.Where(point => GameMapTerrain.IsWalkable(terrainData, point)).ToList();
            if (walkablePoints.Count > 0)
            {
                points = walkablePoints;
            }
        }

        return points[randomizer.NextInt(0, points.Count)];
    }

    /// <summary>
    /// Gets every coordinate which <see cref="GetRandomPoint(MUnique.OpenMU.DataModel.Configuration.ExitGate)"/> considers for the specified gate, including the blocked ones.
    /// </summary>
    /// <param name="gate">The gate.</param>
    /// <returns>The possible landing points.</returns>
    /// <remarks>
    /// This enumerates the placement domain of <see cref="GetRandomPoint(MUnique.OpenMU.DataModel.Configuration.ExitGate)"/>; it is not a general-purpose
    /// enumeration of the gate rectangle, whose upper bounds are treated as inclusive by other consumers.
    /// </remarks>
    internal static IEnumerable<Point> GetPossibleLandingPoints(this ExitGate gate)
    {
        var maxXExclusive = GetExclusiveUpperBound(gate.X1, gate.X2, nameof(gate.X2));
        var maxYExclusive = GetExclusiveUpperBound(gate.Y1, gate.Y2, nameof(gate.Y2));
        for (int x = gate.X1; x < maxXExclusive; x++)
        {
            for (int y = gate.Y1; y < maxYExclusive; y++)
            {
                yield return new Point((byte)x, (byte)y);
            }
        }
    }

    private static int GetExclusiveUpperBound(byte lowerBound, byte upperBound, string parameterName)
    {
        if (upperBound < lowerBound)
        {
            throw new ArgumentOutOfRangeException(parameterName, upperBound, "The upper gate bound must not be lower than its lower bound.");
        }

        return upperBound == lowerBound ? lowerBound + 1 : upperBound;
    }
}
