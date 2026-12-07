// <copyright file="PreCalculatedPathFinderTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Pathfinding.Tests;

using MUnique.OpenMU.Pathfinding.PreCalculation;

/// <summary>
/// Exercises the stored route table separately from its reconstruction, so either side can detect a broken contract.
/// </summary>
[TestFixture]
public class PreCalculatedPathFinderTest
{
    /// <summary>
    /// Every stored step must be the next tile from its key's start, including for adjacent destinations.
    /// </summary>
    [TestCase(101, 101)]
    [TestCase(104, 101)]
    public void PrecalculatedStepFollowsForwardRoute(byte endX, byte expectedX)
    {
        var (grid, walkMap) = CreateCorridor(100, 104, 100);
        var start = new Point(100, 100);
        var end = new Point(endX, 100);
        var paths = new PreCalculator().PreCalcuatePaths(grid, walkMap, 5);
        var entry = paths.Single(path => path.Combination == new PointCombination(start, end));

        Assert.That(entry.NextStep, Is.EqualTo(new Point(expectedX, 100)));
    }

    /// <summary>
    /// Reaching the destination must survive the absence of a further table entry.
    /// </summary>
    [Test]
    public void CorrectAdjacentTableReconstructsPath()
    {
        var start = new Point(100, 100);
        var end = new Point(101, 100);
        var finder = new PreCalculatedPathFinder([new PathInfo(new PointCombination(start, end), end)]);

        var result = finder.FindPath(start, end, new byte[256, 256], false);

        Assert.That(result, Is.EqualTo(new[] { new PathResultNode(end, start) }));
    }

    /// <summary>
    /// An incomplete route must not be returned as a successful path.
    /// </summary>
    [Test]
    public void MissingContinuationReturnsNull()
    {
        var start = new Point(100, 100);
        var next = new Point(101, 100);
        var end = new Point(104, 100);
        var finder = new PreCalculatedPathFinder([new PathInfo(new PointCombination(start, end), next)]);

        Assert.That(finder.FindPath(start, end, new byte[256, 256], false), Is.Null);
    }

    /// <summary>
    /// Precalculation and reconstruction must agree on every step of a route in either direction.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public void PrecalculatedCorridorMatchesDirectPath(bool reverse)
    {
        var (grid, walkMap) = CreateCorridor(100, 104, 100);
        var start = new Point(reverse ? (byte)104 : (byte)100, 100);
        var end = new Point(reverse ? (byte)100 : (byte)104, 100);
        var expected = new PathFinder(new FullGridNetwork(true)).FindPath(start, end, grid, false);
        var paths = new PreCalculator().PreCalcuatePaths(grid, walkMap, 5).ToArray();
        Assert.That(paths.Single(path => path.Combination == new PointCombination(new Point(103, 100), new Point(104, 100))).NextStep, Is.EqualTo(new Point(104, 100)));

        var actual = new PreCalculatedPathFinder(paths).FindPath(start, end, grid, false);

        Assert.That(actual, Is.EqualTo(expected));
    }

    /// <summary>
    /// The inclusive map boundary must be visited once without wrapping a coordinate counter back to zero.
    /// </summary>
    [TestCase(253, 100)]
    [TestCase(100, 255)]
    [TestCase(253, 255)]
    [Timeout(10000)]
    public void PrecalculationTerminatesAtMapBoundary(int firstX, byte y)
    {
        var (grid, walkMap) = CreateCorridor(firstX, firstX + 2, y);
        var start = new Point((byte)firstX, y);
        var end = new Point((byte)(firstX + 2), y);
        var paths = new PreCalculator().PreCalcuatePaths(grid, walkMap, 3).ToArray();

        Assert.That(paths.Single(path => path.Combination == new PointCombination(start, end)).NextStep, Is.EqualTo(new Point((byte)(firstX + 1), y)));
        Assert.That(new PreCalculatedPathFinder(paths).FindPath(start, end, grid, false), Has.Count.EqualTo(2));
    }

    private static (byte[,] Grid, bool[,] WalkMap) CreateCorridor(int firstX, int lastX, byte y)
    {
        var grid = new byte[256, 256];
        var walkMap = new bool[256, 256];
        for (var x = firstX; x <= lastX; x++)
        {
            grid[x, y] = 10;
            walkMap[x, y] = true;
        }

        return (grid, walkMap);
    }
}
