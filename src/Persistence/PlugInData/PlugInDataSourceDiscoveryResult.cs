// <copyright file="PlugInDataSourceDiscoveryResult.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// The result of a plug-in data source discovery.
/// </summary>
/// <param name="DataSources">The discovered data sources.</param>
/// <param name="FailedExternalAssemblies">The external assemblies which could not be loaded.</param>
public sealed record PlugInDataSourceDiscoveryResult(
    IReadOnlyList<IPlugInDataSource> DataSources,
    IReadOnlyList<string> FailedExternalAssemblies);
