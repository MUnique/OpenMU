// <copyright file="ChanceFormat.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.ItemDrops;

using System.Globalization;

/// <summary>
/// Formats chances in a way that a chance which isn't certain is never shown as 100 %, and a possible one never as 0 %.
/// </summary>
internal static class ChanceFormat
{
    private const double HighestShown = 0.9999;
    private const double LowestShown = 0.000001;

    /// <summary>
    /// Formats a chance as percentage.
    /// </summary>
    /// <param name="chance">The chance, from 0 to 1. A sum of chances can be higher, which is shown as it is.</param>
    /// <returns>The text; a dash, if there is no chance.</returns>
    public static string ToPercent(double? chance) => chance switch
    {
        null => "–",
        <= 0 => "0 %",
        >= 1 => $"{FormatNumber(chance.Value, "0.##")} %",
        > HighestShown => $"> {FormatNumber(HighestShown, "0.##")} %",
        < LowestShown => $"< {FormatNumber(LowestShown, "0.####")} %",
        >= 0.01 => $"{FormatNumber(chance.Value, "0.##")} %",
        _ => $"{FormatNumber(chance.Value, "0.####")} %",
    };

    /// <summary>
    /// Formats a low chance as the average number of attempts, e.g. "1 : 2,000".
    /// </summary>
    /// <param name="chance">The chance, from 0 to 1.</param>
    /// <returns>The text; <c>null</c>, if the chance is too high for it to be helpful.</returns>
    public static string? ToRatio(double? chance)
        => chance is > 0 and < 0.1 ? string.Create(CultureInfo.CurrentCulture, $"1 : {1.0 / chance.Value:N0}") : null;

    private static string FormatNumber(double chance, string format) => (chance * 100.0).ToString(format, CultureInfo.CurrentCulture);
}
