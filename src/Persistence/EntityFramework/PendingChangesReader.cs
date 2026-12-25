// <copyright file="PendingChangesReader.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Reads the unsaved changes of the configuration from the change tracker of a context.
/// </summary>
internal sealed class PendingChangesReader
{
    private readonly IReadOnlyList<EntityEntry> _entries;
    private readonly IReadOnlySet<object> _acceptedAdditions;
    private readonly Dictionary<Guid, EntityEntry> _entriesById = new();
    private readonly Dictionary<IForeignKey, Dictionary<Guid, EntityEntry>> _entriesByReference = new();
    private readonly Dictionary<object, EntityEntry?> _owners = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Initializes a new instance of the <see cref="PendingChangesReader"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="acceptedAdditions">The objects which were added by changes which are accepted, but not saved.</param>
    public PendingChangesReader(DbContext context, IReadOnlySet<object>? acceptedAdditions = null)
    {
        this._acceptedAdditions = acceptedAdditions ?? new HashSet<object>();

        // This detects the changes, too.
        this._entries = context.ChangeTracker.Entries().ToList();
        foreach (var entry in this._entries.Where(entry => !IsLink(entry)))
        {
            this._entriesById.TryAdd(entry.Entity.GetId(), entry);
        }
    }

    /// <summary>
    /// Handles the current changes as if they were saved.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="additions">The set to which the added objects are added.</param>
    public static void Accept(DbContext context, ISet<object> additions)
    {
        additions.UnionWith(context.ChangeTracker.Entries().Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity));
        context.ChangeTracker.AcceptAllChanges();
    }

    /// <summary>
    /// Sets changed values back to their original ones, except references to objects which are deleted.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="keys">The keys of the values.</param>
    public static void Discard(DbContext context, IEnumerable<PendingValueKey> keys)
    {
        var propertiesById = keys.ToLookup(key => key.ObjectId, key => key.Property);
        var entries = context.ChangeTracker.Entries().ToList();
        var deletedIds = entries.Where(entry => entry.State == EntityState.Deleted && !IsLink(entry)).Select(entry => entry.Entity.GetId()).ToHashSet();
        var changed = entries.Where(entry => entry.State == EntityState.Modified && IsConfiguration(entry)).ToList();
        foreach (var entry in changed)
        {
            foreach (var property in entry.Properties.Where(property => property.IsModified && propertiesById[entry.Entity.GetId()].Contains(property.Metadata.Name)).ToList())
            {
                if (property.Metadata.IsForeignKey() && property.OriginalValue is Guid originalId && deletedIds.Contains(originalId))
                {
                    // The object doesn't exist anymore after saving, so the reference to it can't be kept.
                    continue;
                }

                property.CurrentValue = property.OriginalValue;
                property.IsModified = false;
            }
        }
    }

    /// <summary>
    /// Reads the changes.
    /// </summary>
    /// <returns>The changes.</returns>
    public IReadOnlyList<PendingChange> Read()
    {
        var changed = this._entries.Where(entry => entry.State is EntityState.Added or EntityState.Deleted or EntityState.Modified && IsConfiguration(entry)).ToList();
        var memberCounts = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        var topmost = new System.Collections.Generic.List<EntityEntry>();
        foreach (var entry in changed.Where(entry => entry.State != EntityState.Modified))
        {
            var top = this.GetTopmostOfSameState(entry);
            if (ReferenceEquals(top.Entity, entry.Entity))
            {
                topmost.Add(entry);
            }
            else
            {
                memberCounts[top.Entity] = memberCounts.GetValueOrDefault(top.Entity) + 1;
            }
        }

        return topmost.Select(entry => this.CreateObjectChange(entry, memberCounts.GetValueOrDefault(entry.Entity)))
            .Concat(changed.Where(entry => entry.State == EntityState.Modified).SelectMany(this.CreateValueChanges))
            .OrderBy(change => change.RootType.Name, StringComparer.Ordinal)
            .ThenBy(change => change.RootName, StringComparer.CurrentCulture)
            .ThenBy(change => change.RootId)
            .ThenBy(change => change.Kind)
            .ThenBy(change => change.ObjectName, StringComparer.CurrentCulture)
            .ThenBy(change => change.Property, StringComparer.Ordinal)
            .ToList();
    }

    private static bool IsConfiguration(EntityEntry entry)
        => EntityFrameworkContextBase.PublishesConfigurationChanges(entry.Metadata)
           && entry.Entity is not (ConfigurationUpdate or ConfigurationUpdateState);

    /// <summary>
    /// Determines whether the entity just links two others (many-to-many).
    /// </summary>
    private static bool IsLink(EntityEntry entry) => entry.Metadata.FindPrimaryKey() is { Properties.Count: 2 };

    private static Type GetModelType(object entity)
    {
        var type = entity.GetType();
        while (type.Assembly == typeof(PendingChangesReader).Assembly && type.BaseType is { } baseType && baseType != typeof(object))
        {
            type = baseType;
        }

        return type;
    }

    private static Guid? GetId(PropertyEntry property) => (property.CurrentValue ?? property.OriginalValue) as Guid?;

    private PendingChange CreateObjectChange(EntityEntry entry, int memberCount)
    {
        var target = IsLink(entry) ? this.GetLinked(entry, 1) ?? entry : entry;
        var root = this.GetRoot(entry);
        return new PendingChange
        {
            Kind = entry.State == EntityState.Added ? PendingChangeKind.Added : PendingChangeKind.Removed,
            RootType = GetModelType(root.Entity),
            RootId = root.Entity.GetId(),
            RootName = root.Entity.GetName(),
            ObjectType = GetModelType(target.Entity),
            ObjectName = target.Entity.GetName(),
            IsRoot = ReferenceEquals(root.Entity, target.Entity),
            MemberCount = memberCount,
        };
    }

    private IEnumerable<PendingChange> CreateValueChanges(EntityEntry entry)
    {
        var root = this.GetRoot(entry);
        var propertyToParent = EntityFrameworkContextBase.FindPropertyToParent(entry.Metadata);

        // An object which isn't saved yet is created again with another identifier, so its values couldn't be found.
        var hasStableId = !this._acceptedAdditions.Contains(entry.Entity);
        foreach (var property in entry.Properties.Where(property => property.IsModified && !Equals(property.OriginalValue, property.CurrentValue)))
        {
            var name = property.Metadata.Name;
            var (before, after) = (property.OriginalValue, property.CurrentValue);
            var canBeKept = hasStableId && property.Metadata != propertyToParent;
            if (property.Metadata.GetContainingForeignKeys().FirstOrDefault() is { } foreignKey)
            {
                if (after is Guid newId && this._entriesById.TryGetValue(newId, out var referenced) && referenced.State == EntityState.Added && !EntityFrameworkContextBase.IsSharedConfiguration(referenced.Entity))
                {
                    // The added object is listed itself.
                    continue;
                }

                // A reference to a deleted object can't be restored.
                canBeKept &= !(before is Guid oldId && this._entriesById.TryGetValue(oldId, out var previous) && previous.State == EntityState.Deleted);

                // The generated navigations of references have a prefix.
                var navigation = foreignKey.DependentToPrincipal?.Name;
                name = navigation?.StartsWith("Raw", StringComparison.Ordinal) is true ? navigation[3..] : navigation ?? name;
                (before, after) = (this.GetReferencedName(before), this.GetReferencedName(after));
            }

            yield return new PendingChange
            {
                Kind = PendingChangeKind.Modified,
                RootType = GetModelType(root.Entity),
                RootId = root.Entity.GetId(),
                RootName = root.Entity.GetName(),
                ObjectType = GetModelType(entry.Entity),
                ObjectName = entry.Entity.GetName(),
                IsRoot = ReferenceEquals(root.Entity, entry.Entity),
                Key = canBeKept ? new PendingValueKey(entry.Entity.GetId(), property.Metadata.Name) : null,
                Property = name,
                Before = before,
                After = after,
            };
        }
    }

    private object? GetReferencedName(object? id)
        => id is Guid guid && this._entriesById.TryGetValue(guid, out var entry) ? entry.Entity.GetName() : id;

    private EntityEntry GetTopmostOfSameState(EntityEntry entry)
    {
        var result = entry;
        while (!EntityFrameworkContextBase.IsSharedConfiguration(result.Entity)
               && this.GetOwner(result) is { } owner
               && owner.State == entry.State)
        {
            result = owner;
        }

        return result;
    }

    private EntityEntry GetRoot(EntityEntry entry)
    {
        var result = entry;
        while (!EntityFrameworkContextBase.IsSharedConfiguration(result.Entity)
               && this.GetOwner(result) is { Entity: not GameConfiguration } owner)
        {
            result = owner;
        }

        return result;
    }

    private EntityEntry? GetOwner(EntityEntry entry)
    {
        if (!this._owners.TryGetValue(entry.Entity, out var owner))
        {
            // It's set before searching, so objects which own each other can't lead to an endless loop.
            this._owners[entry.Entity] = null;
            owner = this.FindOwner(entry);
            this._owners[entry.Entity] = owner;
        }

        return owner;
    }

    private EntityEntry? FindOwner(EntityEntry entry)
    {
        if (IsLink(entry))
        {
            return this.GetLinked(entry, 0);
        }

        if (EntityFrameworkContextBase.FindPropertyToParent(entry.Metadata) is { } propertyToParent
            && GetId(entry.Property(propertyToParent)) is { } parentId
            && this._entriesById.TryGetValue(parentId, out var parent))
        {
            return parent;
        }

        // The owner of a single member references the member, and not the other way around.
        var id = entry.Entity.GetId();
        return entry.Metadata.GetReferencingForeignKeys()
            .Where(foreignKey => foreignKey.Properties.Count == 1)
            .Select(foreignKey => this.GetEntriesByReference(foreignKey).GetValueOrDefault(id))
            .FirstOrDefault(owner => owner is not null && !ReferenceEquals(owner.Entity, entry.Entity) && !IsLink(owner));
    }

    private EntityEntry? GetLinked(EntityEntry link, int index)
        => GetId(link.Property(link.Metadata.FindPrimaryKey()!.Properties[index])) is { } id ? this._entriesById.GetValueOrDefault(id) : null;

    private Dictionary<Guid, EntityEntry> GetEntriesByReference(IForeignKey foreignKey)
    {
        if (!this._entriesByReference.TryGetValue(foreignKey, out var result))
        {
            result = new Dictionary<Guid, EntityEntry>();
            foreach (var entry in this._entries.Where(entry => foreignKey.DeclaringEntityType.IsAssignableFrom(entry.Metadata)))
            {
                if (GetId(entry.Property(foreignKey.Properties[0])) is { } id)
                {
                    result.TryAdd(id, entry);
                }
            }

            this._entriesByReference.Add(foreignKey, result);
        }

        return result;
    }
}
