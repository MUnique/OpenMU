// <copyright file="ChangeDiffRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components;

using System.Text.Json.Nodes;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// A changed value of a reviewed or audited change.
/// </summary>
/// <param name="Field">The caption of the field.</param>
/// <param name="Before">The value before the change.</param>
/// <param name="After">The value after the change.</param>
public sealed record ChangeDiffRow(string Field, string Before, string After)
{
    /// <summary>
    /// Creates the rows of the values which differ.
    /// </summary>
    /// <param name="change">The change, as returned by the operations.</param>
    /// <returns>The rows.</returns>
    public static IReadOnlyList<ChangeDiffRow> Create(JsonObject change)
    {
        var typeName = GetText(change["type"]);
        var type = typeName.Length == 0 ? null : typeof(GameConfiguration).Assembly.GetType($"{typeof(GameConfiguration).Namespace}.{typeName}");
        var before = new Dictionary<string, string>();
        var after = new Dictionary<string, string>();

        // A change of a single value has no field names, so its kind describes it.
        var name = GetText(change["kind"]);
        Flatten(change["before"], change["before"] is JsonValue ? name : string.Empty, before);
        Flatten(change["after"], change["after"] is JsonValue ? name : string.Empty, after);
        return before.Keys.Union(after.Keys)
            .Select(key => (Key: key, Before: before.GetValueOrDefault(key, string.Empty), After: after.GetValueOrDefault(key, string.Empty)))
            .Where(row => row.Before != row.After)
            .Select(row => new ChangeDiffRow(GetCaption(type, row.Key), row.Before, row.After))
            .ToList();
    }

    private static string GetCaption(Type? type, string key)
        => type?.GetProperty(key) is { } property ? type.GetPropertyCaption(property.Name) : key;

    private static string GetText(JsonNode? node) => node is JsonValue value ? value.ToString() : string.Empty;

    private static void Flatten(JsonNode? node, string path, Dictionary<string, string> values)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (key, value) in obj)
                {
                    Flatten(value, path.Length == 0 ? key : $"{path}.{key}", values);
                }

                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    Flatten(array[i], $"{path}[{i + 1}]", values);
                }

                break;
            case { } scalar:
                values[path] = scalar.ToString();
                break;
            default:
                // A missing value is shown as empty text.
                break;
        }
    }
}
