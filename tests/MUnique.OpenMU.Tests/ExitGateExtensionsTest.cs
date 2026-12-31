// <copyright file="ExitGateExtensionsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests the placement-specific landing-point contract of exit gates.
/// </summary>
[TestFixture]
public class ExitGateExtensionsTest
{
    /// <summary>
    /// The possible points must preserve the existing random-placement bounds without defining how other
    /// consumers interpret the gate rectangle.
    /// </summary>
    [Test]
    public void PossibleLandingPointsMatchRandomPlacementBounds()
    {
        var gate = CreateGate(10, 20, 12, 22);
        var expected = new[]
        {
            new Point(10, 20),
            new Point(10, 21),
            new Point(11, 20),
            new Point(11, 21),
        };

        Assert.That(gate.GetPossibleLandingPoints(), Is.EquivalentTo(expected));
    }

    /// <summary>
    /// Equal bounds describe one landing coordinate, including at the edge of the byte coordinate range.
    /// </summary>
    [Test]
    public void PossibleLandingPointsSupportSinglePointGateAtMapEdge()
    {
        var gate = CreateGate(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);

        Assert.That(gate.GetPossibleLandingPoints(), Is.EqualTo(new[] { new Point(byte.MaxValue, byte.MaxValue) }));
        Assert.That(gate.GetRandomPoint(new ScriptedRandomizer().EnqueueIntegers(0)), Is.EqualTo(new Point(byte.MaxValue, byte.MaxValue)));
    }

    /// <summary>
    /// Invalid reversed bounds must not be silently normalized into a different landing area.
    /// </summary>
    [Test]
    public void PossibleLandingPointsRejectReversedBounds()
    {
        var gate = CreateGate(12, 22, 10, 20);

        Assert.That(() => gate.GetPossibleLandingPoints().ToList(), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    /// <summary>
    /// Random gate placement and possible-point enumeration must use the same coordinate domain.
    /// </summary>
    [Test]
    public void RandomPointAlwaysBelongsToPossibleLandingPoints()
    {
        var gate = CreateGate(10, 20, 13, 23);
        var possiblePoints = gate.GetPossibleLandingPoints().ToList();
        var randomizer = new ScriptedRandomizer().EnqueueIntegers(Enumerable.Range(0, possiblePoints.Count).ToArray());

        var chosen = Enumerable.Range(0, possiblePoints.Count).Select(_ => gate.GetRandomPoint(randomizer));

        Assert.That(chosen, Is.EqualTo(possiblePoints));
    }

    /// <summary>
    /// Tests that a random point is never a blocked one, as long as the gate has a walkable one.
    /// </summary>
    [Test]
    public void RandomPointIsWalkable()
    {
        var gate = CreateGate(10, 20, 13, 23);
        var walkablePoints = new[] { new Point(10, 22), new Point(12, 20) };
        gate.Map = CreateMap(gate.GetPossibleLandingPoints().Except(walkablePoints));
        var randomizer = new ScriptedRandomizer().EnqueueIntegers(0, 1);

        Assert.That(walkablePoints.Select(_ => gate.GetRandomPoint(randomizer)), Is.EqualTo(walkablePoints));
    }

    /// <summary>
    /// Tests that a gate without any walkable point still gives one of its points.
    /// </summary>
    [Test]
    public void RandomPointOfBlockedGateBelongsToGate()
    {
        var gate = CreateGate(10, 20, 13, 23);
        var possiblePoints = gate.GetPossibleLandingPoints().ToList();
        gate.Map = CreateMap(possiblePoints);
        var randomizer = new ScriptedRandomizer().EnqueueIntegers(0, possiblePoints.Count - 1);

        Assert.That(new[] { gate.GetRandomPoint(randomizer), gate.GetRandomPoint(randomizer) }, Is.EqualTo(new[] { possiblePoints[0], possiblePoints[^1] }));
    }

    private static GameMapDefinition CreateMap(IEnumerable<Point> blockedPoints)
    {
        var terrainData = new byte[3 + (256 * 256)];
        foreach (var point in blockedPoints)
        {
            terrainData[3 + (point.Y * 256) + point.X] = (byte)TerrainAttributeType.Blocked;
        }

        return new MUnique.OpenMU.Persistence.BasicModel.GameMapDefinition { TerrainData = terrainData };
    }

    private static DataModel.Configuration.ExitGate CreateGate(byte x1, byte y1, byte x2, byte y2)
    {
        return new MUnique.OpenMU.Persistence.BasicModel.ExitGate
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
        };
    }
}
