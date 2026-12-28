// <copyright file="DataModelDescription.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Collections;
using System.Globalization;
using System.Reflection;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// Describes the values of an object graph of the data model, so that the graphs of two persistence implementations can be compared.
/// </summary>
internal static class DataModelDescription
{
    /// <summary>
    /// Describes all configuration objects which can be reached from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The sorted values, by the names of the type and property.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Describe(GameConfiguration configuration)
        => Describe(configuration, IsConfiguration);

    /// <summary>
    /// Describes the account and all of its objects, without the ones of the configuration.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <returns>The sorted values, by the names of the type and property.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Describe(Account account)
        => Describe(account, IsPlayerData);

    /// <summary>
    /// Describes every value of the account and all of its objects, without the ones of the configuration.
    /// The values keep their object and references their target, so it's only useful for the same account in the same database.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <returns>The sorted values, by the names of the type and property.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> DescribeWithIdentities(Account account)
        => Describe(account, IsPlayerData, true);

    /// <summary>
    /// Describes every value of all configuration objects which can be reached from the configuration.
    /// The values keep their object and references their target, so it's only useful for the same configuration in the same database.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The sorted values, by the names of the type and property.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> DescribeWithIdentities(GameConfiguration configuration)
        => Describe(configuration, IsConfiguration, true);

    /// <summary>
    /// Gets all configuration objects which can be reached from the configuration.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The objects.</returns>
    public static IEnumerable<object> GetObjects(GameConfiguration configuration)
        => GetObjects(configuration, IsConfiguration);

    /// <summary>
    /// Determines the differences between two descriptions.
    /// </summary>
    /// <param name="expected">The expected description.</param>
    /// <param name="actual">The actual description.</param>
    /// <returns>The differences.</returns>
    public static IReadOnlyList<string> GetDifferences(IReadOnlyDictionary<string, IReadOnlyList<string>> expected, IReadOnlyDictionary<string, IReadOnlyList<string>> actual)
    {
        var differences = new List<string>();
        foreach (var property in expected.Keys.Union(actual.Keys).Order(StringComparer.Ordinal))
        {
            var expectedValues = expected.GetValueOrDefault(property) ?? [];
            var actualValues = actual.GetValueOrDefault(property) ?? [];
            if (!expectedValues.SequenceEqual(actualValues))
            {
                var different = expectedValues.Zip(actualValues).FirstOrDefault(pair => pair.First != pair.Second);
                differences.Add($"{property}: {expectedValues.Count} values expected, {actualValues.Count} found; first difference: '{different.First}' != '{different.Second}'");
            }
        }

        return differences;
    }

    /// <summary>
    /// Gets the type of the data model, from which the types of the persistence implementations are derived.
    /// </summary>
    /// <param name="type">The type of an object.</param>
    /// <returns>The type of the data model.</returns>
    public static Type GetModelType(Type type)
    {
        while (type.Assembly.GetName().Name!.StartsWith("MUnique.OpenMU.Persistence", StringComparison.Ordinal) && type.BaseType is { } baseType && baseType != typeof(object))
        {
            type = baseType;
        }

        return type;
    }

    /// <summary>
    /// Gets the readable properties of a type of the data model.
    /// </summary>
    /// <param name="type">The type of the data model.</param>
    /// <returns>The properties.</returns>
    public static IEnumerable<PropertyInfo> GetProperties(Type type)
        => type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.GetIndexParameters().Length == 0 && property.CanRead);

    private static bool IsConfiguration(Type type) => type.Namespace != typeof(Account).Namespace;

    private static bool IsPlayerData(Type type) => !type.Namespace!.StartsWith(typeof(GameConfiguration).Namespace!, StringComparison.Ordinal) && type != typeof(AttributeDefinition);

    private static IEnumerable<object> GetObjects(object root, Predicate<Type> isIncluded)
    {
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance) { root };
        var remaining = new Queue<object>(visited);
        while (remaining.TryDequeue(out var current))
        {
            yield return current;
            foreach (var property in GetProperties(GetModelType(current.GetType())))
            {
                foreach (var next in GetReferencedObjects(property.GetValue(current)).Where(next => isIncluded(GetModelType(next.GetType())) && visited.Add(next)))
                {
                    remaining.Enqueue(next);
                }
            }
        }
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Describe(object root, Predicate<Type> isIncluded, bool withIdentities = false)
    {
        var values = new Dictionary<string, List<string>>();
        foreach (var current in GetObjects(root, isIncluded))
        {
            var type = GetModelType(current.GetType());
            foreach (var property in GetProperties(type))
            {
                if (!withIdentities && IsDifferentInEveryDatabase(property))
                {
                    continue;
                }

                var name = $"{type.Name}.{property.Name}";
                if (!values.TryGetValue(name, out var propertyValues))
                {
                    propertyValues = [];
                    values.Add(name, propertyValues);
                }

                var value = DescribeValue(property.GetValue(current), withIdentities);
                propertyValues.Add(withIdentities ? $"{DescribeValue(current, true)}: {value}" : value);
            }
        }

        foreach (var propertyValues in values.Values)
        {
            propertyValues.Sort(StringComparer.Ordinal);
        }

        return values.ToDictionary(entry => entry.Key, entry => (IReadOnlyList<string>)entry.Value);
    }

    private static IEnumerable<object> GetReferencedObjects(object? value)
    {
        return value switch
        {
            null or string or byte[] or IDictionary => [],
            IEnumerable items => items.Cast<object?>().SelectMany(GetReferencedObjects),
            _ => GetModelType(value.GetType()).IsClass ? [value] : [],
        };
    }

    private static string DescribeValue(object? value, bool withIdentities)
    {
        switch (value)
        {
            case null:
                return "null";
            case string text:
                return text;
            case DateTime dateTime:
                return dateTime.ToString("O", CultureInfo.InvariantCulture);
            case byte[] bytes:
                return Convert.ToHexString(bytes);
            case IDictionary dictionary:
                return $"{dictionary.Count} entries";
            case IEnumerable items:
                var descriptions = items.Cast<object?>().Select(item => DescribeValue(item, withIdentities)).GroupBy(description => description).OrderBy(group => group.Key, StringComparer.Ordinal);
                return $"[{string.Join(", ", descriptions.Select(group => $"{group.Count()} x {group.Key}"))}]";
            default:
                var type = GetModelType(value.GetType());
                if (withIdentities && value is IIdentifiable identifiable)
                {
                    return $"{type.Name} {identifiable.Id}";
                }

                return type.IsClass ? type.Name : Convert.ToString(value, CultureInfo.InvariantCulture)!;
        }
    }

    private static bool IsDifferentInEveryDatabase(PropertyInfo property)
    {
        return property.PropertyType == typeof(Guid)
            || property.PropertyType == typeof(DateTime)
            || property.PropertyType == typeof(DateTime?)
            || property.Name is nameof(Account.PasswordHash)

                // The test characters start at a random position.
                or nameof(Character.PositionX)
                or nameof(Character.PositionY);
    }
}
