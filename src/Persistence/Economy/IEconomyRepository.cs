// <copyright file="IEconomyRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

using System.Threading;

/// <summary>Reads the money and items of all players, and keeps a daily sample of them.</summary>
/// <remarks>
/// Accounts of bots and templates are left out. Each method reads one consistent state of the database, so that an item
/// which moves in the meantime is neither missing nor found twice.
/// </remarks>
public interface IEconomyRepository
{
    /// <summary>Gets the most items which are returned of a group of identical items.</summary>
    static int MaximumItemsPerGroup => 20;

    /// <summary>Gets the most items in more than one place which are returned, each one with all of its places.</summary>
    static int MaximumItemsInSeveralPlaces => 100;

    /// <summary>Counts the money and the specified items of all inventories and vaults.</summary>
    /// <param name="definitionIds">The identifiers of the item definitions to count.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The amounts.</returns>
    ValueTask<EconomyCount> CountAsync(IReadOnlyCollection<Guid> definitionIds, CancellationToken cancellationToken = default);

    /// <summary>Finds the items of a definition in all inventories and vaults, starting with the highest level.</summary>
    /// <param name="definitionId">The identifier of the item definition.</param>
    /// <param name="minimumLevel">The lowest item level.</param>
    /// <param name="offset">The number of items to skip.</param>
    /// <param name="limit">The most items to return.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The items.</returns>
    ValueTask<StoredItemPage> FindItemsAsync(Guid definitionId, byte minimumLevel, int offset, int limit, CancellationToken cancellationToken = default);

    /// <summary>Finds items in more than one place, and different rare items which are identical.</summary>
    /// <param name="rareOptionTypeIds">The identifiers of the option types which make an item rare. The pieces of ancient sets are rare as well.</param>
    /// <param name="socketOptionTypeId">The identifier of the type of the socket options, of which the order matters.</param>
    /// <param name="minimumOptions">The least number of options which an identical item needs to have.</param>
    /// <param name="offset">The number of groups of identical items to skip.</param>
    /// <param name="limit">The most groups of identical items to return.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The found items.</returns>
    ValueTask<DuplicateScan> FindDuplicatesAsync(IReadOnlyCollection<Guid> rareOptionTypeIds, Guid socketOptionTypeId, int minimumOptions, int offset, int limit, CancellationToken cancellationToken = default);

    /// <summary>Stores the sample of a day, and replaces an existing one.</summary>
    /// <param name="sample">The sample.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ValueTask SaveSampleAsync(EconomySample sample, CancellationToken cancellationToken = default);

    /// <summary>Gets the samples since a day, ordered by their date.</summary>
    /// <param name="from">The first day.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The samples.</returns>
    ValueTask<IReadOnlyList<EconomySample>> GetSamplesAsync(DateOnly from, CancellationToken cancellationToken = default);
}
