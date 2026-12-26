// <copyright file="PlugInDataScope.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The implementation of <see cref="IPlugInDataScope"/>.
/// </summary>
internal sealed class PlugInDataScope : IPlugInDataScope
{
    private readonly Guid _plugInId;
    private readonly Dictionary<string, PlugInDataOwnership> _ownershipByLogicalKey;
    private readonly Dictionary<Guid, PlugInDataOwnership> _ownershipByEntityId;
    private readonly Dictionary<string, object> _ensuredEntitiesByLogicalKey = new(StringComparer.Ordinal);
    private readonly HashSet<string> _defaultsApplied = new(StringComparer.Ordinal);
    private readonly HashSet<string> _ensuredLogicalKeys = new(StringComparer.Ordinal);
    private readonly PlugInDataScopeCollectionTracker _collectionTracker;
    private readonly bool _reset;
    private readonly bool _preview;
    private readonly CancellationToken _cancellationToken;
    private int _nextSequence;
    private bool _isApplyingDefaults;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataScope"/> class.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="initializationKey">
    /// The key of the data initialization which defines the configuration, or <c>null</c> if it is unknown.
    /// </param>
    /// <param name="plugInId">The identifier of the plug-in which owns the data.</param>
    /// <param name="ownershipEntries">The existing ownership entries of the plug-in.</param>
    /// <param name="reset"><c>true</c> to re-apply the defaults to existing rows.</param>
    /// <param name="allOwnershipEntries">
    /// All ownership entries, including those of other plug-ins. Used to enforce that a row has only one owner.
    /// When not supplied, <paramref name="ownershipEntries"/> is used.
    /// </param>
    /// <param name="preview">
    /// <c>true</c> for a read-only reset preview. It applies no defaults, creates no ownership entries and adds no
    /// rows to the configuration collections.
    /// </param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public PlugInDataScope(
        IContext context,
        GameConfiguration configuration,
        string? initializationKey,
        Guid plugInId,
        IReadOnlyCollection<PlugInDataOwnership> ownershipEntries,
        bool reset,
        IReadOnlyCollection<PlugInDataOwnership>? allOwnershipEntries = null,
        bool preview = false,
        CancellationToken cancellationToken = default)
    {
        this.Context = context;
        this.Configuration = configuration;
        this.InitializationKey = initializationKey;
        this._plugInId = plugInId;
        this._reset = reset;
        this._preview = preview;
        this._cancellationToken = cancellationToken;
        this._ownershipByLogicalKey = ownershipEntries
            .GroupBy(entry => entry.LogicalKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(entry => entry.CreationSequence).First(), StringComparer.Ordinal);
        this._ownershipByEntityId = (allOwnershipEntries ?? ownershipEntries)
            .Where(entry => entry.EntityId != Guid.Empty)
            .GroupBy(entry => entry.EntityId)
            .ToDictionary(group => group.Key, group => group.First());
        this._nextSequence = ownershipEntries.Count == 0 ? 1 : ownershipEntries.Max(entry => entry.CreationSequence) + 1;
        this._collectionTracker = new PlugInDataScopeCollectionTracker(context, configuration, this.IsOwnedByAnotherPlugIn, reset);
    }

    /// <inheritdoc />
    public IContext Context { get; }

    /// <inheritdoc />
    public GameConfiguration Configuration { get; }

    /// <inheritdoc />
    public string? InitializationKey { get; }

    /// <inheritdoc />
    public CancellationToken CancellationToken => this._cancellationToken;

    /// <inheritdoc />
    public bool IsPreview => this._preview;

    /// <summary>
    /// Gets the ownership entries which were created by this scope.
    /// </summary>
    public List<PlugInDataOwnership> NewOwnershipEntries { get; } = [];

    /// <summary>
    /// Gets the number of created rows.
    /// </summary>
    public int CreatedCount { get; private set; }

    /// <summary>
    /// Gets the number of adopted rows.
    /// </summary>
    public int AdoptedCount { get; private set; }

    /// <summary>
    /// Gets the logical keys of the rows which were adopted by this scope.
    /// </summary>
    public List<string> AdoptedLogicalKeys { get; } = [];

    /// <summary>
    /// Gets the logical keys of the rows which were created by this scope.
    /// </summary>
    public List<string> CreatedLogicalKeys { get; } = [];

    /// <summary>
    /// Gets the logical keys which were ensured by this scope.
    /// </summary>
    public IReadOnlySet<string> EnsuredLogicalKeys => this._ensuredLogicalKeys;

    /// <summary>
    /// Gets the existing ownership entries whose logical key is no longer defined by the data source.
    /// </summary>
    public IReadOnlyList<PlugInDataOwnership> StaleOwnershipEntries
        => this._ownershipByLogicalKey.Values
            .Where(entry => !this._ensuredLogicalKeys.Contains(entry.LogicalKey))
            .ToList();

    /// <inheritdoc />
    public T EnsureIn<T>(
        ICollection<T> parent,
        string logicalKey,
        Func<T, bool>? adopt,
        Action<T> applyDefaults)
        where T : class
    {
        return this.EnsureInCore(parent, logicalKey, null, adopt, applyDefaults);
    }

    /// <inheritdoc />
    public T EnsureIn<T>(
        ICollection<T> parent,
        string logicalKey,
        Guid entityId,
        Func<T, bool>? adopt,
        Action<T> applyDefaults)
        where T : class
    {
        if (entityId == Guid.Empty)
        {
            throw new ArgumentException("A nonempty identity is required.", nameof(entityId));
        }

        return this.EnsureInCore(parent, logicalKey, entityId, adopt, applyDefaults);
    }

    /// <inheritdoc />
    public async ValueTask<T> EnsureAsync<T>(
        string logicalKey,
        Func<GameConfiguration, T?>? adopt,
        Action<T> applyDefaults)
        where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalKey);
        ArgumentNullException.ThrowIfNull(applyDefaults);
        this.EnsureNotApplyingDefaults();
        this.MarkLogicalKeyEnsured(logicalKey);

        var entry = this.GetEntry(logicalKey);
        var owned = entry is null
            ? null
            : await this.GetEnsuredEntityAsync<T>(logicalKey, entry).ConfigureAwait(false);
        return this.EnsureCore(
            logicalKey,
            entry,
            owned,
            adopt is null ? null : () => adopt(this.Configuration),
            this.CreateNew<T>,
            applyDefaults);
    }

    /// <summary>
    /// Removes rows which are not owned by this plug-in from collections whose parent row is owned by it.
    /// </summary>
    /// <remarks>
    /// A reset restores the content of the owned aggregate, for example the items of an owned merchant store. It does
    /// not remove rows from collections which belong to core rows, for example the spawns of a core map, because those
    /// collections may also contain rows of other plug-ins or of the server owner. Rows owned by another plug-in are
    /// also kept.
    /// </remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The task.</returns>
    public ValueTask RemoveUnownedRowsAsync(CancellationToken cancellationToken = default)
    {
        return this._collectionTracker.RemoveUnownedRowsAsync(cancellationToken);
    }

    /// <summary>
    /// Gets the rows which are not owned by this plug-in in collections whose parent row is owned by it.
    /// </summary>
    /// <remarks>
    /// This is the read-only counterpart of <see cref="RemoveUnownedRowsAsync"/>: it reports the rows which a reset
    /// removes, without changing the configuration.
    /// </remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The rows which a reset would remove from owned collections.</returns>
    public IReadOnlyList<object> GetUnownedRows(CancellationToken cancellationToken = default)
    {
        return this._collectionTracker.GetUnownedRows(cancellationToken);
    }

    private static Guid GetId(object entity)
    {
        return entity is IIdentifiable identifiable ? identifiable.Id : Guid.Empty;
    }

    private static T? FindAdopted<T>(IEnumerable<T> parent, Func<T, bool> adopt, string logicalKey)
        where T : class
    {
        var matches = parent.Where(adopt).Take(2).ToList();
        if (matches.Count > 1)
        {
            throw new InvalidOperationException(
                $"More than one row matches the adopt predicate for logical key '{logicalKey}'. The natural key must identify one row.");
        }

        return matches.FirstOrDefault();
    }

    private async ValueTask<T?> GetEnsuredEntityAsync<T>(string logicalKey, PlugInDataOwnership entry)
        where T : class
    {
        if (this._ensuredEntitiesByLogicalKey.TryGetValue(logicalKey, out var ensured)
            && ensured is T typedEnsured)
        {
            return typedEnsured;
        }

        return await this.Context.GetByIdAsync<T>(entry.EntityId).ConfigureAwait(false);
    }

    private PlugInDataOwnership? GetEntry(string logicalKey)
    {
        return this._ownershipByLogicalKey.GetValueOrDefault(logicalKey);
    }

    private T EnsureCore<T>(
        string logicalKey,
        PlugInDataOwnership? entry,
        T? owned,
        Func<T?>? adopt,
        Func<T> create,
        Action<T> applyDefaults)
        where T : class
    {
        if (owned is not null)
        {
            return this.UseOwned(logicalKey, owned, applyDefaults);
        }

        if (adopt?.Invoke() is { } adopted)
        {
            return this.UseAdopted(logicalKey, adopted, entry, applyDefaults);
        }

        return this.UseCreated(logicalKey, create(), entry, applyDefaults);
    }

    private T EnsureInCore<T>(
        ICollection<T> parent,
        string logicalKey,
        Guid? entityId,
        Func<T, bool>? adopt,
        Action<T> applyDefaults)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalKey);
        ArgumentNullException.ThrowIfNull(applyDefaults);
        this.EnsureNotApplyingDefaults();
        this.MarkLogicalKeyEnsured(logicalKey);

        var entry = this.GetEntry(logicalKey);
        var owned = entry is null
            ? null
            : parent.FirstOrDefault(item => item is IIdentifiable identifiable && identifiable.Id == entry.EntityId);
        if (entry is not null && owned is null && this.FindInConfiguration<T>(entry.EntityId) is not null)
        {
            throw new InvalidOperationException(
                $"The row owned under logical key '{logicalKey}' is not in the given collection. A data source must not move a row to another collection under the same logical key.");
        }

        var result = this.EnsureCore(
            logicalKey,
            entry,
            owned,
            adopt is null ? null : () => FindAdopted(parent, adopt, logicalKey),
            () =>
            {
                var created = entityId.HasValue ? this.CreateNew<T>(entityId.Value) : this.CreateNew<T>();
                if (!this._preview)
                {
                    parent.Add(created);
                }

                return created;
            },
            applyDefaults);
        this._collectionTracker.TrackEnsured(parent, result);
        return result;
    }

    private T CreateNew<T>()
        where T : class
    {
        return this.CreateNew<T>(GuidV7.NewGuid());
    }

    private T CreateNew<T>(Guid id)
        where T : class
    {
        return (T)this.Context.CreateNewWithId(typeof(T), id);
    }

    private T UseOwned<T>(string logicalKey, T entity, Action<T> applyDefaults)
        where T : class
    {
        this.ApplyDefaultsOnce(logicalKey, entity, applyDefaults);
        this.RememberEnsured(logicalKey, entity);
        return entity;
    }

    private T UseAdopted<T>(string logicalKey, T entity, PlugInDataOwnership? existingEntry, Action<T> applyDefaults)
        where T : class
    {
        this.EnsureNotOwned(logicalKey, entity);
        this.AdoptedCount++;
        this.AdoptedLogicalKeys.Add(logicalKey);
        if (!this._preview)
        {
            this.RecordOwnership(logicalKey, entity, existingEntry, adopted: true);
        }

        this.ApplyDefaultsOnce(logicalKey, entity, applyDefaults);
        this.RememberEnsured(logicalKey, entity);
        return entity;
    }

    private T UseCreated<T>(string logicalKey, T entity, PlugInDataOwnership? existingEntry, Action<T> applyDefaults)
        where T : class
    {
        this.CreatedCount++;
        this.CreatedLogicalKeys.Add(logicalKey);
        if (!this._preview)
        {
            // Record the owner before applying defaults: defaults may create child rows through this scope, and a
            // dependent must have a higher creation sequence than its owner so that delete processes it first.
            this.RecordOwnership(logicalKey, entity, existingEntry, adopted: false);

            // A new row always gets its defaults, independent of whether this is an install or a reset. Install must
            // not overwrite existing rows, but it has to initialize the rows which it creates.
            this._defaultsApplied.Add(logicalKey);
            this.ApplyDefaults(entity, applyDefaults);
        }

        this.RememberEnsured(logicalKey, entity);
        return entity;
    }

    private void RememberEnsured<T>(string logicalKey, T entity)
        where T : class
    {
        if (entity is not IIdentifiable identifiable || identifiable.Id == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"The row ensured under logical key '{logicalKey}' does not have an {nameof(entity)} identifier. Plug-in data rows must be identifiable entities created by the persistence context.");
        }

        this._ensuredEntitiesByLogicalKey[logicalKey] = entity;
        this._collectionTracker.TrackEntity(entity);
    }

    private void MarkLogicalKeyEnsured(string logicalKey)
    {
        if (!this._ensuredLogicalKeys.Add(logicalKey))
        {
            throw new InvalidOperationException(
                $"The logical key '{logicalKey}' is ensured more than once in one data source run. Use a unique stable key for each row.");
        }
    }

    private object? FindInConfiguration<T>(Guid entityId)
        where T : class
    {
        if (entityId == Guid.Empty)
        {
            return null;
        }

        return ConfigurationGraphReferences.Collect<T>(this.Configuration)
            .FirstOrDefault(entity => GetId(entity) == entityId);
    }

    private void EnsureNotOwned(string logicalKey, object entity)
    {
        var entityId = GetId(entity);
        if (entityId == Guid.Empty)
        {
            return;
        }

        if (this._ownershipByEntityId.TryGetValue(entityId, out var owner)
            && (owner.PlugInId != this._plugInId
                || !string.Equals(owner.LogicalKey, logicalKey, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                $"The row of logical key '{logicalKey}' is already owned by plug-in {owner.PlugInId} under the logical key '{owner.LogicalKey}'. A configuration row can only have one owner.");
        }
    }

    private void RecordOwnership(string logicalKey, object entity, PlugInDataOwnership? existingEntry, bool adopted)
    {
        var entityId = GetId(entity);
        var entityType = entity.GetType().FullName ?? entity.GetType().Name;
        if (existingEntry is not null)
        {
            this.UpdateOwnershipEntry(existingEntry, entityId, entityType, adopted);
        }
        else
        {
            this.CreateOwnershipEntry(logicalKey, entityId, entityType, adopted);
        }
    }

    private void UpdateOwnershipEntry(PlugInDataOwnership entry, Guid entityId, string entityType, bool adopted)
    {
        var previousId = entry.EntityId;
        if (previousId != Guid.Empty
            && previousId != entityId
            && this._ownershipByEntityId.TryGetValue(previousId, out var previousOwner)
            && ReferenceEquals(previousOwner, entry))
        {
            this._ownershipByEntityId.Remove(previousId);
        }

        entry.EntityId = entityId;
        entry.EntityType = entityType;
        entry.IsAdopted = adopted;
        if (entityId != Guid.Empty)
        {
            this._ownershipByEntityId[entityId] = entry;
        }
    }

    private void CreateOwnershipEntry(string logicalKey, Guid entityId, string entityType, bool adopted)
    {
        var entry = this.Context.CreateNew<PlugInDataOwnership>();
        entry.PlugInId = this._plugInId;
        entry.LogicalKey = logicalKey;
        entry.EntityType = entityType;
        entry.EntityId = entityId;
        entry.CreationSequence = this._nextSequence++;
        entry.IsAdopted = adopted;
        this._ownershipByLogicalKey.Add(logicalKey, entry);
        if (entityId != Guid.Empty)
        {
            this._ownershipByEntityId[entityId] = entry;
        }

        this.NewOwnershipEntries.Add(entry);
    }

    private void ApplyDefaultsOnce<T>(string logicalKey, T entity, Action<T> applyDefaults)
        where T : class
    {
        // An install adopts existing rows without overwriting their values; only a reset restores the defaults.
        if (this._preview || !this._reset || !this._defaultsApplied.Add(logicalKey))
        {
            return;
        }

        this.ApplyDefaults(entity, applyDefaults);
    }

    private void ApplyDefaults<T>(T entity, Action<T> setDefaults)
        where T : class
    {
        this._isApplyingDefaults = true;
        try
        {
            setDefaults(entity);
        }
        finally
        {
            this._isApplyingDefaults = false;
        }
    }

    private void EnsureNotApplyingDefaults()
    {
        if (this._isApplyingDefaults)
        {
            throw new InvalidOperationException(
                "A data source must not ensure rows inside the applyDefaults callback. Ensure child rows directly in DefineAsync, so that they are declared on every install and reset.");
        }
    }

    private bool IsOwnedByAnotherPlugIn(Guid entityId)
    {
        return this._ownershipByEntityId.TryGetValue(entityId, out var owner)
               && owner.PlugInId != this._plugInId;
    }
}
