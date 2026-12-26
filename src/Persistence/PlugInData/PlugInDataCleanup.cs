// <copyright file="PlugInDataCleanup.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// Deletes the rows created by a plug-in, releases its adopted rows and removes their ownership entries in reverse
/// creation order.
/// </summary>
/// <param name="typeCatalog">The type catalog used to resolve the persisted entity types.</param>
/// <param name="logger">The logger.</param>
internal sealed class PlugInDataCleanup(
    PlugInTypeCatalog typeCatalog,
    ILogger logger)
{
    /// <summary>
    /// Deletes the created rows, releases the adopted rows and removes their ownership entries in reverse creation
    /// order.
    /// </summary>
    /// <remarks>
    /// Dependents have a higher creation sequence than their owners, so processing the entries in reverse order
    /// deletes child rows before their parents. Missing rows are reported and their ownership entry is removed.
    /// If the entity type of an entry cannot be resolved, it is kept with a warning so that the row is not silently
    /// left behind without an owner. Adopted rows existed before the plug-in, so they are kept and only their
    /// ownership entry is removed.
    /// </remarks>
    /// <param name="context">The persistence context.</param>
    /// <param name="configuration">The game configuration which references the rows, if available.</param>
    /// <param name="ownershipEntries">The ownership entries whose rows should be deleted or released.</param>
    /// <param name="allOwnershipEntries">All ownership entries of the configuration, including those of other plug-ins.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ownership entries which were removed.</returns>
    public async ValueTask<IReadOnlyList<PlugInDataOwnership>> DeleteOwnedRowsAsync(
        IContext context,
        GameConfiguration? configuration,
        IEnumerable<PlugInDataOwnership> ownershipEntries,
        IReadOnlyCollection<PlugInDataOwnership> allOwnershipEntries,
        CancellationToken cancellationToken = default)
    {
        var entries = ownershipEntries.ToList();
        var removedEntries = entries.Where(entry => entry.IsAdopted).ToList();
        foreach (var entry in removedEntries)
        {
            logger.LogInformation(
                "The row {EntityId} of type {EntityType} owned by plug-in {PlugInId} was adopted, so it is kept and only its ownership entry is removed.",
                entry.EntityId,
                entry.EntityType,
                entry.PlugInId);
        }

        var resolution = await this.ResolveCreatedRowsAsync(context, entries.Where(entry => !entry.IsAdopted), cancellationToken).ConfigureAwait(false);
        removedEntries.AddRange(resolution.MissingEntries);
        if (configuration is not null && resolution.Rows.Count > 0)
        {
            await this.ValidateCanDeleteAsync(context, configuration, resolution.Rows, allOwnershipEntries, cancellationToken).ConfigureAwait(false);
            ConfigurationGraphReferences.RemoveRange(configuration, resolution.Rows.Select(row => row.Entity));
        }

        foreach (var (entry, entity) in resolution.Rows)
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

    /// <summary>
    /// Checks whether the created rows of the given ownership entries can be deleted, without changing anything.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="configuration">The game configuration which references the rows.</param>
    /// <param name="ownershipEntries">The ownership entries whose rows should be deleted.</param>
    /// <param name="allOwnershipEntries">All ownership entries of the configuration, including those of other plug-ins.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The task.</returns>
    public async ValueTask ValidateCanDeleteAsync(
        IContext context,
        GameConfiguration configuration,
        IEnumerable<PlugInDataOwnership> ownershipEntries,
        IReadOnlyCollection<PlugInDataOwnership> allOwnershipEntries,
        CancellationToken cancellationToken = default)
    {
        var entries = ownershipEntries.Where(entry => !entry.IsAdopted).ToList();
        if (entries.Count == 0)
        {
            return;
        }

        var resolution = await this.ResolveCreatedRowsAsync(context, entries, cancellationToken).ConfigureAwait(false);
        if (resolution.Rows.Count > 0)
        {
            await this.ValidateCanDeleteAsync(context, configuration, resolution.Rows, allOwnershipEntries, cancellationToken).ConfigureAwait(false);
        }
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

    private static HashSet<Guid> GetOwnedIds<T>(IEnumerable<(PlugInDataOwnership Entry, object Entity)> resolvedRows)
        where T : class
    {
        return resolvedRows
            .Select(row => row.Entity)
            .OfType<T>()
            .Select(GetId)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
    }

    private static async ValueTask<int> CountPlayerItemsReferencingAsync(
        IContext context,
        GameConfiguration configuration,
        IReadOnlySet<Guid> ownedDefinitionIds,
        CancellationToken cancellationToken)
    {
        var configurationItemIds = ConfigurationGraphReferences.Collect<Item>(configuration)
            .Select(GetId)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        var playerItems = (await context.GetAsync<Item>(cancellationToken).ConfigureAwait(false))
            .Where(item => !configurationItemIds.Contains(GetId(item)))
            .Where(item => ReferencesDefinition(item, ownedDefinitionIds))
            .ToList();
        return playerItems.Count;
    }

    private static async ValueTask<int> CountPlayerAttributeReferencesAsync(
        IContext context,
        IReadOnlySet<Guid> ownedDefinitionIds,
        CancellationToken cancellationToken)
    {
        // StatAttribute and AccountAttributeGrant rows exist only in account and character data, so no configuration rows need to be excluded.
        var statAttributes = (await context.GetAsync<StatAttribute>(cancellationToken).ConfigureAwait(false))
            .Count(attribute => attribute.Definition is { } definition && ownedDefinitionIds.Contains(GetId(definition)));
        var attributeGrants = (await context.GetAsync<AccountAttributeGrant>(cancellationToken).ConfigureAwait(false))
            .Count(grant => grant.Attribute is { } attribute && ownedDefinitionIds.Contains(GetId(attribute)));
        return statAttributes + attributeGrants;
    }

    private static async ValueTask DeleteEntityAsync(IContext context, object entity)
    {
        var method = typeof(IContext)
            .GetMethod(nameof(IContext.DeleteAsync))!
            .MakeGenericMethod(entity.GetType());
        var result = (ValueTask<bool>)method.Invoke(context, [entity])!;
        await result.ConfigureAwait(false);
    }

    private async ValueTask<(List<(PlugInDataOwnership Entry, object Entity)> Rows, List<PlugInDataOwnership> MissingEntries)> ResolveCreatedRowsAsync(
        IContext context,
        IEnumerable<PlugInDataOwnership> ownershipEntries,
        CancellationToken cancellationToken)
    {
        var resolvedRows = new List<(PlugInDataOwnership Entry, object Entity)>();
        var missingEntries = new List<PlugInDataOwnership>();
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
                missingEntries.Add(entry);
            }
            else
            {
                resolvedRows.Add((entry, entity));
            }
        }

        return (resolvedRows, missingEntries);
    }

    private async ValueTask ValidateCanDeleteAsync(
        IContext context,
        GameConfiguration configuration,
        IReadOnlyCollection<(PlugInDataOwnership Entry, object Entity)> resolvedRows,
        IReadOnlyCollection<PlugInDataOwnership> allOwnershipEntries,
        CancellationToken cancellationToken)
    {
        var plugInId = resolvedRows.First().Entry.PlugInId;
        var targetIds = resolvedRows
            .Select(row => GetId(row.Entity))
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        if (targetIds.Count > 0)
        {
            var externalReferrerIds = ConfigurationGraphReferences.FindReferrerIds(configuration, targetIds)
                .Where(id => id == Guid.Empty || !targetIds.Contains(id))
                .ToList();
            if (externalReferrerIds.Count > 0)
            {
                var ownershipByEntityId = allOwnershipEntries
                    .Where(entry => entry.EntityId != Guid.Empty)
                    .GroupBy(entry => entry.EntityId)
                    .ToDictionary(group => group.Key, group => group.First());
                var otherOwnerPlugInIds = externalReferrerIds
                    .Select(id => ownershipByEntityId.GetValueOrDefault(id))
                    .Where(entry => entry is not null && entry.PlugInId != plugInId)
                    .Select(entry => entry!.PlugInId)
                    .Distinct()
                    .ToList();
                if (otherOwnerPlugInIds.Count > 0)
                {
                    var otherOwnerRowCount = externalReferrerIds
                        .Count(id => ownershipByEntityId.TryGetValue(id, out var entry) && entry.PlugInId != plugInId);
                    throw new PlugInDataInUseException(plugInId, otherOwnerPlugInIds, otherOwnerRowCount);
                }

                throw new PlugInDataInUseException(plugInId, externalReferrerIds.Count, $"{nameof(configuration)} rows which are not part of the plug-in data");
            }
        }

        await this.EnsureNotReferencedByPlayerDataAsync(context, configuration, resolvedRows, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask EnsureNotReferencedByPlayerDataAsync(
        IContext context,
        GameConfiguration configuration,
        IEnumerable<(PlugInDataOwnership Entry, object Entity)> resolvedRows,
        CancellationToken cancellationToken)
    {
        var rows = resolvedRows.ToList();
        var referencingRowCount = 0;
        var ownedItemDefinitionIds = GetOwnedIds<ItemDefinition>(rows);
        if (ownedItemDefinitionIds.Count > 0)
        {
            referencingRowCount += await CountPlayerItemsReferencingAsync(context, configuration, ownedItemDefinitionIds, cancellationToken).ConfigureAwait(false);
        }

        var ownedAttributeDefinitionIds = GetOwnedIds<AttributeDefinition>(rows);
        if (ownedAttributeDefinitionIds.Count > 0)
        {
            referencingRowCount += await CountPlayerAttributeReferencesAsync(context, ownedAttributeDefinitionIds, cancellationToken).ConfigureAwait(false);
        }

        if (referencingRowCount > 0)
        {
            throw new PlugInDataInUseException(rows.First().Entry.PlugInId, referencingRowCount);
        }
    }
}
