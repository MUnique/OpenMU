// <copyright file="TrendChart.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Globalization;

/// <summary>The data of a line chart of daily values, which is drawn as SVG.</summary>
/// <param name="Points">The points, ordered by their date.</param>
/// <param name="Ticks">The values of the y-axis, starting with the lowest one.</param>
public sealed record TrendChart(IReadOnlyList<TrendChartPoint> Points, IReadOnlyList<TrendChartTick> Ticks)
{
    /// <summary>The number of intervals between the ticks which is aimed for.</summary>
    private const int Intervals = 4;

    /// <summary>Gets the points of the line, in the format of the SVG points attribute.</summary>
    public string LinePoints => string.Join(' ', this.Points.Select(point => string.Create(CultureInfo.InvariantCulture, $"{point.X:0.##},{point.Y:0.##}")));

    /// <summary>Creates the chart.</summary>
    /// <param name="values">The values, ordered by their date.</param>
    /// <returns>The chart; or <c>null</c>, if there are not enough values to draw a line.</returns>
    public static TrendChart? Create(IReadOnlyList<(DateOnly Date, long Value)> values)
    {
        if (values.Count < 2)
        {
            return null;
        }

        var low = values.Min(value => value.Value);
        var high = values.Max(value => value.Value);
        var step = GetStep(high - low);
        var bottom = (decimal)(low / step) * step;
        var top = bottom + step;
        while (top < high)
        {
            top += step;
        }

        var first = values[0].Date.DayNumber;
        var days = values[^1].Date.DayNumber - first;
        var ticks = new List<TrendChartTick>();
        for (var tick = bottom; tick <= top; tick += step)
        {
            ticks.Add(new TrendChartTick((long)tick, GetY(tick)));
        }

        return new TrendChart(values.Select(value => new TrendChartPoint(value.Date, value.Value, (value.Date.DayNumber - first) * 100.0 / days, GetY(value.Value))).ToList(), ticks);

        double GetY(decimal value) => (double)(100 - ((value - bottom) * 100 / (top - bottom)));
    }

    /// <summary>Gets a round number (1, 2 or 5, times a power of ten) as distance between two ticks.</summary>
    private static long GetStep(long range)
    {
        var step = Math.Max(1, range / Intervals);
        var power = (long)Math.Pow(10, Math.Floor(Math.Log10(step)));
        return (step / power) switch
        {
            < 2 when step == power => power,
            < 2 => 2 * power,
            < 5 => 5 * power,
            _ => 10 * power,
        };
    }
}
