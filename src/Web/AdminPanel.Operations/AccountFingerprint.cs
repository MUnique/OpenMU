// <copyright file="AccountFingerprint.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Json;

/// <summary>Calculates a fingerprint of all saved data of an account, to notice changes by others.</summary>
internal static class AccountFingerprint
{
    /// <summary>Calculates the fingerprint.</summary>
    /// <param name="account">The completely loaded account.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The fingerprint, which doesn't depend on the order in which the database returned the rows.</returns>
    internal static async ValueTask<string> CreateAsync(Account account, CancellationToken cancellationToken)
    {
        if (account is not IConvertibleTo<Persistence.BasicModel.Account> convertible)
        {
            throw new NotSupportedException($"The type {account.GetType()} can't be serialized.");
        }

        var json = await convertible.Convert().ToJsonAsync(cancellationToken).ConfigureAwait(false);
        var objects = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var root = Normalize(JsonNode.Parse(json), objects);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root + JsonSerializer.Serialize(objects))));
    }

    /// <summary>
    /// Replaces identified objects by their identifier and sorts the lists. The serializer writes an object where it
    /// occurs first, which depends on the order of the rows.
    /// </summary>
    private static string Normalize(JsonNode? node, IDictionary<string, string> objects)
    {
        switch (node)
        {
            case null:
                return "null";
            case JsonArray array:
                return $"[{string.Join(',', array.Select(n => Normalize(n, objects)).Order(StringComparer.Ordinal))}]";
            case JsonObject obj when obj.TryGetPropertyValue("$ref", out var reference):
                return $"#{reference}";
            case JsonObject obj when obj.TryGetPropertyValue("$values", out var values):
                return Normalize(values, objects);
            case JsonObject obj:
                var content = $"{{{string.Join(',', obj.Where(p => p.Key != "$id").Select(p => $"{p.Key}:{Normalize(p.Value, objects)}"))}}}";
                if (obj["$id"]?.GetValue<string>() is { } id && Guid.TryParse(id, out _))
                {
                    objects[id] = content;
                    return $"#{id}";
                }

                return content;
            default:
                return node.ToJsonString();
        }
    }
}
