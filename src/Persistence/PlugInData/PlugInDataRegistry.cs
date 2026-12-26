// <copyright file="PlugInDataRegistry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Loads and updates the plug-in data registry rows.
/// </summary>
internal sealed class PlugInDataRegistry
{
    /// <summary>
    /// Counts the ownership entries of a plug-in by entity type.
    /// </summary>
    /// <param name="ownership">All ownership entries.</param>
    /// <param name="plugInId">The plug-in identifier.</param>
    /// <returns>The number of owned rows by entity type name.</returns>
    public static IReadOnlyDictionary<string, int> CountByEntityType(IEnumerable<PlugInDataOwnership> ownership, Guid plugInId)
    {
        return ownership
            .Where(entry => entry.PlugInId == plugInId)
            .GroupBy(entry => entry.EntityType)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
    }

    /// <summary>
    /// Loads the installations and ownership entries of the given context.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The registry snapshot.</returns>
    public async ValueTask<PlugInDataRegistrySnapshot> LoadAsync(IContext context, CancellationToken cancellationToken = default)
    {
        var installations = (await context.GetAsync<PlugInDataInstallation>(cancellationToken).ConfigureAwait(false)).ToList();
        var ownership = (await context.GetAsync<PlugInDataOwnership>(cancellationToken).ConfigureAwait(false)).ToList();
        return new PlugInDataRegistrySnapshot(installations, ownership);
    }

    /// <summary>
    /// Creates or updates the installation entry of a data source.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="installations">The loaded installation entries by plug-in identifier.</param>
    /// <param name="dataSource">The data source.</param>
    /// <param name="typeCatalog">The type catalog used for the display name.</param>
    /// <returns>The installation entry.</returns>
    public PlugInDataInstallation UpsertInstallation(
        IContext context,
        IDictionary<Guid, PlugInDataInstallation> installations,
        IPlugInDataSource dataSource,
        PlugInTypeCatalog typeCatalog)
    {
        if (!installations.TryGetValue(dataSource.PlugInId, out var entry))
        {
            entry = context.CreateNew<PlugInDataInstallation>();
            entry.PlugInId = dataSource.PlugInId;
            installations.Add(dataSource.PlugInId, entry);
        }

        entry.DataVersion = dataSource.DataVersion;
        entry.InstalledAt = DateTime.UtcNow;
        entry.Name = typeCatalog.GetPlugInName(dataSource.PlugInId);
        return entry;
    }
}
