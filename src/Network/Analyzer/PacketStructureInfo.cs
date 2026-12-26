// <copyright file="PacketStructureInfo.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Network.Analyzer;

/// <summary>
/// The structure of an analyzed packet: which bytes belong to the header and to which field.
/// </summary>
/// <param name="Caption">The caption of the packet definition.</param>
/// <param name="HeaderLength">The number of bytes of the header, including the code and the sub code.</param>
/// <param name="Fields">The fields of the packet, in the order of their definition.</param>
public sealed record PacketStructureInfo(string Caption, int HeaderLength, IReadOnlyList<PacketFieldInfo> Fields);
