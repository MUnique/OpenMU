// <copyright file="ConfigurationObjectDuplicator.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Collections;
using System.Reflection;
using System.Threading;
using MUnique.OpenMU.DataModel.Composition;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Duplicates configuration objects.
/// </summary>
/// <remarks>
/// The members of the object, e.g. the attributes of a monster, are duplicated as well, because they can only belong
/// to one object. Other referenced objects are shared between the original and the duplicate.
/// </remarks>
public sealed class ConfigurationObjectDuplicator
{
    private readonly IContext _context;
    private readonly Dictionary<Guid, object> _references = new();
    private readonly List<(object Original, object Duplicate, Type Type)> _pairs = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationObjectDuplicator"/> class.
    /// </summary>
    /// <param name="context">The context in which the duplicate is created.</param>
    private ConfigurationObjectDuplicator(IContext context)
    {
        this._context = context;
    }

    /// <summary>
    /// Duplicates the object.
    /// </summary>
    /// <param name="original">The original with all of its members. It isn't changed.</param>
    /// <param name="type">The type of the data model.</param>
    /// <param name="context">The context in which the duplicate is created.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The duplicate.</returns>
    public static async ValueTask<object> DuplicateAsync(object original, Type type, IContext context, CancellationToken cancellationToken = default)
    {
        var duplicator = new ConfigurationObjectDuplicator(context);

        // All objects are created first, because the members may reference each other,
        // e.g. an enter gate references an exit gate of the same map.
        var duplicate = duplicator.Create(original, type);
        foreach (var pair in duplicator._pairs)
        {
            await duplicator.CopyValuesAsync(pair.Original, pair.Duplicate, pair.Type, cancellationToken).ConfigureAwait(false);
        }

        return duplicate;
    }

    private static IEnumerable<PropertyInfo> GetProperties(Type type)
        => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property is { CanRead: true, Name: not nameof(IIdentifiable.Id) } && property.GetIndexParameters().Length == 0);

    private static bool IsMember(PropertyInfo property) => property.GetCustomAttribute<MemberOfAggregateAttribute>() is not null;

    /// <summary>
    /// Gets the type of the items, if the property is a collection of the data model.
    /// </summary>
    private static Type? GetItemType(PropertyInfo property)
        => property.PropertyType is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(ICollection<>)
            ? type.GetGenericArguments()[0]
            : null;

    private static void AddToCollection(PropertyInfo property, object target, object? item)
        => property.PropertyType.GetMethod(nameof(ICollection<object>.Add))!.Invoke(property.GetValue(target), [item]);

    private object Create(object original, Type type)
    {
        var duplicate = this._context.CreateNew(type);
        this.CreateMembers(original, duplicate, type);
        return duplicate;
    }

    private void CreateMembers(object original, object duplicate, Type type)
    {
        this._pairs.Add((original, duplicate, type));
        if (original is IIdentifiable identifiable)
        {
            this._references.Add(identifiable.Id, duplicate);
        }

        foreach (var property in GetProperties(type).Where(IsMember))
        {
            if (property.GetValue(original) is not { } value)
            {
                continue;
            }

            if (GetItemType(property) is { } itemType)
            {
                foreach (var item in (IEnumerable)value)
                {
                    AddToCollection(property, duplicate, this.Create(item, itemType));
                }
            }
            else if (property.GetValue(duplicate) is { } existing)
            {
                // Some members are created together with their owner, e.g. the constant value of a power up.
                this.CreateMembers(value, existing, property.PropertyType);
            }
            else
            {
                property.SetValue(duplicate, this.Create(value, property.PropertyType));
            }
        }
    }

    private async ValueTask CopyValuesAsync(object original, object duplicate, Type type, CancellationToken cancellationToken)
    {
        foreach (var property in GetProperties(type).Where(property => !IsMember(property)))
        {
            var value = property.GetValue(original);
            if (GetItemType(property) is { } itemType)
            {
                foreach (var item in (IEnumerable?)value ?? Array.Empty<object>())
                {
                    AddToCollection(property, duplicate, await this.GetReferenceAsync(item, itemType, cancellationToken).ConfigureAwait(false));
                }
            }
            else if (property.SetMethod is not null)
            {
                property.SetValue(duplicate, await this.GetReferenceAsync(value, property.PropertyType, cancellationToken).ConfigureAwait(false));
            }
            else
            {
                // It's a calculated value.
            }
        }
    }

    /// <summary>
    /// Gets the object which is referenced by the duplicate: the duplicate of a member, or the shared object of the context.
    /// </summary>
    private async ValueTask<object?> GetReferenceAsync(object? value, Type type, CancellationToken cancellationToken)
    {
        if (value is not IIdentifiable identifiable)
        {
            return value;
        }

        if (!this._references.TryGetValue(identifiable.Id, out var reference))
        {
            reference = await this._context.GetByIdAsync(identifiable.Id, type, cancellationToken).ConfigureAwait(false) ?? value;
            this._references.Add(identifiable.Id, reference);
        }

        return reference;
    }
}
