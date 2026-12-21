// <copyright file="PlugInDataCleanup.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// Deletes the rows owned by a plug-in and removes their ownership entries in reverse creation order.
/// </summary>
/// <param name="typeCatalog">The type catalog used to resolve the persisted entity types.</param>
/// <param name="logger">The logger.</param>
internal sealed class PlugInDataCleanup(
    PlugInTypeCatalog typeCatalog,
    ILogger logger)
{
    /// <summary>
    /// Deletes the given owned rows and their ownership entries, in reverse creation order.
    /// </summary>
    /// <remarks>
    /// Dependents have a higher creation sequence than their owners, so processing the entries in reverse order
    /// deletes child rows before their parents. Missing rows are reported and their ownership entry is removed.
    /// If the entity type of an entry cannot be resolved, it is kept with a warning so that the row is not silently
    /// left behind without an owner.
    /// </remarks>
    /// <param name="context">The persistence context.</param>
    /// <param name="configuration">The game configuration which references the rows, if available.</param>
    /// <param name="ownershipEntries">The ownership entries whose rows should be deleted.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ownership entries which were removed.</returns>
    public async ValueTask<IReadOnlyList<PlugInDataOwnership>> DeleteOwnedRowsAsync(
        IContext context,
        GameConfiguration? configuration,
        IEnumerable<PlugInDataOwnership> ownershipEntries,
        CancellationToken cancellationToken = default)
    {
        var resolvedRows = new List<(PlugInDataOwnership Entry, object Entity)>();
        var removedEntries = new List<PlugInDataOwnership>();
        foreach (var entry in ownershipEntries.OrderByDescending(entry => entry.CreationSequence))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entityType = typeCatalog.FindEntityType(entry.EntityType);
            if (entityType is null)
            {
                logger.LogWarning(
                    "Could not resolve the entity type {EntityType} of the row {EntityId} owned by plug-in {PlugInId}. Its ownership entry is kept because the row cannot be deleted.",
                    entry.EntityType,
                    entry.EntityId,
                    entry.PlugInId);
                continue;
            }

            var entity = await context.GetByIdAsync(entry.EntityId, entityType, cancellationToken).ConfigureAwait(false);
            if (entity is null)
            {
                logger.LogWarning(
                    "The row {EntityId} of type {EntityType} owned by plug-in {PlugInId} was not found. Its ownership entry is removed.",
                    entry.EntityId,
                    entry.EntityType,
                    entry.PlugInId);
                removedEntries.Add(entry);
            }
            else
            {
                resolvedRows.Add((entry, entity));
            }
        }

        if (configuration is not null && resolvedRows.Count > 0)
        {
            await this.EnsureNotReferencedByPlayerDataAsync(context, configuration, resolvedRows, cancellationToken).ConfigureAwait(false);
            ConfigurationGraphReferences.RemoveRange(configuration, resolvedRows.Select(row => row.Entity));
        }

        foreach (var (entry, entity) in resolvedRows)
        {
            await DeleteEntityAsync(context, entity).ConfigureAwait(false);
            removedEntries.Add(entry);
        }

        foreach (var entry in removedEntries)
        {
            await context.DeleteAsync(entry).ConfigureAwait(false);
        }

        return removedEntries;
    }

    private static Guid GetId(object entity)
    {
        return entity is IIdentifiable identifiable ? identifiable.Id : Guid.Empty;
    }

    private static bool ReferencesDefinition(Item item, IReadOnlySet<Guid> definitionIds)
    {
        return (item.Definition is { } definition && definitionIds.Contains(GetId(definition)))
            || (item.StorePriceItemDefinition is { } priceDefinition && definitionIds.Contains(GetId(priceDefinition)));
    }

    private static async ValueTask DeleteEntityAsync(IContext context, object entity)
    {
        var method = typeof(IContext)
            .GetMethod(nameof(IContext.DeleteAsync))!
            .MakeGenericMethod(entity.GetType());
        var result = (ValueTask<bool>)method.Invoke(context, [entity])!;
        await result.ConfigureAwait(false);
    }

    private async ValueTask EnsureNotReferencedByPlayerDataAsync(
        IContext context,
        GameConfiguration configuration,
        IEnumerable<(PlugInDataOwnership Entry, object Entity)> resolvedRows,
        CancellationToken cancellationToken)
    {
        var ownedDefinitionIds = resolvedRows
            .Select(row => row.Entity)
            .OfType<ItemDefinition>()
            .Select(GetId)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        if (ownedDefinitionIds.Count == 0)
        {
            return;
        }

        var configurationItemIds = ConfigurationGraphReferences.Collect<Item>(configuration)
            .Select(GetId)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        var playerItems = (await context.GetAsync<Item>(cancellationToken).ConfigureAwait(false))
            .Where(item => !configurationItemIds.Contains(GetId(item)))
            .Where(item => ReferencesDefinition(item, ownedDefinitionIds))
            .ToList();
        if (playerItems.Count > 0)
        {
            var plugInId = resolvedRows.First().Entry.PlugInId;
            throw new PlugInDataInUseException(plugInId, playerItems.Count);
        }
    }
}
