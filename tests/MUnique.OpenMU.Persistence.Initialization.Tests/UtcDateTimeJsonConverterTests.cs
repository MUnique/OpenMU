// <copyright file="UtcDateTimeJsonConverterTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Text.Json;
using MUnique.OpenMU.Persistence.EntityFramework.Json;

/// <summary>
/// Tests for the <see cref="UtcDateTimeJsonConverter"/>.
/// </summary>
[TestFixture]
internal class UtcDateTimeJsonConverterTests
{
    private readonly JsonSerializerOptions _options = new() { Converters = { new UtcDateTimeJsonConverter() } };

    /// <summary>
    /// Tests that a timestamp is read as UTC, whatever its offset and the time zone of the server is.
    /// </summary>
    /// <param name="json">The timestamp as postgres provides it.</param>
    [TestCase("\"2030-01-02T03:04:05.123456+00:00\"")]
    [TestCase("\"2030-01-02T05:04:05.123456+02:00\"")]
    [TestCase("\"2030-01-01T22:04:05.123456-05:00\"")]
    public void ReadsTimestampAsUtc(string json)
    {
        var result = JsonSerializer.Deserialize<DateTime>(json, this._options);

        Assert.That(result, Is.EqualTo(new DateTime(2030, 1, 2, 3, 4, 5, 123, 456, DateTimeKind.Utc)));
        Assert.That(result.Kind, Is.EqualTo(DateTimeKind.Utc));
    }

    /// <summary>
    /// Tests that an optional timestamp can be missing.
    /// </summary>
    [Test]
    public void ReadsMissingTimestamp()
    {
        Assert.That(JsonSerializer.Deserialize<DateTime?>("null", this._options), Is.Null);
    }
}
