// <copyright file="GuidV7.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// A generator for version 7 GUIDs, as defined in RFC 9562 section 5.7. Layout:
/// The first 6 bytes are the unix timestamp in milliseconds, in big-endian order.
/// The 7th byte contains the version number (7) in the upper 4 bits.
/// The 9th byte contains the RFC 9562 variant (binary 10) in the upper 2 bits.
/// The rest is random.
/// </summary>
public static class GuidV7
{
    /// <summary>
    /// Creates a new random guid.
    /// </summary>
    /// <returns>The new guid.</returns>
    public static Guid NewGuid() => NewGuid(DateTimeOffset.UtcNow);

    /// <summary>
    /// Creates a new random guid for the specified date.
    /// </summary>
    /// <param name="dateTimeOffset">The date time offset which is the prefix of the id.</param>
    /// <returns>The new guid.</returns>
    public static Guid NewGuid(DateTimeOffset dateTimeOffset) => Guid.CreateVersion7(dateTimeOffset);
}