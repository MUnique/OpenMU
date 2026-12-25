// <copyright file="EconomyOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

/// <summary>Reports about the money and items of all players. They only read the database.</summary>
/// <param name="counter">Counts the money and jewels.</param>
/// <param name="repository">The repository.</param>
/// <param name="configurations">The active game configuration.</param>
/// <param name="persistence">The persistence provider.</param>
/// <param name="duplicates">Keeps the last found duplicates.</param>
/// <param name="executor">The authorization executor.</param>
/// <param name="time">The time provider.</param>
public sealed class EconomyOperations(
    EconomyCounter counter,
    IEconomyRepository repository,
    IDataSource<GameConfiguration> configurations,
    IPersistenceContextProvider persistence,
    DuplicateScanCache duplicates,
    AdminOperationExecutor executor,
    TimeProvider time)
{
    /// <summary>The most days of a trend.</summary>
    private const int MaximumDays = 366;

    /// <summary>The most options which can be required for identical items.</summary>
    private const int MaximumOptions = 10;

    /// <summary>
    /// The most groups of identical items which are found. They are always read together, so that requests for different
    /// pages don't search again.
    /// </summary>
    private const int MaximumGroups = 500;

    /// <summary>Gets the money and jewels of all players. A count is kept for up to one hour.</summary>
    /// <param name="refresh">If set to <c>true</c>, they are counted again, unless the last count is less than five minutes old.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The money and jewels.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<EconomyCensus> GetCensusAsync(bool refresh, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        return await counter.GetCensusAsync(refresh, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Gets the daily samples of the money and jewels.</summary>
    /// <param name="days">The number of days, up to 366.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The samples, ordered by date.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<IReadOnlyList<EconomyTrendPoint>> GetTrendAsync(int days, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        if (days is < 1 or > MaximumDays)
        {
            throw new AdminOperationException($"The number of days must be between 1 and {MaximumDays}.", AdminOperationErrorKind.InvalidInput);
        }

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var samples = await repository.GetSamplesAsync(today.AddDays(1 - days), cancellationToken).ConfigureAwait(false);
        return samples.Select(sample => new EconomyTrendPoint(sample.Date, sample.InventoryZen, sample.VaultZen, JsonSerializer.Deserialize<Dictionary<string, long>>(sample.JewelsJson) ?? [])).ToList();
    }

    /// <summary>Finds out who has an item, in the inventory or vault.</summary>
    /// <param name="group">The group of the item.</param>
    /// <param name="number">The number of the item.</param>
    /// <param name="minimumLevel">The lowest item level.</param>
    /// <param name="offset">The page offset.</param>
    /// <param name="limit">The page size.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The items with their owners, starting with the highest level.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<ItemHolders> FindHoldersAsync(byte group, short number, byte minimumLevel, int offset, int limit, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        AdminReadResult.ValidatePage(offset, limit);
        using var read = new ConfigurationReadScope();
        await read.LoadAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
        var definition = CharacterItemOperations.GetDefinition(read.Configuration, group, number);
        var page = await repository.FindItemsAsync(definition.GetId(), minimumLevel, offset, limit, cancellationToken).ConfigureAwait(false);
        var describer = new StoredItemDescriber(read.Configuration);
        var items = page.Items.Select(describer.Describe).ToList();
        return new ItemHolders($"{definition.Name}", items, page.Total, items.Any(item => item.Pieces is not null) ? (long)page.Pieces : null);
    }

    /// <summary>
    /// Finds items which could have been duplicated: items in more than one place, and excellent, ancient, socket or
    /// harmony items with identical options. The found items are kept for five minutes.
    /// </summary>
    /// <param name="minimumOptions">The least number of options of identical items. Items with few options are often identical by chance.</param>
    /// <param name="offset">The number of groups of identical items to skip. Only the first 500 groups are available.</param>
    /// <param name="limit">The most groups of identical items.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The found items.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<DuplicateReport> FindDuplicatesAsync(int minimumOptions, int offset, int limit, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        AdminReadResult.ValidatePage(offset, limit);
        if (minimumOptions is < 1 or > MaximumOptions)
        {
            throw new AdminOperationException($"The number of options must be between 1 and {MaximumOptions}.", AdminOperationErrorKind.InvalidInput);
        }

        using var read = new ConfigurationReadScope();
        await read.LoadAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
        var types = new[] { ItemOptionTypes.Excellent, ItemOptionTypes.AncientOption, ItemOptionTypes.AncientBonus, ItemOptionTypes.HarmonyOption, ItemOptionTypes.SocketOption };
        var (scannedAt, scan) = await duplicates.GetAsync(
            minimumOptions,
            token => repository.FindDuplicatesAsync(types.Select(type => type.Id).ToList(), ItemOptionTypes.SocketOption.Id, minimumOptions, 0, MaximumGroups, token),
            cancellationToken).ConfigureAwait(false);
        var describer = new StoredItemDescriber(read.Configuration);
        return new DuplicateReport(
            scannedAt,
            scan.InSeveralPlaces.Select(describer.Describe).ToList(),
            scan.InSeveralPlacesTotal,
            scan.Identical.Skip(offset).Take(limit).Select(items => new IdenticalItemGroup(items.Items.Select(describer.Describe).ToList(), items.Total)).ToList(),
            scan.IdenticalTotal,
            scan.Unreadable);
    }
}
