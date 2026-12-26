// <copyright file="PlugInDataStatus.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// Describes the installed data of a plug-in with the counts of its owned rows by entity type.
/// </summary>
/// <param name="PlugInId">The identifier of the plug-in.</param>
/// <param name="Name">The name of the plug-in at the time of the installation.</param>
/// <param name="DataVersion">The installed data version.</param>
/// <param name="InstalledAt">The date and time of the last installation or update.</param>
/// <param name="RowCounts">The number of owned rows by entity type name.</param>
public sealed record PlugInDataStatus(
    Guid PlugInId,
    string Name,
    int DataVersion,
    DateTime InstalledAt,
    IReadOnlyDictionary<string, int> RowCounts);
