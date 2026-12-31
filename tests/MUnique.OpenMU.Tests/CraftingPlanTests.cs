// <copyright file="CraftingPlanTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Tests the planned number of crafting attempts.
/// </summary>
[TestFixture]
public class CraftingPlanTests
{
    /// <summary>
    /// The planned attempts are the lowest number which reaches the probability.
    /// </summary>
    /// <param name="percent">The success rate.</param>
    /// <param name="probability">The probability.</param>
    /// <param name="expected">The expected number of attempts.</param>
    [TestCase(49, 0.5, 1)]
    [TestCase(49, 0.75, 2)]
    [TestCase(49, 0.76, 3)]
    [TestCase(100, 0.99, 1)]
    [TestCase(0, 0.5, null)]
    public void CalculatesAttempts(int percent, double probability, int? expected)
        => Assert.That(CraftingPlan.Create(percent).GetAttempts(probability), Is.EqualTo(expected));

    /// <summary>
    /// The used chance is the one of the random number generator.
    /// </summary>
    /// <param name="percent">The success rate.</param>
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(50)]
    [TestCase(99)]
    [TestCase(100)]
    public void ChanceMatchesRandomNumbers(int percent)
    {
        const int samples = 200_000;
        const int seed = 42;
        var chance = Rand.GetChance(percent);
        int successes;
        Rand.UseSeed(seed);
        try
        {
            successes = Enumerable.Range(0, samples).Count(_ => Rand.NextRandomBool(percent));
        }
        finally
        {
            Rand.UseSeed(null);
        }

        Assert.That((double)successes / samples, Is.EqualTo(chance).Within((6 * Math.Sqrt(chance * (1 - chance) / samples)) + 1e-9));
    }
}
