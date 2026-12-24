// <copyright file="CsvText.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>Writes values which may come from players into CSV files.</summary>
internal static class CsvText
{
    /// <summary>Escapes a value, so that a spreadsheet neither splits it nor runs it as a formula.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The escaped field.</returns>
    internal static string Escape(string? value)
    {
        value ??= string.Empty;
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]))
        {
            value = "'" + value;
        }

        return value.AsSpan().IndexOfAny(",\"\r\n") < 0 ? value : $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
