// <copyright file="PacketFieldInfo.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Network.Analyzer;

/// <summary>
/// A field of an analyzed packet, together with the range of bytes it was read from.
/// </summary>
/// <param name="Name">The name of the field. The fields of structure array elements are prefixed
/// with the array name and the element index, e.g. <c>Servers[1].ServerId</c>.</param>
/// <param name="Offset">The offset of the first byte of the field in the packet.</param>
/// <param name="Length">The number of bytes of the field which are present in the packet.
/// It's <c>0</c> when the packet is too short to contain the field.</param>
/// <param name="Value">The extracted value, or the error message when it couldn't be extracted.</param>
/// <remarks>
/// Fields of less than 8 bits share their byte with other fields, so the ranges of fields can overlap.
/// </remarks>
public sealed record PacketFieldInfo(string Name, int Offset, int Length, string Value);
