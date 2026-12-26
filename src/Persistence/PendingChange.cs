// <copyright file="PendingChange.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// A change of the configuration which wasn't saved yet.
/// </summary>
public sealed record PendingChange
{
    /// <summary>
    /// Gets the kind of the change.
    /// </summary>
    public required PendingChangeKind Kind { get; init; }

    /// <summary>
    /// Gets the data model type of the object to which the changed object belongs, e.g. the item of a changed requirement.
    /// </summary>
    public required Type RootType { get; init; }

    /// <summary>
    /// Gets the identifier of the object to which the changed object belongs.
    /// </summary>
    public required Guid RootId { get; init; }

    /// <summary>
    /// Gets the name of the object to which the changed object belongs.
    /// </summary>
    public required string RootName { get; init; }

    /// <summary>
    /// Gets the data model type of the changed object.
    /// </summary>
    public required Type ObjectType { get; init; }

    /// <summary>
    /// Gets the name of the changed object.
    /// </summary>
    public required string ObjectName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the changed object is the one with the <see cref="RootId"/>.
    /// </summary>
    public required bool IsRoot { get; init; }

    /// <summary>
    /// Gets the number of the members which are added or removed together with the object.
    /// </summary>
    public int MemberCount { get; init; }

    /// <summary>
    /// Gets the key of the value, if a value changes and the previous one can be kept.
    /// </summary>
    public PendingValueKey? Key { get; init; }

    /// <summary>
    /// Gets the name of the property, if a value changes.
    /// </summary>
    public string? Property { get; init; }

    /// <summary>
    /// Gets the value of the database. For references to other objects, it's the name of the object.
    /// </summary>
    public object? Before { get; init; }

    /// <summary>
    /// Gets the new value. For references to other objects, it's the name of the object.
    /// </summary>
    public object? After { get; init; }
}
