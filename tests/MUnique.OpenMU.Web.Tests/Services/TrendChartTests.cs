// <copyright file="TrendChartTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Services;

using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>Tests of the <see cref="TrendChart"/>.</summary>
[TestFixture]
public sealed class TrendChartTests
{
    /// <summary>The ticks are round numbers which enclose all values, also for constant and very big values.</summary>
    /// <param name="low">The lowest value.</param>
    /// <param name="high">The highest value.</param>
    /// <param name="expectedStep">The expected distance between two ticks.</param>
    [TestCase(0, 0, 1)]
    [TestCase(97, 103, 1)]
    [TestCase(0, 100, 50)]
    [TestCase(1_234_567, 9_876_543, 5_000_000)]
    [TestCase(0, long.MaxValue / 2, 2_000_000_000_000_000_000)]
    public void TicksEncloseValues(long low, long high, long expectedStep)
    {
        var chart = TrendChart.Create([(new DateOnly(2026, 1, 1), low), (new DateOnly(2026, 1, 2), high)])!;
        Assert.That(chart.Ticks[1].Value - chart.Ticks[0].Value, Is.EqualTo(expectedStep));
        Assert.That(chart.Ticks[0].Value, Is.LessThanOrEqualTo(low));
        Assert.That(chart.Ticks[^1].Value, Is.GreaterThanOrEqualTo(high));
        Assert.That(chart.Ticks, Has.Count.InRange(2, 7));
        Assert.That(chart.Points.Select(point => point.Y), Is.All.InRange(0, 100));
    }

    /// <summary>Days without a sample keep their place on the x-axis.</summary>
    [Test]
    public void MissingDaysLeaveGaps()
    {
        var chart = TrendChart.Create([(new DateOnly(2026, 1, 1), 1), (new DateOnly(2026, 1, 2), 2), (new DateOnly(2026, 1, 11), 3)])!;
        Assert.That(chart.Points.Select(point => point.X), Is.EqualTo(new[] { 0, 10, 100 }));
        Assert.That(TrendChart.Create([(new DateOnly(2026, 1, 1), 1)]), Is.Null);
    }
}
