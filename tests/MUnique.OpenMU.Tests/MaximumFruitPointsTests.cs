// <copyright file="MaximumFruitPointsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests the calculation of the maximum fruit points of a character.
/// </summary>
[TestFixture]
public class MaximumFruitPointsTests
{
    /// <summary>
    /// Verifies that the points grow until level 400, and that the levels outside of that range have valid values, too.
    /// </summary>
    /// <param name="strategy">The strategy of the character class.</param>
    /// <param name="level">The level of the character.</param>
    /// <param name="expected">The expected maximum fruit points.</param>
    [TestCase(FruitCalculationStrategy.Default, 0, 2)]
    [TestCase(FruitCalculationStrategy.Default, 1, 2)]
    [TestCase(FruitCalculationStrategy.Default, 400, 127)]
    [TestCase(FruitCalculationStrategy.Default, 401, 127)]
    [TestCase(FruitCalculationStrategy.MagicGladiator, 400, 100)]
    [TestCase(FruitCalculationStrategy.MagicGladiator, 1000, 100)]
    [TestCase(FruitCalculationStrategy.DarkLord, 400, 115)]
    [TestCase(FruitCalculationStrategy.DarkLord, 1000, 115)]
    public void MaximumFruitPoints(FruitCalculationStrategy strategy, int level, int expected)
    {
        var character = new Mock<Character>();
        character.SetupAllProperties();
        character.Setup(c => c.Attributes).Returns(new List<StatAttribute> { new(Stats.Level, level) });
        character.Object.CharacterClass = new CharacterClass { FruitCalculation = strategy };

        Assert.That(character.Object.GetMaximumFruitPoints(), Is.EqualTo(expected));
    }
}
