// <copyright file="PlugInDataRegistrySnapshot.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// A snapshot of the loaded registry entries.
/// </summary>
/// <param name="Installations">The installation entries.</param>
/// <param name="Ownership">The ownership entries.</param>
internal sealed record PlugInDataRegistrySnapshot(
    IReadOnlyList<PlugInDataInstallation> Installations,
    IReadOnlyList<PlugInDataOwnership> Ownership);
