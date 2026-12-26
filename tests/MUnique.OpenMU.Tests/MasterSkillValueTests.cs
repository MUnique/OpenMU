// <copyright file="MasterSkillValueTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests the calculation of the values of master skills.
/// </summary>
[TestFixture]
public class MasterSkillValueTests
{
    /// <summary>
    /// Verifies that skills which share a formula, but have different maximum levels, get their values
    /// independent of the order in which they are calculated.
    /// </summary>
    [Test]
    public void SkillsWithSameFormulaAndDifferentMaximumLevels()
    {
        // The formula must not be used by other tests, because the values are cached.
        const string formula = "level * 3 + 0.25";
        var lowMaximum = CreateSkillEntry(formula, 10, 10);
        var highMaximum = CreateSkillEntry(formula, 20, 20);

        Assert.That(lowMaximum.CalculateValue(), Is.EqualTo(30.25f));
        Assert.That(highMaximum.CalculateValue(), Is.EqualTo(60.25f));
        Assert.That(lowMaximum.CalculateValue(), Is.EqualTo(30.25f));
    }

    private static SkillEntry CreateSkillEntry(string formula, byte maximumLevel, int level)
    {
        return new SkillEntry
        {
            Level = level,
            Skill = new Skill
            {
                MasterDefinition = new MasterSkillDefinition { ValueFormula = formula, MaximumLevel = maximumLevel },
            },
        };
    }
}
