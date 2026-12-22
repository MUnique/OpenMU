// <copyright file="IPlugInDataScope.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The scope through which a <see cref="IPlugInDataSource"/> defines its data.
/// </summary>
/// <remarks>
/// Every row the data source owns must be ensured through this scope, so that its ownership is recorded.
/// </remarks>
public interface IPlugInDataScope
{
    /// <summary>
    /// Gets the persistence context.
    /// </summary>
    IContext Context { get; }

    /// <summary>
    /// Gets the game configuration which owns the rows.
    /// </summary>
    GameConfiguration Configuration { get; }

    /// <summary>
    /// Ensures a row in the given collection.
    /// </summary>
    /// <remarks>
    /// The row is resolved in this order: the ownership registry by <paramref name="logicalKey"/>, the
    /// <paramref name="adopt"/> predicate over the collection, or a new row.
    /// <paramref name="applyDefaults"/> is called for a new row, for an adopted row when the scope resets the data,
    /// and for an owned row when the scope resets the data. It is never called for an adopted row on install.
    /// Ensure child rows directly in <see cref="IPlugInDataSource.DefineAsync"/>; calling an Ensure method inside
    /// <paramref name="applyDefaults"/> throws because the callback is skipped for owned rows on install.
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
    /// Ensures a row which is referenced by a single navigation property instead of a collection.
    /// </summary>
    /// <remarks>
    /// The row is resolved in this order: the ownership registry by <paramref name="logicalKey"/>, the
    /// <paramref name="adopt"/> function over the configuration, or a new row. The caller attaches a returned new row
    /// to its owner. <paramref name="applyDefaults"/> is called under the same conditions as for
    /// <see cref="EnsureIn{T}"/>.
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
