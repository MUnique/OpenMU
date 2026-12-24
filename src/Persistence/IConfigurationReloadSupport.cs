// <copyright file="IConfigurationReloadSupport.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Support of a persistence context provider, which caches the configuration, to load the saved one again.
/// </summary>
public interface IConfigurationReloadSupport
{
    /// <summary>
    /// Loads the saved configuration, without changing the cached one.
    /// </summary>
    /// <param name="id">The identifier of the configuration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The saved configuration, or <c>null</c> if it doesn't exist.</returns>
    ValueTask<GameConfiguration?> LoadSavedConfigurationAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Refreshes the lookups of the cached configuration, after objects have been added to it or removed from it.
    /// </summary>
    void RefreshConfigurationCaches();

    /// <summary>
    /// Creates a provider with its own cache, for a game server which gets its own instance of the configuration.
    /// It's informed about configuration changes, until it's released or until the cache of this instance is reset.
    /// </summary>
    /// <returns>The created provider.</returns>
    IPersistenceContextProvider CreateIndependentProvider();

    /// <summary>
    /// Releases a provider which was created by <see cref="CreateIndependentProvider"/>.
    /// </summary>
    /// <param name="provider">The provider. Other ones are ignored.</param>
    void ReleaseIndependentProvider(IPersistenceContextProvider provider);
}
