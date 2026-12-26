// <copyright file="ConfigurationChangeListener.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework;

using System.Collections;
using System.IO;
using Microsoft.EntityFrameworkCore.Metadata;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Class which listens to changes within the <see cref="GameConfiguration"/>,
/// updates the cached instances and publishes them to the <see cref="IConfigurationChangePublisher"/>.
/// </summary>
public class ConfigurationChangeListener : IConfigurationChangeListener
{
    private readonly Lazy<IPersistenceContextProvider> _contextProvider;
    private readonly IConfigurationChangePublisher _changePublisher;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationChangeListener"/> class.
    /// </summary>
    /// <param name="contextProvider">The context provider.</param>
    /// <param name="changePublisher">The change publisher.</param>
    public ConfigurationChangeListener(Lazy<IPersistenceContextProvider> contextProvider, IConfigurationChangePublisher changePublisher)
    {
        this._contextProvider = contextProvider;
        this._changePublisher = changePublisher;
    }

    /// <summary>
    /// Gets the providers which cache an own instance of the configuration.
    /// </summary>
    private IEnumerable<IPersistenceContextProvider> CachingProviders
        => this._contextProvider.Value is PersistenceContextProvider provider ? provider.ProvidersWithOwnCache : [this._contextProvider.Value];

    /// <inheritdoc />
    public async ValueTask ConfigurationChangedAsync(Type type, Guid id, object configuration, object? parent)
    {
        foreach (var provider in this.CachingProviders)
        {
            if (provider.RepositoryProvider is ICacheAwareRepositoryProvider cacheAwareRepositoryProvider)
            {
                await cacheAwareRepositoryProvider.UpdateCachedInstanceAsync(configuration).ConfigureAwait(false);
            }
        }

        await this._changePublisher.ConfigurationChangedAsync(type, id, configuration).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ConfigurationAddedAsync(Type type, Guid id, object configuration, object? parent, INavigationBase? parentCollectionNavigation)
    {
        if (parentCollectionNavigation?.GetCollectionAccessor() is { } collectionAccessor
            && (parent as Guid? ?? parent?.GetId()) is { } parentId)
        {
            foreach (var provider in this.CachingProviders)
            {
                using var configContext = provider.CreateNewConfigurationContext();
                var gameConfiguration = (await configContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).FirstOrDefault();
                if (gameConfiguration is null)
                {
                    return;
                }

                using var context = provider.CreateNewContext(gameConfiguration);
                var cachedParent = await context.GetByIdAsync(parentId, parentCollectionNavigation.DeclaringEntityType.ClrType).ConfigureAwait(false);

                // The cached parent may contain it already, when it was added together with its new parent,
                // because the values of the parent are assigned including its children.
                if (cachedParent is not null && !collectionAccessor.Contains(cachedParent, configuration))
                {
                    var cachedConfiguration = configContext.CreateNew(type);
                    if (cachedConfiguration is IAssignable assignable)
                    {
                        assignable.AssignValuesOf(configuration, gameConfiguration);
                    }
                    else
                    {
                        throw new InvalidOperationException($"Configuration type {type} is not assignable.");
                    }

                    collectionAccessor.Add(cachedParent, cachedConfiguration, false);
                    RefreshConfigurationCaches(provider);
                }
            }
        }

        await this._changePublisher.ConfigurationAddedAsync(type, id, configuration).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ConfigurationRemovedAsync(Type type, Guid id, object? parent, INavigationBase? parentCollectionNavigation)
    {
        foreach (var provider in this.CachingProviders)
        {
            using var configContext = provider.CreateNewConfigurationContext();
            var gameConfiguration = (await configContext.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
            using var context = provider.CreateNewContext(gameConfiguration);

            if (parentCollectionNavigation?.GetCollectionAccessor() is { } collectionAccessor
                && (parent as Guid? ?? parent?.GetId()) is { } parentId
                && await context.GetByIdAsync(parentId, parentCollectionNavigation.DeclaringEntityType.ClrType).ConfigureAwait(false) is { } cachedParent
                && collectionAccessor.GetOrCreate(cachedParent, false) is IEnumerable cachedCollection
                && cachedCollection.Cast<object>().FirstOrDefault(cachedObject => cachedObject.GetId() == id) is { } cachedEntity)
            {
                collectionAccessor.Remove(cachedParent, cachedEntity);
                RefreshConfigurationCaches(provider);
            }
        }

        await this._changePublisher.ConfigurationRemovedAsync(type, id).ConfigureAwait(false);
    }

    private static void RefreshConfigurationCaches(IPersistenceContextProvider provider)
    {
        (provider.RepositoryProvider as CacheAwareRepositoryProvider)?.RefreshConfigurationCaches();
    }
}
