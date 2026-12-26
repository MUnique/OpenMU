// <copyright file="ChanceFormatTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using System.Globalization;
using MUnique.OpenMU.Web.AdminPanel.Components.ItemDrops;

/// <summary>
/// Tests that chances aren't rounded to something certain or impossible.
/// </summary>
[TestFixture]
public class ChanceFormatTests
{
    /// <summary>
    /// Only a certain drop is shown as 100 %, and only an impossible one as 0 %.
    /// </summary>
    /// <param name="chance">The chance.</param>
    /// <param name="expected">The expected text.</param>
    [TestCase(1.0, "100 %")]
    [TestCase(1.35, "135 %")]
    [TestCase(0.99999999, "> 99.99 %")]
    [TestCase(0.9999, "99.99 %")]
    [TestCase(0.25, "25 %")]
    [TestCase(0.00012, "0.012 %")]
    [TestCase(0.0000000001, "< 0.0001 %")]
    [TestCase(0.0, "0 %")]
    [TestCase(null, "–")]
    public void IsNotRoundedToCertainty(double? chance, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            Assert.That(ChanceFormat.ToPercent(chance), Is.EqualTo(expected));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
