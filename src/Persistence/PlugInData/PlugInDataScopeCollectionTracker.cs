// <copyright file="PlugInDataScopeCollectionTracker.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;
using MUnique.OpenMU.DataModel.Composition;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Tracks the collections a data source ensures rows in, so that a reset can remove the extra rows of the
/// collections which belong to rows owned by the data source.
/// </summary>
internal sealed class PlugInDataScopeCollectionTracker
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> AggregateCollectionPropertiesByType = new();

    private readonly IContext _context;
    private readonly GameConfiguration _configuration;
    private readonly Func<Guid, bool> _isOwnedByAnotherPlugIn;
    private readonly bool _reset;
    private readonly Dictionary<object, TrackedCollection> _trackedCollections = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<object> _ensuredEntities = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataScopeCollectionTracker"/> class.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="configuration">The game configuration which owns the rows.</param>
    /// <param name="isOwnedByAnotherPlugIn">Determines whether a row with the given identifier is owned by another plug-in.</param>
    /// <param name="reset"><c>true</c> if a reset removes the extra rows of owned collections.</param>
    public PlugInDataScopeCollectionTracker(
        IContext context,
        GameConfiguration configuration,
        Func<Guid, bool> isOwnedByAnotherPlugIn,
        bool reset)
    {
        this._context = context;
        this._configuration = configuration;
        this._isOwnedByAnotherPlugIn = isOwnedByAnotherPlugIn;
        this._reset = reset;
    }

    /// <summary>
    /// Remembers an ensured row, so that its aggregate collections can be recognized.
    /// </summary>
    /// <param name="entity">The ensured row.</param>
    public void TrackEntity(object entity)
    {
        this._ensuredEntities.Add(entity);
    }

    /// <summary>
    /// Remembers a row which the data source ensures in the given collection.
    /// </summary>
    /// <param name="parent">The collection to which the row belongs.</param>
    /// <param name="entity">The ensured row.</param>
    /// <typeparam name="T">The type of the row.</typeparam>
    public void TrackEnsured<T>(ICollection<T> parent, T entity)
        where T : class
    {
        if (!this._reset)
        {
            return;
        }

        if (!this._trackedCollections.TryGetValue(parent, out var tracked))
        {
            var ensuredIds = new HashSet<Guid>();
            tracked = new TrackedCollection(
                ensuredIds,
                this.IsOwnedAggregateCollection(parent),
                () => this.GetUnownedItems(parent, ensuredIds),
                () => this.RemoveUnownedRowsAsync(parent, ensuredIds));
            this._trackedCollections.Add(parent, tracked);
        }

        var id = GetId(entity);
        if (id != Guid.Empty)
        {
            tracked.EnsuredIds.Add(id);
        }
    }

    /// <summary>
    /// Gets the rows which are not owned by this data source in collections whose parent row is owned by it.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The rows which a reset removes from owned collections.</returns>
    public IReadOnlyList<object> GetUnownedRows(CancellationToken cancellationToken = default)
    {
        if (!this._reset)
        {
            return [];
        }

        var result = new List<object>();
        foreach (var tracked in this.GetOwnedTrackedCollections())
        {
            cancellationToken.ThrowIfCancellationRequested();
            result.AddRange(tracked.GetUnowned());
        }

        return result;
    }

    /// <summary>
    /// Removes the rows which are not owned by this data source from collections whose parent row is owned by it.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The task.</returns>
    public async ValueTask RemoveUnownedRowsAsync(CancellationToken cancellationToken = default)
    {
        if (!this._reset)
        {
            return;
        }

        foreach (var tracked in this.GetOwnedTrackedCollections())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await tracked.RemoveUnownedAsync().ConfigureAwait(false);
        }
    }

    private static Guid GetId(object entity)
    {
        return entity is IIdentifiable identifiable ? identifiable.Id : Guid.Empty;
    }

    private static PropertyInfo[] GetAggregateCollectionProperties(Type type)
    {
        return AggregateCollectionPropertiesByType.GetOrAdd(
            type,
            static t => t.GetProperties(BindingFlags.FlattenHierarchy | BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.GetCustomAttribute<MemberOfAggregateAttribute>() is not null
                                   && property.PropertyType != typeof(string)
                                   && typeof(IEnumerable).IsAssignableFrom(property.PropertyType)
                                   && property.GetMethod is not null)
                .ToArray());
    }

    private IEnumerable<TrackedCollection> GetOwnedTrackedCollections()
    {
        return this._trackedCollections.Values.Where(tracked => tracked.IsOwnedAggregate);
    }

    private IEnumerable<T> GetUnowned<T>(IEnumerable<T> collection, IReadOnlySet<Guid> ensuredIds)
        where T : class
    {
        return collection.Where(item => item is IIdentifiable identifiable
                                        && !ensuredIds.Contains(identifiable.Id)
                                        && !this._isOwnedByAnotherPlugIn(identifiable.Id));
    }

    private IReadOnlyList<object> GetUnownedItems<T>(IEnumerable<T> collection, IReadOnlySet<Guid> ensuredIds)
        where T : class
    {
        return this.GetUnowned(collection, ensuredIds).Cast<object>().ToList();
    }

    private bool IsOwnedAggregateCollection(object collection)
    {
        foreach (var entity in this._ensuredEntities)
        {
            foreach (var property in GetAggregateCollectionProperties(entity.GetType()))
            {
                if (ReferenceEquals(property.GetValue(entity), collection))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private async ValueTask RemoveUnownedRowsAsync<T>(ICollection<T> collection, IReadOnlySet<Guid> ensuredIds)
        where T : class
    {
        var removedItems = this.GetUnowned(collection, ensuredIds).ToList();
        if (removedItems.Count == 0)
        {
            return;
        }

        foreach (var item in removedItems)
        {
            collection.Remove(item);
        }

        ConfigurationGraphReferences.RemoveRange(this._configuration, removedItems);
        foreach (var item in removedItems)
        {
            await this._context.DeleteAsync(item).ConfigureAwait(false);
        }
    }

    private sealed class TrackedCollection(
        HashSet<Guid> ensuredIds,
        bool isOwnedAggregate,
        Func<IReadOnlyList<object>> getUnowned,
        Func<ValueTask> removeUnowned)
    {
        public HashSet<Guid> EnsuredIds { get; } = ensuredIds;

        public bool IsOwnedAggregate { get; } = isOwnedAggregate;

        public ValueTask RemoveUnownedAsync() => removeUnowned();

        public IReadOnlyList<object> GetUnowned() => getUnowned();
    }
}
