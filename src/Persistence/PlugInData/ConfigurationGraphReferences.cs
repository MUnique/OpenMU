// <copyright file="ConfigurationGraphReferences.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using MUnique.OpenMU.DataModel.Composition;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Removes the references to deleted configuration rows from the configuration graph.
/// </summary>
/// <remarks>
/// <para>
/// Entity Framework cascades the delete of aggregate members, but persistence providers without cascades need the
/// references removed from the owning collections and navigation properties explicitly. This is also used when rows
/// of an aggregate are removed from the in-memory configuration graph before they are deleted from the database.
/// </para>
/// <para>
/// Limits: The traversal only inspects public readable properties. For non-root objects it follows only properties
/// marked with <see cref="MemberOfAggregateAttribute"/>; on <see cref="GameConfiguration"/> it inspects all public
/// properties. References are removed from collection values whose declared type is <see cref="ICollection{T}"/> or
/// <see cref="IList{T}"/>, and from single navigation properties which have a public setter. Getter-only single
/// navigation properties cannot be cleared and are left untouched. Values are considered scalars when they are value
/// types, strings or types from the <c>MUnique.OpenMU.Interfaces</c> namespace.
/// </para>
/// </remarks>
internal static class ConfigurationGraphReferences
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> AggregatePropertiesByType = new();
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> RootPropertiesByType = new();
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> ReferencePropertiesByType = new();

    /// <summary>
    /// Removes the references to the specified entity from the configuration graph.
    /// </summary>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="target">The entity which will be deleted.</param>
    public static void Remove(GameConfiguration configuration, object target)
        => RemoveRange(configuration, [target]);

    /// <summary>
    /// Removes the references to the specified entities from the configuration graph in one traversal.
    /// </summary>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="targets">The entities which will be deleted.</param>
    public static void RemoveRange(GameConfiguration configuration, IEnumerable<object> targets)
    {
        var targetList = targets.ToList();
        if (targetList.Count == 0)
        {
            return;
        }

        var targetObjects = new HashSet<object>(targetList, ReferenceEqualityComparer.Instance);
        var targetIds = targetList
            .OfType<IIdentifiable>()
            .Select(identifiable => identifiable.Id)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        Visit(configuration, targetObjects, targetIds, visited);
    }

    /// <summary>
    /// Finds the rows in the configuration graph which reference one of the specified targets.
    /// </summary>
    /// <remarks>
    /// The traversal follows the same properties and aggregate rules as <see cref="RemoveRange"/>. It reports the
    /// identifier of the nearest identifiable object which contains the reference, or <see cref="Guid.Empty"/> when
    /// the reference is not contained in an identifiable object.
    /// </remarks>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="targetIds">The identifiers of the rows which will be removed.</param>
    /// <returns>The identifiers of the rows which reference a target.</returns>
    public static IReadOnlyCollection<Guid> FindReferrerIds(GameConfiguration configuration, IReadOnlySet<Guid> targetIds)
    {
        var result = new HashSet<Guid>();
        if (targetIds.Count == 0)
        {
            return result;
        }

        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        FindReferrerIds(configuration, targetIds, null, result, visited);
        return result;
    }

    /// <summary>
    /// Collects the objects of the specified type which are reachable in the configuration graph.
    /// </summary>
    /// <remarks>
    /// The traversal follows the same properties and aggregate rules as <see cref="RemoveRange"/>.
    /// </remarks>
    /// <typeparam name="T">The type to collect.</typeparam>
    /// <param name="configuration">The game configuration.</param>
    /// <returns>The reachable objects of the specified type.</returns>
    public static IReadOnlyCollection<T> Collect<T>(GameConfiguration configuration)
        where T : class
    {
        var result = new List<T>();
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        Collect(configuration, result, visited);
        return result;
    }

    private static void FindReferrerIds(
        object current,
        IReadOnlySet<Guid> targetIds,
        IIdentifiable? owner,
        HashSet<Guid> result,
        HashSet<object> visited)
    {
        if (!visited.Add(current))
        {
            return;
        }

        var currentOwner = current is IIdentifiable identifiable && identifiable.Id != Guid.Empty
            ? identifiable
            : owner;
        var allProperties = ReferencePropertiesByType.GetOrAdd(
            current.GetType(),
            static t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.GetIndexParameters().Length == 0
                                   && !property.Name.StartsWith("Raw", StringComparison.Ordinal))
                .ToArray());

        // Inspect all public properties for direct references. A reference from a non-aggregate property, for example
        // Item.Definition, is important even though the traversal does not follow it.
        foreach (var property in allProperties)
        {
            var value = property.GetMethod?.Invoke(current, null);
            if (value is null)
            {
                continue;
            }

            if (value is IEnumerable enumerable and not string)
            {
                if (property.GetCustomAttribute<MemberOfAggregateAttribute>() is null
                    && enumerable.Cast<object?>().Any(item => item is not null && IsTargetId(item, targetIds)))
                {
                    result.Add(currentOwner?.Id ?? Guid.Empty);
                }
            }
            else if (IsTargetId(value, targetIds))
            {
                result.Add(currentOwner?.Id ?? Guid.Empty);
            }
            else
            {
                // The property is not a target and does not contain target rows.
            }
        }

        var traversalProperties = IsRoot(current.GetType())
            ? allProperties
            : GetAggregateProperties(current.GetType());
        foreach (var property in traversalProperties)
        {
            var value = property.GetMethod?.Invoke(current, null);
            if (value is null)
            {
                continue;
            }

            if (value is IEnumerable enumerable and not string)
            {
                foreach (var item in enumerable.Cast<object?>().ToList())
                {
                    if (item is not null && !IsTargetId(item, targetIds))
                    {
                        FindReferrerIds(item, targetIds, currentOwner, result, visited);
                    }
                }
            }
            else if (!IsTargetId(value, targetIds) && !IsScalar(property.PropertyType))
            {
                FindReferrerIds(value, targetIds, currentOwner, result, visited);
            }
            else
            {
                // Target rows are already handled, and scalar values cannot refer to other rows.
            }
        }
    }

    private static bool IsTargetId(object candidate, IReadOnlySet<Guid> targetIds)
    {
        return candidate is IIdentifiable identifiable && targetIds.Contains(identifiable.Id);
    }

    private static void Collect<T>(object current, List<T> result, HashSet<object> visited)
        where T : class
    {
        if (!visited.Add(current))
        {
            return;
        }

        if (current is T match)
        {
            result.Add(match);
        }

        var properties = IsRoot(current.GetType())
            ? RootPropertiesByType.GetOrAdd(current.GetType(), static t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            : GetAggregateProperties(current.GetType());
        foreach (var property in properties)
        {
            var value = property.GetMethod?.Invoke(current, null);
            if (value is null)
            {
                continue;
            }

            if (value is IEnumerable enumerable and not string)
            {
                foreach (var item in enumerable.Cast<object?>().ToList())
                {
                    if (item is not null)
                    {
                        Collect(item, result, visited);
                    }
                }
            }
            else if (!IsScalar(property.PropertyType))
            {
                Collect(value, result, visited);
            }
            else
            {
                // Scalar values cannot contain collected objects.
            }
        }
    }

    private static bool IsTarget(object candidate, IReadOnlySet<object> targets, IReadOnlySet<Guid> targetIds)
    {
        return targets.Contains(candidate)
            || (candidate is IIdentifiable identifiable && targetIds.Contains(identifiable.Id));
    }

    private static void Visit(
        object current,
        IReadOnlySet<object> targets,
        IReadOnlySet<Guid> targetIds,
        HashSet<object> visited)
    {
        if (!visited.Add(current))
        {
            return;
        }

        var properties = IsRoot(current.GetType())
            ? RootPropertiesByType.GetOrAdd(current.GetType(), static t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            : GetAggregateProperties(current.GetType());
        foreach (var property in properties)
        {
            var getter = property.GetMethod;
            var value = getter?.Invoke(current, null);
            if (value is null)
            {
                continue;
            }

            if (value is IEnumerable enumerable and not string)
            {
                if (property.PropertyType.IsGenericType
                    && (property.PropertyType.GetGenericTypeDefinition() == typeof(ICollection<>)
                        || property.PropertyType.GetGenericTypeDefinition() == typeof(IList<>)))
                {
                    RemoveFromCollection(enumerable, targets, targetIds);
                }

                foreach (var item in enumerable.Cast<object?>().ToList())
                {
                    if (item is not null && !IsTarget(item, targets, targetIds))
                    {
                        Visit(item, targets, targetIds, visited);
                    }
                }
            }
            else if (IsTarget(value, targets, targetIds))
            {
                if (property.SetMethod is not null)
                {
                    property.SetValue(current, null);
                }
            }
            else if (!IsScalar(property.PropertyType))
            {
                Visit(value, targets, targetIds, visited);
            }
            else
            {
                // Scalar values cannot reference the deleted rows.
            }
        }
    }

    private static void RemoveFromCollection(IEnumerable collection, IReadOnlySet<object> targets, IReadOnlySet<Guid> targetIds)
    {
        var matchingItems = collection.Cast<object?>()
            .Where(item => item is not null)
            .Select(item => item!)
            .Where(item => IsTarget(item, targets, targetIds))
            .ToList();
        if (matchingItems.Count == 0)
        {
            return;
        }

        if (collection is IList list)
        {
            for (var i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] is { } item && IsTarget(item, targets, targetIds))
                {
                    list.RemoveAt(i);
                }
            }

            return;
        }

        var removeMethod = collection.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(method => method.Name == "Remove"
                                      && method.GetParameters() is [{ } parameter]
                                      && parameter.ParameterType.IsAssignableFrom(matchingItems[0].GetType()));
        if (removeMethod is null)
        {
            return;
        }

        foreach (var item in matchingItems)
        {
            removeMethod.Invoke(collection, [item]);
        }
    }

    private static bool IsRoot(Type type)
    {
        return type == typeof(GameConfiguration);
    }

    private static PropertyInfo[] GetAggregateProperties(Type type)
    {
        return AggregatePropertiesByType.GetOrAdd(
            type,
            static t => t.GetProperties(BindingFlags.FlattenHierarchy | BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.GetCustomAttribute<MemberOfAggregateAttribute>() is not null)
                .ToArray());
    }

    private static bool IsScalar(Type type)
    {
        return type.IsValueType
            || type == typeof(string)
            || type.Namespace?.StartsWith("MUnique.OpenMU.Interfaces", StringComparison.Ordinal) == true;
    }
}
