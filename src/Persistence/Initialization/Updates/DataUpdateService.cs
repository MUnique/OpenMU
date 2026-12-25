// <copyright file="DataUpdateService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Service which applies updates of previously initialized data by a <see cref="IDataInitializationPlugIn"/>.
/// </summary>
public class DataUpdateService
{
    private readonly IPersistenceContextProvider _contextProvider;
    private readonly PlugInManager _plugInManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="DataUpdateService"/> class.
    /// </summary>
    /// <param name="contextProvider">The context provider.</param>
    /// <param name="plugInManager">The plug in manager.</param>
    public DataUpdateService(IPersistenceContextProvider contextProvider, PlugInManager plugInManager)
    {
        this._contextProvider = contextProvider;
        this._plugInManager = plugInManager;
    }

    /// <summary>
    /// Occurs when updates have been installed, or when the decision to skip an update changed.
    /// </summary>
    public event AsyncEventHandler? UpdatesInstalled;

    /// <summary>
    /// Determines the available updates which are not installed yet,
    /// or which are installed in a previous version. The skipped ones are left out (see <see cref="SkipUpdateAsync"/>).
    /// </summary>
    /// <returns>The available plugins.</returns>
    /// <exception cref="System.InvalidOperationException">The plugin manager is not initialized.</exception>
    public async ValueTask<IReadOnlyCollection<IConfigurationUpdatePlugIn>> DetermineAvailableUpdatesAsync()
    {
        using var context = this._contextProvider.CreateNewContext();
        var installedVersions = await GetInstalledVersionsAsync(context).ConfigureAwait(false);
        var pending = await this.DeterminePendingUpdatesAsync(context, installedVersions).ConfigureAwait(false);
        var skipped = await DetermineSkippedKeysAsync(context, pending, installedVersions).ConfigureAwait(false);
        return OrderByDependencies(pending.Where(update => !skipped.Contains(update.Key)).ToList(), installedVersions);
    }

    /// <summary>
    /// Determines the optional updates which the operator decided not to install.
    /// </summary>
    /// <returns>The skipped updates.</returns>
    public async ValueTask<IReadOnlyList<IConfigurationUpdatePlugIn>> DetermineSkippedUpdatesAsync()
    {
        using var context = this._contextProvider.CreateNewContext();
        var installedVersions = await GetInstalledVersionsAsync(context).ConfigureAwait(false);
        var pending = await this.DeterminePendingUpdatesAsync(context, installedVersions).ConfigureAwait(false);
        var skipped = await DetermineSkippedKeysAsync(context, pending, installedVersions).ConfigureAwait(false);
        return pending.Where(update => skipped.Contains(update.Key)).OrderBy(update => update.UpdatedAt).ToList();
    }

    /// <summary>
    /// Remembers that an optional update should not be installed, so that it isn't offered anymore.
    /// It's offered again when it has a new version, or when another available update depends on it.
    /// </summary>
    /// <param name="update">The update.</param>
    /// <exception cref="ArgumentException">The update is mandatory.</exception>
    public async ValueTask SkipUpdateAsync(IConfigurationUpdatePlugIn update)
    {
        if (update.IsMandatory)
        {
            throw new ArgumentException("A mandatory update can't be skipped.", nameof(update));
        }

        using var context = this._contextProvider.CreateNewContext();
        var entry = (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).FirstOrDefault(entry => entry.Key == update.Key);
        if (entry is null)
        {
            entry = context.CreateNew<ConfigurationUpdate>();
            entry.Key = update.Key;
            entry.Version = update.Version;
            entry.Name = update.Name;
            entry.Description = update.Description;
            entry.CreatedAt = update.CreatedAt;
            entry.UpdatedAt = update.UpdatedAt;
        }

        entry.SkippedVersion = update.Version;
        await context.SaveChangesAsync().ConfigureAwait(false);
        this.UpdatesInstalled?.SafeInvokeAsync();
    }

    /// <summary>
    /// Offers a skipped update again.
    /// </summary>
    /// <param name="update">The update.</param>
    public async ValueTask OfferSkippedUpdateAsync(IConfigurationUpdatePlugIn update)
    {
        using var context = this._contextProvider.CreateNewContext();
        foreach (var entry in (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Where(entry => entry.Key == update.Key))
        {
            entry.SkippedVersion = null;
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
        this.UpdatesInstalled?.SafeInvokeAsync();
    }

    /// <summary>
    /// Determines what an update would change, by applying it to a copy of the configuration which isn't saved.
    /// </summary>
    /// <remarks>
    /// The updates which it needs and which aren't installed, and the mandatory updates which are applied before it anyway,
    /// are applied to the copy before, but not saved. So an update only sees their added and deleted objects through
    /// the <see cref="GameConfiguration"/>, and not by loading objects from the context.
    /// </remarks>
    /// <param name="update">The update. The changes of the updates which are applied before it are left out.</param>
    /// <returns>The changes; <c>null</c>, if the persistence can't determine them.</returns>
    /// <exception cref="MissingUpdateDependencyException">The update depends on one which isn't available.</exception>
    public async ValueTask<IReadOnlyList<PendingChange>?> PreviewUpdateAsync(IConfigurationUpdatePlugIn update)
    {
        using var context = this._contextProvider.CreateNewContext();
        if (context is not IPendingChangesContext changes)
        {
            // Without it, the context may work directly on the objects of the server.
            return null;
        }

        var installedVersions = await GetInstalledVersionsAsync(context).ConfigureAwait(false);
        var pendingByKey = (await this.DeterminePendingUpdatesAsync(context, installedVersions).ConfigureAwait(false)).ToDictionary(pending => pending.Key);
        var required = new Dictionary<Guid, IConfigurationUpdatePlugIn>();
        AddWithDependencies(update);
        foreach (var mandatory in pendingByKey.Values.Where(pending => pending.IsMandatory))
        {
            AddWithDependencies(mandatory);
        }

        var ordered = OrderByDependencies(required.Values, installedVersions);

        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        foreach (var previous in ordered.TakeWhile(previous => previous.Key != update.Key))
        {
            await previous.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

            // The changes of the update are the ones which come on top.
            changes.AcceptPendingChanges();
        }

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        return changes.GetPendingChanges();

        void AddWithDependencies(IConfigurationUpdatePlugIn current)
        {
            if (!required.TryAdd(current.Key, current))
            {
                return;
            }

            // A dependency which is already satisfied isn't applied together with the update either.
            foreach (var dependency in current.DependsOn.Where(dependency => !IsDependencySatisfied(dependency, installedVersions, new Dictionary<Guid, IConfigurationUpdatePlugIn>())))
            {
                if (pendingByKey.TryGetValue(dependency.Key, out var pending))
                {
                    AddWithDependencies(pending);
                }
            }
        }
    }

    /// <summary>
    /// Determines the available updates (see <see cref="DetermineAvailableUpdatesAsync()"/>) which are mandatory,
    /// in the order in which they are applied.
    /// </summary>
    /// <remarks>
    /// Only the dependencies of the mandatory updates are checked, so the optional updates can't prevent anything here.
    /// A mandatory update which depends on an optional update, or on an update which isn't available (e.g. a disabled one),
    /// is left out, so the operator decides about it on the admin panel, as on a new database (see <see cref="NewDatabaseUpdates"/>).
    /// </remarks>
    /// <returns>The available mandatory updates.</returns>
    /// <exception cref="System.InvalidOperationException">No data is installed.</exception>
    public async ValueTask<IReadOnlyList<IConfigurationUpdatePlugIn>> DetermineMandatoryUpdatesAsync()
    {
        using var context = this._contextProvider.CreateNewContext();
        var installedVersions = await GetInstalledVersionsAsync(context).ConfigureAwait(false);
        var pending = await this.DeterminePendingUpdatesAsync(context, installedVersions).ConfigureAwait(false);
        var mandatoryByKey = pending.Where(update => update.IsMandatory).ToDictionary(update => update.Key);

        // Leaving out an update can leave out the updates which depend on it, so this repeats until nothing is left out.
        bool leftOut;
        do
        {
            var unsatisfied = mandatoryByKey.Values
                .Where(update => !update.DependsOn.All(dependency => IsDependencySatisfied(dependency, installedVersions, mandatoryByKey)))
                .Select(update => update.Key)
                .ToList();
            unsatisfied.ForEach(key => mandatoryByKey.Remove(key));
            leftOut = unsatisfied.Count > 0;
        }
        while (leftOut);

        return OrderByDependencies(mandatoryByKey.Values.ToList(), installedVersions);
    }

    /// <summary>
    /// Gets the installed versions and installation dates of all configuration updates, by update key.
    /// </summary>
    /// <returns>A dictionary of the installed versions and installation dates by update key.</returns>
    public async ValueTask<IReadOnlyDictionary<Guid, (int Version, DateTime? InstalledAt)>> GetInstalledUpdatesAsync()
    {
        using var context = this._contextProvider.CreateNewContext();
        return (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false))
            .Where(up => up.InstalledAt is not null)
            .GroupBy(up => up.Key)
            .ToDictionary(group => group.Key, group => (group.Max(up => up.Version), group.Max(up => up.InstalledAt)));
    }

    /// <summary>
    /// Applies the updates asynchronous.
    /// </summary>
    /// <param name="updates">The updates. They are validated and ordered by their dependencies before anything is applied, so callers may pass a partial or unordered selection.</param>
    /// <param name="progress">The progress provider. Reports the progress back to the caller.</param>
    /// <param name="valuesToKeep">The values which optional updates should not change, by the key of the update.</param>
    public async ValueTask ApplyUpdatesAsync(IReadOnlyList<IConfigurationUpdatePlugIn> updates, IProgress<(Guid CurrentUpdatingKey, bool IsCompleted)> progress, IReadOnlyDictionary<Guid, IReadOnlyCollection<PendingValueKey>>? valuesToKeep = null)
    {
        using var context = this._contextProvider.CreateNewContext();
        var installedVersions = await GetInstalledVersionsAsync(context).ConfigureAwait(false);
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        var orderedUpdates = OrderByDependencies(updates, installedVersions);
        var updateStates = await context.GetAsync<ConfigurationUpdateState>().ConfigureAwait(false);
        var updateState = updateStates.FirstOrDefault() ?? context.CreateNew<ConfigurationUpdateState>();
        foreach (var update in orderedUpdates)
        {
            progress.Report((update.Key, false));
            await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
            if (!update.IsMandatory && valuesToKeep?.GetValueOrDefault(update.Key) is { Count: > 0 } keys && context is IPendingChangesContext changes)
            {
                changes.DiscardPendingValues(keys);
            }

            updateState.InitializationKey = update.DataInitializationKey;
            await context.SaveChangesAsync().ConfigureAwait(false);
            progress.Report((update.Key, true));
        }

        progress.Report((Guid.Empty, true));
        this.UpdatesInstalled?.SafeInvokeAsync();
    }

    /// <summary>
    /// Orders the pending updates by their dependencies. Independent updates are ordered by <see cref="IConfigurationUpdatePlugIn.UpdatedAt"/>.
    /// </summary>
    /// <remarks>
    /// A version bump is ordered by its own <see cref="IConfigurationUpdatePlugIn.UpdatedAt"/>,
    /// so it can run after a newer independent update it used to run before.
    /// That is harmless as long as real dependencies are declared with
    /// <see cref="IConfigurationUpdatePlugIn.DependsOn"/>.
    /// </remarks>
    /// <param name="pending">The pending updates.</param>
    /// <param name="installedVersions">The installed versions by update key.</param>
    /// <returns>The ordered updates.</returns>
    internal static IReadOnlyList<IConfigurationUpdatePlugIn> OrderByDependencies(
        IReadOnlyCollection<IConfigurationUpdatePlugIn> pending,
        IReadOnlyDictionary<Guid, int> installedVersions)
    {
        var pendingByKey = pending.ToDictionary(p => p.Key);

        foreach (var plugin in pending)
        {
            var missing = plugin.DependsOn
                .Where(dep => !IsDependencySatisfied(dep, installedVersions, pendingByKey))
                .Select(dep => dep.Key)
                .Distinct()
                .ToList();
            if (missing.Count > 0)
            {
                throw new MissingUpdateDependencyException(plugin, missing);
            }
        }

        var result = new List<IConfigurationUpdatePlugIn>();
        var visited = new HashSet<Guid>();
        var visiting = new HashSet<Guid>();

        void Visit(IConfigurationUpdatePlugIn plugin)
        {
            if (visited.Contains(plugin.Key))
            {
                return;
            }

            if (!visiting.Add(plugin.Key))
            {
                throw new CircularUpdateDependencyException(plugin);
            }

            foreach (var depKey in plugin.DependsOn
                .Select(dependency => dependency.Key)
                .Where(pendingByKey.ContainsKey))
            {
                Visit(pendingByKey[depKey]);
            }

            visiting.Remove(plugin.Key);
            visited.Add(plugin.Key);
            result.Add(plugin);
        }

        foreach (var plugin in pending.OrderBy(p => p.UpdatedAt).ThenBy(p => p.Key))
        {
            Visit(plugin);
        }

        return result;
    }

    /// <summary>
    /// Determines the key of the data initialization which created the configuration.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The key of the <see cref="IDataInitializationPlugIn"/>.</returns>
    internal static async ValueTask<string> DetermineInitializationKeyAsync(IContext context, CancellationToken cancellationToken = default)
    {
        var updateStates = await context.GetAsync<ConfigurationUpdateState>(cancellationToken).ConfigureAwait(false);
        if (updateStates.FirstOrDefault() is { InitializationKey: not null } updateState)
        {
            return updateState.InitializationKey;
        }

        // Now it's getting tricky ...
        var clientDefinitions = await context.GetAsync<GameClientDefinition>(cancellationToken).ConfigureAwait(false);
        if (clientDefinitions.FirstOrDefault() is not { } clientDefinition)
        {
            throw new InvalidOperationException("No data installed");
        }

        return (clientDefinition.Season, clientDefinition.Episode) switch
        {
            (6, 3) => VersionSeasonSix.DataInitialization.Id,
            (0, 75) => Version075.DataInitialization.Id,
            (0, 95) => Version095d.DataInitialization.Id,
            _ => throw new InvalidOperationException($"Unknown client version: {clientDefinition}."),
        };
    }

    private static bool IsDependencySatisfied(
        UpdateDependency dependency,
        IReadOnlyDictionary<Guid, int> installedVersions,
        IReadOnlyDictionary<Guid, IConfigurationUpdatePlugIn> pendingByKey)
    {
        return (installedVersions.TryGetValue(dependency.Key, out var installedVersion)
                && (dependency.MinVersion is null || installedVersion >= dependency.MinVersion))
            || (pendingByKey.TryGetValue(dependency.Key, out var pending)
                && (dependency.MinVersion is null || pending.Version >= dependency.MinVersion));
    }

    /// <summary>
    /// Determines the keys of the pending updates which are skipped. A skipped update on which another available one
    /// depends is offered again, because the other one can't be installed without it.
    /// </summary>
    private static async ValueTask<IReadOnlySet<Guid>> DetermineSkippedKeysAsync(IContext context, IReadOnlyList<IConfigurationUpdatePlugIn> pending, IReadOnlyDictionary<Guid, int> installedVersions)
    {
        var skippedVersions = (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false))
            .Where(entry => entry.SkippedVersion is not null)
            .GroupBy(entry => entry.Key)
            .ToDictionary(group => group.Key, group => group.Max(entry => entry.SkippedVersion));
        var skipped = pending
            .Where(update => !update.IsMandatory && skippedVersions.TryGetValue(update.Key, out var version) && version >= update.Version)
            .Select(update => update.Key)
            .ToHashSet();
        var available = new Queue<IConfigurationUpdatePlugIn>(pending.Where(update => !skipped.Contains(update.Key)));
        var pendingByKey = pending.ToDictionary(update => update.Key);
        while (available.TryDequeue(out var update))
        {
            foreach (var dependency in update.DependsOn.Where(dependency => skipped.Contains(dependency.Key)))
            {
                if (!IsDependencySatisfied(dependency, installedVersions, new Dictionary<Guid, IConfigurationUpdatePlugIn>()))
                {
                    skipped.Remove(dependency.Key);
                    available.Enqueue(pendingByKey[dependency.Key]);
                }
            }
        }

        return skipped;
    }

    private static async ValueTask<IReadOnlyDictionary<Guid, int>> GetInstalledVersionsAsync(IContext context)
    {
        return (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false))
            .Where(up => up.InstalledAt is not null)
            .GroupBy(up => up.Key)
            .ToDictionary(group => group.Key, group => group.Max(up => up.Version));
    }

    private async ValueTask<IReadOnlyList<IConfigurationUpdatePlugIn>> DeterminePendingUpdatesAsync(IContext context, IReadOnlyDictionary<Guid, int> installedVersions)
    {
        var initializationKey = await DetermineInitializationKeyAsync(context).ConfigureAwait(false);

        var updateStrategyProvider = this._plugInManager.GetStrategyProvider<Guid, IConfigurationUpdatePlugIn>();
        if (updateStrategyProvider is null)
        {
            // it's null when there are no plugins yet ...
            return [];
        }

        return updateStrategyProvider.AvailableStrategies
            .Where(up => up.DataInitializationKey == initializationKey)
            .Where(up => !installedVersions.TryGetValue(up.Key, out var installedVersion) || installedVersion < up.Version)
            .ToList();
    }
}
