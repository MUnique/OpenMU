// <copyright file="PlugInDataService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Installs, resets and deletes the configuration data of plug-ins, and lists orphaned data.
/// </summary>
public sealed class PlugInDataService
{
    private readonly IPersistenceContextProvider _contextProvider;
    private readonly IReadOnlyDictionary<Guid, IPlugInDataSource> _dataSources;
    private readonly IReadOnlyCollection<string> _failedExternalAssemblies;
    private readonly ILogger<PlugInDataService> _logger;
    private readonly PlugInTypeCatalog _typeCatalog;
    private readonly PlugInDataRegistry _registry;
    private readonly PlugInDataCleanup _cleanup;
    private readonly PlugInConfigurationReset _configurationReset;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataService"/> class.
    /// </summary>
    /// <param name="contextProvider">The persistence context provider.</param>
    /// <param name="dataSources">The known data sources.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="configurationDefaults">Creates the default custom configurations of plug-ins.</param>
    /// <param name="typeCatalog">The catalog used to resolve plug-in types.</param>
    /// <param name="failedExternalAssemblies">
    /// The external plug-in assemblies which could not be loaded during discovery. Orphan deletion is blocked while any
    /// assembly failed, because the data of its plug-in would look orphaned.
    /// </param>
    public PlugInDataService(
        IPersistenceContextProvider contextProvider,
        IEnumerable<IPlugInDataSource> dataSources,
        ILogger<PlugInDataService>? logger = null,
        IPlugInConfigurationDefaults? configurationDefaults = null,
        PlugInTypeCatalog? typeCatalog = null,
        IReadOnlyCollection<string>? failedExternalAssemblies = null)
    {
        this._contextProvider = contextProvider;
        var dataSourcesById = new Dictionary<Guid, IPlugInDataSource>();
        foreach (var dataSource in dataSources)
        {
            if (!dataSourcesById.TryAdd(dataSource.PlugInId, dataSource))
            {
                throw new InvalidOperationException(
                    $"More than one data source claims the plug-in identifier {dataSource.PlugInId}: {dataSource.GetType().FullName}.");
            }
        }

        this._dataSources = dataSourcesById;
        this._failedExternalAssemblies = failedExternalAssemblies ?? [];
        this._logger = logger ?? NullLogger<PlugInDataService>.Instance;
        this._typeCatalog = typeCatalog ?? new PlugInTypeCatalog();
        this._registry = new PlugInDataRegistry();
        this._cleanup = new PlugInDataCleanup(this._typeCatalog, this._logger);
        this._configurationReset = new PlugInConfigurationReset(
            this._typeCatalog,
            configurationDefaults ?? DefaultPlugInConfigurationDefaults.Instance);
    }

    /// <summary>
    /// Gets the external plug-in assemblies which could not be loaded during discovery.
    /// </summary>
    public IReadOnlyCollection<string> FailedExternalAssemblies => this._failedExternalAssemblies;

    /// <summary>
    /// Determines whether a data source is registered for the specified plug-in.
    /// </summary>
    /// <param name="plugInId">The plug-in identifier.</param>
    /// <returns><c>true</c> if a data source is registered; otherwise, <c>false</c>.</returns>
    public bool HasDataSource(Guid plugInId) => this._dataSources.ContainsKey(plugInId);

    /// <summary>
    /// Installs the data of all active, applicable plug-ins which are not installed in the current data version.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plug-ins whose data was installed.</returns>
    public async ValueTask<IReadOnlyList<Guid>> InstallActiveAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<IPlugInDataSource> ordered;
        string? initializationKey;
        var failedPlugInIds = new HashSet<Guid>();
        using (var context = this._contextProvider.CreateNewContext())
        {
            var configuration = (await context.GetAsync<GameConfiguration>(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
            if (configuration is null)
            {
                return [];
            }

            var dataContext = await CreateDataContextAsync(context, configuration, cancellationToken).ConfigureAwait(false);
            initializationKey = dataContext.InitializationKey;
            var activePlugInIds = configuration.PlugInConfigurations
                .Where(plugInConfiguration => plugInConfiguration.IsActive)
                .Select(plugInConfiguration => plugInConfiguration.TypeId)
                .ToHashSet();
            var roots = this._dataSources.Values
                .Where(dataSource => activePlugInIds.Contains(dataSource.PlugInId) && dataSource.IsApplicable(dataContext))
                .ToList();
            if (roots.Count == 0)
            {
                return [];
            }

            var orderedById = new Dictionary<Guid, IPlugInDataSource>();
            foreach (var root in roots.OrderBy(dataSource => dataSource.PlugInId))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    foreach (var dataSource in this.OrderWithDependencies([root], dataContext))
                    {
                        orderedById.TryAdd(dataSource.PlugInId, dataSource);
                    }
                }
                catch (Exception ex)
                {
                    failedPlugInIds.Add(root.PlugInId);
                    this._logger.LogError(
                        ex,
                        "Could not order the data of plug-in {PlugInId}. The server continues without it and the data sources which depend on it.",
                        root.PlugInId);
                }
            }

            ordered = orderedById.Values.ToList();
        }

        if (ordered.Count == 0)
        {
            return [];
        }

        var result = new List<Guid>();
        foreach (var dataSource in ordered)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (dataSource.DependsOn.Any(failedPlugInIds.Contains))
            {
                failedPlugInIds.Add(dataSource.PlugInId);
                this._logger.LogWarning(
                    "Skipped installing the data of plug-in {PlugInId} because a data source it depends on failed.",
                    dataSource.PlugInId);
                continue;
            }

            try
            {
                if (await this.InstallIfOutdatedAsync(dataSource, initializationKey, cancellationToken).ConfigureAwait(false))
                {
                    result.Add(dataSource.PlugInId);
                }
            }
            catch (Exception ex)
            {
                failedPlugInIds.Add(dataSource.PlugInId);
                this._logger.LogError(
                    ex,
                    "Could not install the data of plug-in {PlugInId}. The server continues without it and the data sources which depend on it.",
                    dataSource.PlugInId);
            }
        }

        return result;
    }

    /// <summary>
    /// Installs the data of the specified plug-in, or updates it to the current data version.
    /// </summary>
    /// <param name="plugInId">The identifier of the plug-in.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async ValueTask InstallAsync(Guid plugInId, CancellationToken cancellationToken = default)
    {
        if (!this._dataSources.TryGetValue(plugInId, out var dataSource))
        {
            throw new InvalidOperationException($"No data source is registered for plug-in {plugInId}.");
        }

        using var context = this._contextProvider.CreateNewContext();
        var configuration = await GetConfigurationAsync(context, cancellationToken).ConfigureAwait(false);
        var dataContext = await CreateDataContextAsync(context, configuration, cancellationToken).ConfigureAwait(false);
        if (!dataSource.IsApplicable(dataContext))
        {
            return;
        }

        var session = await this.LoadSessionAsync(context, cancellationToken).ConfigureAwait(false);
        var ordered = this.OrderWithDependencies([dataSource], dataContext);
        foreach (var dependency in ordered)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isTarget = dependency.PlugInId == plugInId;
            if (!isTarget && IsUpToDate(dependency, configuration, session))
            {
                continue;
            }

            await this.InstallInSessionAsync(context, dataContext, dependency, session, cancellationToken).ConfigureAwait(false);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Installs the data of the specified plug-in and its dependencies in the given context, without saving it.
    /// </summary>
    /// <remarks>
    /// The caller owns the context and its transaction. This allows activating a plug-in and installing its data
    /// in one unit of work.
    /// </remarks>
    /// <param name="context">The persistence context.</param>
    /// <param name="configuration">The game configuration of the context.</param>
    /// <param name="plugInId">The identifier of the plug-in.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The plug-ins whose data was installed.</returns>
    public async ValueTask<IReadOnlyList<Guid>> InstallInContextAsync(
        IContext context,
        GameConfiguration configuration,
        Guid plugInId,
        CancellationToken cancellationToken = default)
    {
        if (!this._dataSources.TryGetValue(plugInId, out var dataSource))
        {
            throw new InvalidOperationException($"No data source is registered for plug-in {plugInId}.");
        }

        var dataContext = await CreateDataContextAsync(context, configuration, cancellationToken).ConfigureAwait(false);
        if (!dataSource.IsApplicable(dataContext))
        {
            return [];
        }

        var session = await this.LoadSessionAsync(context, cancellationToken).ConfigureAwait(false);
        var ordered = this.OrderWithDependencies([dataSource], dataContext);
        var result = new List<Guid>();
        foreach (var dependency in ordered)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isTarget = dependency.PlugInId == plugInId;
            if (!isTarget && IsUpToDate(dependency, configuration, session))
            {
                continue;
            }

            await this.InstallInSessionAsync(context, dataContext, dependency, session, cancellationToken).ConfigureAwait(false);
            result.Add(dependency.PlugInId);
        }

        return result;
    }

    /// <summary>
    /// Resets the data and custom configuration of the specified plug-in to their defaults, keeping the identifiers of
    /// owned rows.
    /// </summary>
    /// <remarks>
    /// Rows of collections owned by the plug-in which are not part of the defaults are removed, except rows owned by
    /// another plug-in. Rows in collections of core rows, for example the spawns of a core map, are left untouched
    /// because those collections may also contain rows of other plug-ins or of the server owner.
    /// </remarks>
    /// <param name="plugInId">The identifier of the plug-in.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The task.</returns>
    public async ValueTask ResetAsync(Guid plugInId, CancellationToken cancellationToken = default)
    {
        if (!this._dataSources.TryGetValue(plugInId, out var dataSource))
        {
            throw new InvalidOperationException($"No data source is registered for plug-in {plugInId}.");
        }

        using var context = this._contextProvider.CreateNewContext();
        var configuration = await GetConfigurationAsync(context, cancellationToken).ConfigureAwait(false);
        var dataContext = await CreateDataContextAsync(context, configuration, cancellationToken).ConfigureAwait(false);
        if (!dataSource.IsApplicable(dataContext))
        {
            return;
        }

        var session = await this.LoadSessionAsync(context, cancellationToken).ConfigureAwait(false);
        var ownership = session.Ownership.Where(entry => entry.PlugInId == plugInId).ToList();
        var scope = new PlugInDataScope(
            context,
            configuration,
            dataContext.InitializationKey,
            plugInId,
            ownership,
            reset: true,
            allOwnershipEntries: session.Ownership,
            cancellationToken: cancellationToken);
        await dataSource.DefineAsync(scope).ConfigureAwait(false);
        session.AddOwnership(scope.NewOwnershipEntries);
        var staleCount = await this.CleanupStaleAsync(context, configuration, scope, session, cancellationToken).ConfigureAwait(false);
        await scope.RemoveUnownedRowsAsync(cancellationToken).ConfigureAwait(false);

        if (configuration.PlugInConfigurations.FirstOrDefault(configurationEntry => configurationEntry.TypeId == plugInId) is { } plugInConfiguration)
        {
            this._configurationReset.Reset(plugInConfiguration, plugInId, configuration);
        }

        this._registry.UpsertInstallation(context, session.Installations, dataSource, this._typeCatalog);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        this.LogReport(plugInId, "reset", scope, staleCount);
    }

    /// <summary>
    /// Deletes the rows created by the specified plug-in in reverse creation order and releases its adopted rows.
    /// </summary>
    /// <param name="plugInId">The identifier of the plug-in.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="PlugInDataDependencyException">An installed plug-in depends on the data of the specified plug-in.</exception>
    /// <exception cref="PlugInDataInUseException">Player data or other configuration rows reference the rows to delete.</exception>
    public async ValueTask DeleteAsync(Guid plugInId, CancellationToken cancellationToken = default)
    {
        if (!this._dataSources.ContainsKey(plugInId))
        {
            this.ThrowIfExternalAssemblyLoadFailed();
        }

        using var context = this._contextProvider.CreateNewContext();
        var session = await this.LoadSessionAsync(context, cancellationToken).ConfigureAwait(false);
        var installations = (await context.GetAsync<PlugInDataInstallation>(cancellationToken).ConfigureAwait(false)).ToList();
        var dependents = this._dataSources.Values
            .Where(dataSource => dataSource.DependsOn.Contains(plugInId))
            .Where(dataSource => installations.Any(installation => installation.PlugInId == dataSource.PlugInId))
            .Select(dataSource => dataSource.PlugInId)
            .ToList();
        if (dependents.Count > 0)
        {
            throw new PlugInDataDependencyException(plugInId, dependents);
        }

        var configuration = (await context.GetAsync<GameConfiguration>(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
        var ownership = session.Ownership.Where(entry => entry.PlugInId == plugInId).ToList();
        var removedEntries = await this._cleanup.DeleteOwnedRowsAsync(context, configuration, ownership, session.Ownership, cancellationToken).ConfigureAwait(false);
        if (removedEntries.Count == ownership.Count)
        {
            foreach (var installation in installations.Where(entry => entry.PlugInId == plugInId))
            {
                await context.DeleteAsync(installation).ConfigureAwait(false);
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the installed data of the registered, applicable data sources with the counts of their owned rows.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The installed data statuses.</returns>
    public async ValueTask<IReadOnlyList<PlugInDataStatus>> GetInstalledAsync(CancellationToken cancellationToken = default)
    {
        using var context = this._contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
        if (configuration is null)
        {
            return [];
        }

        var dataContext = await CreateDataContextAsync(context, configuration, cancellationToken).ConfigureAwait(false);
        var snapshot = await this._registry.LoadAsync(context, cancellationToken).ConfigureAwait(false);
        return snapshot.Installations
            .Where(installation => this._dataSources.TryGetValue(installation.PlugInId, out var dataSource)
                                   && dataSource.IsApplicable(dataContext))
            .GroupBy(installation => installation.PlugInId)
            .Select(group => group.OrderByDescending(installation => installation.InstalledAt).First())
            .OrderBy(installation => installation.Name)
            .Select(installation => new PlugInDataStatus(
                installation.PlugInId,
                installation.Name,
                installation.DataVersion,
                installation.InstalledAt,
                PlugInDataRegistry.CountByEntityType(snapshot.Ownership, installation.PlugInId)))
            .ToList();
    }

    /// <summary>
    /// Gets the orphaned data of plug-ins whose data source is not registered anymore.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The orphaned installations with the counts of their owned rows.</returns>
    public async ValueTask<IReadOnlyList<PlugInDataOrphan>> GetOrphanedAsync(CancellationToken cancellationToken = default)
    {
        using var context = this._contextProvider.CreateNewContext();
        var snapshot = await this._registry.LoadAsync(context, cancellationToken).ConfigureAwait(false);
        return snapshot.Installations
            .Where(installation => !this._dataSources.ContainsKey(installation.PlugInId))
            .GroupBy(installation => installation.PlugInId)
            .Select(group => group.OrderByDescending(installation => installation.InstalledAt).First())
            .OrderBy(installation => installation.Name)
            .Select(installation => new PlugInDataOrphan(
                installation.PlugInId,
                installation.Name,
                installation.DataVersion,
                installation.InstalledAt,
                PlugInDataRegistry.CountByEntityType(snapshot.Ownership, installation.PlugInId)))
            .ToList();
    }

    /// <summary>
    /// Gets the rows owned by the specified plug-in, for example to list what its deletion removes.
    /// </summary>
    /// <param name="plugInId">The plug-in identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The owned rows.</returns>
    public async ValueTask<IReadOnlyList<PlugInDataRow>> GetOwnedRowsAsync(Guid plugInId, CancellationToken cancellationToken = default)
    {
        using var context = this._contextProvider.CreateNewContext();
        var ownership = await context.GetAsync<PlugInDataOwnership>(cancellationToken).ConfigureAwait(false);
        return ownership
            .Where(entry => entry.PlugInId == plugInId)
            .OrderBy(entry => entry.CreationSequence)
            .Select(entry => new PlugInDataRow(entry.EntityId, entry.EntityType, entry.IsAdopted))
            .ToList();
    }

    /// <summary>
    /// Gets the rows which a reset of the specified plug-in removes, without changing the configuration.
    /// </summary>
    /// <remarks>
    /// This includes extra rows in collections owned by the plug-in and created rows whose logical key is no longer
    /// defined by the data source. The preview applies no defaults and records no ownership. It fails when a stale item
    /// definition is still referenced by player data.
    /// </remarks>
    /// <param name="plugInId">The plug-in identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The rows which the reset removes.</returns>
    public async ValueTask<IReadOnlyList<PlugInDataRow>> GetResetPreviewAsync(Guid plugInId, CancellationToken cancellationToken = default)
    {
        if (!this._dataSources.TryGetValue(plugInId, out var dataSource))
        {
            throw new InvalidOperationException($"No data source is registered for plug-in {plugInId}.");
        }

        using var context = this._contextProvider.CreateNewContext();
        var configuration = await GetConfigurationAsync(context, cancellationToken).ConfigureAwait(false);
        var dataContext = await CreateDataContextAsync(context, configuration, cancellationToken).ConfigureAwait(false);
        if (!dataSource.IsApplicable(dataContext))
        {
            return [];
        }

        var session = await this.LoadSessionAsync(context, cancellationToken).ConfigureAwait(false);
        var ownership = session.Ownership.Where(entry => entry.PlugInId == plugInId).ToList();
        var scope = new PlugInDataScope(
            context,
            configuration,
            dataContext.InitializationKey,
            plugInId,
            ownership,
            reset: true,
            allOwnershipEntries: session.Ownership,
            preview: true,
            cancellationToken: cancellationToken);
        await dataSource.DefineAsync(scope).ConfigureAwait(false);
        var staleEntries = scope.StaleOwnershipEntries.Where(entry => !entry.IsAdopted).ToList();
        await this._cleanup.ValidateCanDeleteAsync(context, configuration, staleEntries, session.Ownership, cancellationToken).ConfigureAwait(false);
        var removedRows = scope.GetUnownedRows(cancellationToken)
            .Select(entity => new PlugInDataRow(GetRowId(entity), entity.GetType().FullName ?? entity.GetType().Name))
            .ToList();
        removedRows.AddRange(staleEntries
            .Select(entry => new PlugInDataRow(entry.EntityId, entry.EntityType)));
        return removedRows;
    }

    /// <summary>
    /// Gets the plug-in configurations whose plug-in type is not registered.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The orphaned plug-in configurations.</returns>
    public async ValueTask<IReadOnlyList<PlugInOrphanedRow>> GetOrphanedPlugInConfigurationsAsync(CancellationToken cancellationToken = default)
    {
        using var context = this._contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
        if (configuration is null)
        {
            return [];
        }

        var knownIds = this._typeCatalog.GetKnownPlugInIds();
        return configuration.PlugInConfigurations
            .Where(plugInConfiguration => !knownIds.Contains(plugInConfiguration.TypeId))
            .Select(plugInConfiguration => new PlugInOrphanedRow(plugInConfiguration.TypeId, plugInConfiguration.TypeId.ToString()))
            .ToList();
    }

    /// <summary>
    /// Gets the configuration updates whose update plug-in type is not registered.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The orphaned configuration updates.</returns>
    public async ValueTask<IReadOnlyList<PlugInOrphanedRow>> GetOrphanedConfigurationUpdatesAsync(CancellationToken cancellationToken = default)
    {
        using var context = this._contextProvider.CreateNewContext();
        var updates = await context.GetAsync<ConfigurationUpdate>(cancellationToken).ConfigureAwait(false);
        var knownIds = this._typeCatalog.GetKnownUpdateIds();
        return updates
            .Where(update => !knownIds.Contains(update.Key))
            .Select(update => new PlugInOrphanedRow(update.Key, GetUpdateName(update)))
            .ToList();
    }

    /// <summary>
    /// Deletes all orphaned plug-in configuration rows in one context.
    /// </summary>
    /// <param name="typeId">An optional plug-in type identifier to limit the deletion to.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The task.</returns>
    public async ValueTask DeleteOrphanedPlugInConfigurationsAsync(Guid? typeId = null, CancellationToken cancellationToken = default)
    {
        this.ThrowIfExternalAssemblyLoadFailed();
        using var context = this._contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>(cancellationToken).ConfigureAwait(false)).FirstOrDefault();
        if (configuration is null)
        {
            return;
        }

        var knownIds = this._typeCatalog.GetKnownPlugInIds();
        var rows = configuration.PlugInConfigurations
            .Where(row => !knownIds.Contains(row.TypeId) && (typeId is null || row.TypeId == typeId))
            .ToList();
        if (rows.Count > 0)
        {
            ConfigurationGraphReferences.RemoveRange(configuration, rows);
            foreach (var row in rows)
            {
                await context.DeleteAsync(row).ConfigureAwait(false);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Deletes all orphaned configuration update rows in one context.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The task.</returns>
    public async ValueTask DeleteOrphanedConfigurationUpdatesAsync(CancellationToken cancellationToken = default)
    {
        this.ThrowIfExternalAssemblyLoadFailed();
        using var context = this._contextProvider.CreateNewContext();
        var knownIds = this._typeCatalog.GetKnownUpdateIds();
        var rows = (await context.GetAsync<ConfigurationUpdate>(cancellationToken).ConfigureAwait(false))
            .Where(row => !knownIds.Contains(row.Key))
            .ToList();
        foreach (var row in rows)
        {
            await context.DeleteAsync(row).ConfigureAwait(false);
        }

        if (rows.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static Guid GetRowId(object entity)
    {
        return entity is IIdentifiable identifiable ? identifiable.Id : Guid.Empty;
    }

    private static bool IsUpToDate(IPlugInDataSource dataSource, GameConfiguration configuration, InstallSession session)
    {
        return session.Installations.TryGetValue(dataSource.PlugInId, out var installation)
               && installation.DataVersion >= dataSource.DataVersion
               && HasAllOwnedRows(configuration, dataSource.PlugInId, session.Ownership);
    }

    private static bool HasAllOwnedRows(
        GameConfiguration configuration,
        Guid plugInId,
        IEnumerable<PlugInDataOwnership> ownershipEntries)
    {
        var configurationRowIds = ConfigurationGraphReferences.Collect<IIdentifiable>(configuration)
            .Select(identifiable => identifiable.Id)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        return ownershipEntries
            .Where(entry => entry.PlugInId == plugInId && entry.EntityId != Guid.Empty)
            .All(entry => configurationRowIds.Contains(entry.EntityId));
    }

    private static string GetUpdateName(ConfigurationUpdate update)
    {
        var name = update.Name.Value;
        return string.IsNullOrWhiteSpace(name) ? update.Key.ToString() : name;
    }

    private static async ValueTask<GameConfiguration> GetConfigurationAsync(IContext context, CancellationToken cancellationToken)
    {
        return (await context.GetAsync<GameConfiguration>(cancellationToken).ConfigureAwait(false)).FirstOrDefault()
            ?? throw new InvalidOperationException("No game configuration exists.");
    }

    private static async ValueTask<PlugInDataContext> CreateDataContextAsync(
        IContext context,
        GameConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var initializationKey = await DataInitializationKeyResolver.TryResolveAsync(context, cancellationToken).ConfigureAwait(false);
        return new PlugInDataContext(configuration, initializationKey);
    }

    private void ThrowIfExternalAssemblyLoadFailed()
    {
        if (this._failedExternalAssemblies.Count > 0)
        {
            throw new PlugInDataOrphanDeletionBlockedException(this._failedExternalAssemblies);
        }
    }

    /// <summary>
    /// Installs the data of the specified plug-in and its dependencies, without overwriting existing values.
    /// </summary>
    /// <remarks>
    /// Used by the startup installation, which isolates failures of one data source from the other data sources.
    /// </remarks>
    /// <param name="dataSource">The data source to install.</param>
    /// <param name="initializationKey">The resolved initialization key of the configuration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the data was installed; <c>false</c> if it was up to date.</returns>
    private async ValueTask<bool> InstallIfOutdatedAsync(
        IPlugInDataSource dataSource,
        string? initializationKey,
        CancellationToken cancellationToken)
    {
        using var context = this._contextProvider.CreateNewContext();
        var configuration = await GetConfigurationAsync(context, cancellationToken).ConfigureAwait(false);
        var dataContext = new PlugInDataContext(configuration, initializationKey);
        if (!dataSource.IsApplicable(dataContext))
        {
            return false;
        }

        var session = await this.LoadSessionAsync(context, cancellationToken).ConfigureAwait(false);
        if (session.Installations.TryGetValue(dataSource.PlugInId, out var installation)
            && installation.DataVersion >= dataSource.DataVersion)
        {
            if (HasAllOwnedRows(configuration, dataSource.PlugInId, session.Ownership))
            {
                return false;
            }

            this._logger.LogWarning(
                "The registry lists the data of plug-in {PlugInId} as current, but some owned rows are missing. The data is installed again to repair it.",
                dataSource.PlugInId);
        }

        await this.InstallInSessionAsync(context, dataContext, dataSource, session, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async ValueTask<InstallSession> LoadSessionAsync(IContext context, CancellationToken cancellationToken)
    {
        var snapshot = await this._registry.LoadAsync(context, cancellationToken).ConfigureAwait(false);
        return new InstallSession(snapshot.Installations, snapshot.Ownership);
    }

    private async ValueTask<int> CleanupStaleAsync(
        IContext context,
        GameConfiguration configuration,
        PlugInDataScope scope,
        InstallSession session,
        CancellationToken cancellationToken)
    {
        var staleEntries = scope.StaleOwnershipEntries;
        if (staleEntries.Count == 0)
        {
            return 0;
        }

        var removedEntries = await this._cleanup.DeleteOwnedRowsAsync(context, configuration, staleEntries, session.Ownership, cancellationToken).ConfigureAwait(false);
        session.RemoveOwnership(removedEntries);
        return removedEntries.Count;
    }

    private async ValueTask InstallInSessionAsync(
        IContext context,
        PlugInDataContext dataContext,
        IPlugInDataSource dataSource,
        InstallSession session,
        CancellationToken cancellationToken)
    {
        var ownership = session.Ownership.Where(entry => entry.PlugInId == dataSource.PlugInId).ToList();
        var scope = new PlugInDataScope(
            context,
            dataContext.Configuration,
            dataContext.InitializationKey,
            dataSource.PlugInId,
            ownership,
            reset: false,
            allOwnershipEntries: session.Ownership,
            cancellationToken: cancellationToken);
        await dataSource.DefineAsync(scope).ConfigureAwait(false);
        session.AddOwnership(scope.NewOwnershipEntries);
        var staleCount = await this.CleanupStaleAsync(context, dataContext.Configuration, scope, session, cancellationToken).ConfigureAwait(false);
        this._registry.UpsertInstallation(context, session.Installations, dataSource, this._typeCatalog);
        this.LogReport(dataSource.PlugInId, "installed", scope, staleCount);
    }

    private void LogReport(Guid plugInId, string operation, PlugInDataScope scope, int staleCount)
    {
        this._logger.LogInformation(
            "Plug-in data of {PlugInId} {Operation}: {CreatedCount} created [{CreatedKeys}], {AdoptedCount} adopted [{AdoptedKeys}], {StaleCount} stale removed.",
            plugInId,
            operation,
            scope.CreatedCount,
            string.Join(", ", scope.CreatedLogicalKeys),
            scope.AdoptedCount,
            string.Join(", ", scope.AdoptedLogicalKeys),
            staleCount);
    }

    private IReadOnlyList<IPlugInDataSource> OrderWithDependencies(
        IReadOnlyCollection<IPlugInDataSource> roots,
        PlugInDataContext context)
    {
        var byId = this._dataSources;
        var result = new List<IPlugInDataSource>();
        var visited = new HashSet<Guid>();
        var visiting = new HashSet<Guid>();

        void Visit(IPlugInDataSource dataSource)
        {
            if (visited.Contains(dataSource.PlugInId))
            {
                return;
            }

            if (!visiting.Add(dataSource.PlugInId))
            {
                throw new InvalidOperationException($"The data sources depend on each other in a circle at plug-in {dataSource.PlugInId}.");
            }

            foreach (var dependency in dataSource.DependsOn)
            {
                if (!byId.TryGetValue(dependency, out var dependencyDataSource))
                {
                    throw new InvalidOperationException(
                        $"The data source of plug-in {dataSource.PlugInId} depends on plug-in {dependency}, but no data source is registered for it.");
                }

                if (dependencyDataSource.IsApplicable(context))
                {
                    Visit(dependencyDataSource);
                }
            }

            visiting.Remove(dataSource.PlugInId);
            visited.Add(dataSource.PlugInId);
            result.Add(dataSource);
        }

        foreach (var dataSource in roots.OrderBy(dataSource => dataSource.PlugInId))
        {
            Visit(dataSource);
        }

        return result;
    }

    private sealed class InstallSession
    {
        public InstallSession(IReadOnlyList<PlugInDataInstallation> installations, IReadOnlyList<PlugInDataOwnership> ownership)
        {
            this.Installations = installations
                .GroupBy(installation => installation.PlugInId)
                .ToDictionary(group => group.Key, group => group.OrderByDescending(installation => installation.InstalledAt).First());
            this.Ownership = ownership.ToList();
        }

        public Dictionary<Guid, PlugInDataInstallation> Installations { get; }

        public List<PlugInDataOwnership> Ownership { get; }

        public void AddOwnership(IEnumerable<PlugInDataOwnership> entries)
        {
            this.Ownership.AddRange(entries);
        }

        public void RemoveOwnership(IEnumerable<PlugInDataOwnership> entries)
        {
            foreach (var entry in entries)
            {
                this.Ownership.Remove(entry);
            }
        }
    }
}
