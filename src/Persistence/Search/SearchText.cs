// <copyright file="SearchText.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Search;

using System.Text;

/// <summary>Compares names regardless of their case and accents.</summary>
public static class SearchText
{
    private const char FirstAccent = '\u0300';
    private const char LastAccent = '\u036F';

    /// <summary>Removes the accents and upper case letters of a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The comparable text.</returns>
    public static string Fold(string? text) => RemoveAccents(text).ToLowerInvariant();

    /// <summary>Removes the accents of a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without accents.</returns>
    public static string RemoveAccents(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (Ascii.IsValid(text))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (character is < FirstAccent or > LastAccent)
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }
}
