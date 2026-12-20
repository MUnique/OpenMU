// <copyright file="PlugInDataFormatting.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components;

using System.Globalization;

/// <summary>
/// Formats values of the plug-in data tables.
/// </summary>
internal static class PlugInDataFormatting
{
    /// <summary>
    /// Formats the counts of owned rows by entity type.
    /// </summary>
    /// <param name="rowCounts">The counts of owned rows by entity type.</param>
    /// <returns>The formatted counts.</returns>
    public static string FormatRowCounts(IReadOnlyDictionary<string, int> rowCounts)
    {
        return string.Join(", ", rowCounts.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}: {pair.Value}"));
    }

    /// <summary>
    /// Formats a timestamp in local time.
    /// </summary>
    /// <param name="timestamp">The timestamp.</param>
    /// <returns>The formatted timestamp.</returns>
    public static string FormatTimestamp(DateTime timestamp)
    {
        return timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
