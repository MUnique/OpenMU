// <copyright file="PlugInDataOrphan.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// A plug-in data installation whose data source is not registered anymore.
/// </summary>
/// <param name="PlugInId">The identifier of the removed plug-in.</param>
/// <param name="Name">The saved name of the plug-in.</param>
/// <param name="DataVersion">The installed data version.</param>
/// <param name="InstalledAt">The date and time of the last installation or update.</param>
/// <param name="RowCounts">The number of owned rows by entity type name.</param>
public sealed record PlugInDataOrphan(
    Guid PlugInId,
    string Name,
    int DataVersion,
    DateTime InstalledAt,
    IReadOnlyDictionary<string, int> RowCounts);
