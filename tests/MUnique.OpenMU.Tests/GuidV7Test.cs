// <copyright file="GuidV7Test.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.Persistence;

/// <summary>
/// Tests for the <see cref="GuidV7"/>.
/// </summary>
[TestFixture]
public class GuidV7Test
{
    /// <summary>
    /// Tests that the generated guids have the RFC 9562 variant and version 7.
    /// </summary>
    [Test]
    public void NewGuidHasRfcVariantAndVersion7()
    {
        for (var i = 0; i < 100; i++)
        {
            var guid = GuidV7.NewGuid();

            Assert.That(guid.Variant, Is.InRange(8, 0xB));
            Assert.That(guid.Version, Is.EqualTo(7));
        }
    }

    /// <summary>
    /// Tests that the generated guid starts with the unix timestamp in milliseconds, in big-endian order.
    /// </summary>
    [Test]
    public void NewGuidStartsWithTheBigEndianTimestamp()
    {
        var timestamp = DateTimeOffset.FromUnixTimeMilliseconds(0x0123456789AB);

        var guid = GuidV7.NewGuid(timestamp);

        Assert.That(guid.ToByteArray(bigEndian: true)[..6], Is.EqualTo(new byte[] { 0x01, 0x23, 0x45, 0x67, 0x89, 0xAB }));
    }
}
