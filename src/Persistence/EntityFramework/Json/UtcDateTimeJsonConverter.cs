// <copyright file="UtcDateTimeJsonConverter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Json;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// This converter reads a postgres timestamp as UTC, like Entity Framework does.
/// Postgres provides it with an offset, e.g. "2030-01-02T03:04:05+00:00", which the default converter converts to the
/// local time of the server. The game logic compares it with <see cref="DateTime.UtcNow"/>, and it couldn't be saved again.
/// </summary>
public class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }

    /// <inheritdoc />
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.GetDateTimeOffset().UtcDateTime;
    }
}
