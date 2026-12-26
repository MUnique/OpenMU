// <copyright file="IPlugInDataScope.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The scope through which a <see cref="IPlugInDataSource"/> defines its data.
/// </summary>
/// <remarks>
/// Every row the data source owns must be ensured through this scope, so that its ownership is recorded. The scope
/// rejects duplicate logical keys, ambiguous adopt matches and rows without an entity identifier. Rows must be
/// identifiable entities created by the persistence context. A reset keeps rows which another plug-in owns.
/// </remarks>
public interface IPlugInDataScope
{
    /// <summary>
    /// Gets the persistence context.
    /// </summary>
    IContext Context { get; }

    /// <summary>
    /// Gets the game configuration which owns the rows. A data source reads shared configuration from it and must
    /// only change rows through this scope.
    /// </summary>
    GameConfiguration Configuration { get; }

    /// <summary>
    /// Gets the key of the data initialization which defines the configuration, or <c>null</c> if it could not be
    /// determined.
    /// </summary>
    string? InitializationKey { get; }

    /// <summary>
    /// Gets the cancellation token of the current operation.
    /// </summary>
    CancellationToken CancellationToken { get; }

    /// <summary>
    /// Gets a value indicating whether the scope is a read-only reset preview. A data source must not change existing
    /// configuration rows in that case.
    /// </summary>
    bool IsPreview { get; }

    /// <summary>
    /// Ensures a row in the given collection.
    /// </summary>
    /// <remarks>
    /// The row is resolved in this order: the ownership registry by <paramref name="logicalKey"/>, the
    /// <paramref name="adopt"/> predicate over the collection, or a new row.
    /// <paramref name="applyDefaults"/> is called for a new row, for an adopted row when the scope resets the data,
    /// and for an owned row when the scope resets the data. It is never called for an adopted row on install.
    /// Ensure child rows directly in <see cref="IPlugInDataSource.DefineAsync"/>; calling an Ensure method inside
    /// <paramref name="applyDefaults"/> throws because the callback is skipped for owned rows on install. A logical key
    /// must be unique in the data source run. More than one row which matches <paramref name="adopt"/> is rejected.
    /// </remarks>
    /// <typeparam name="T">The type of the row.</typeparam>
    /// <param name="parent">The collection to which the row belongs.</param>
    /// <param name="logicalKey">The stable logical key of the row within the plug-in.</param>
    /// <param name="adopt">An optional predicate which finds an existing row by its natural key.</param>
    /// <param name="applyDefaults">Sets all default values of the row, including references to shared core configuration.</param>
    /// <returns>The existing, adopted or created row.</returns>
    T EnsureIn<T>(
        ICollection<T> parent,
        string logicalKey,
        Func<T, bool>? adopt,
        Action<T> applyDefaults)
        where T : class;

    /// <summary>
    /// Ensures a row with a fixed persistent identity in the given collection.
    /// </summary>
    /// <remarks>
    /// Use this overload only for rows whose identifier is part of the configuration contract, for example attribute
    /// definitions which game logic resolves by <see cref="AttributeSystem.AttributeDefinition.Id"/>. A new row gets
    /// <paramref name="entityId"/> before the ownership entry is recorded; <paramref name="applyDefaults"/> must not
    /// change the identity. The other resolution and default rules are the same as for the regular EnsureIn overload.
    /// </remarks>
    /// <typeparam name="T">The type of the row.</typeparam>
    /// <param name="parent">The collection to which the row belongs.</param>
    /// <param name="logicalKey">The stable logical key of the row within the plug-in.</param>
    /// <param name="entityId">The fixed persistent identity of the row.</param>
    /// <param name="adopt">An optional predicate which finds an existing row by its natural key.</param>
    /// <param name="applyDefaults">Sets all default values of the row, except its identity.</param>
    /// <returns>The existing, adopted or created row.</returns>
    T EnsureIn<T>(
        ICollection<T> parent,
        string logicalKey,
        Guid entityId,
        Func<T, bool>? adopt,
        Action<T> applyDefaults)
        where T : class;

    /// <summary>
    /// Ensures a row which is referenced by a single navigation property instead of a collection.
    /// </summary>
    /// <remarks>
    /// The row is resolved in this order: the ownership registry by <paramref name="logicalKey"/>, the
    /// <paramref name="adopt"/> function over the configuration, or a new row. The caller attaches a returned new row
    /// to its owner. <paramref name="applyDefaults"/> is called under the same conditions as for the regular
    /// EnsureIn overload.
    /// </remarks>
    /// <typeparam name="T">The type of the row.</typeparam>
    /// <param name="logicalKey">The stable logical key of the row within the plug-in.</param>
    /// <param name="adopt">An optional function which finds an existing row by its natural key.</param>
    /// <param name="applyDefaults">Sets all default values of the row, including references to shared core configuration.</param>
    /// <returns>The existing, adopted or created row.</returns>
    ValueTask<T> EnsureAsync<T>(
        string logicalKey,
        Func<GameConfiguration, T?>? adopt,
        Action<T> applyDefaults)
        where T : class;
}
