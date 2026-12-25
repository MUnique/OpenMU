// <copyright file="EconomyCounter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using System.Globalization;
using System.Text.Json;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Economy;

/// <summary>Counts the money and jewels of all players.</summary>
/// <param name="configurations">The active game configuration.</param>
/// <param name="persistence">The persistence provider.</param>
/// <param name="repository">The repository.</param>
/// <param name="cache">Keeps the last count.</param>
/// <param name="time">The time provider.</param>
public sealed class EconomyCounter(IDataSource<GameConfiguration> configurations, IPersistenceContextProvider persistence, IEconomyRepository repository, EconomyCensusCache cache, TimeProvider time)
{
    /// <summary>The time after which a count is not returned anymore.</summary>
    private static readonly TimeSpan MaximumAge = TimeSpan.FromHours(1);

    /// <summary>The time after which a count is not returned anymore when a new one is requested. It limits the load of the database.</summary>
    private static readonly TimeSpan MaximumAgeOfRefresh = TimeSpan.FromMinutes(5);

    /// <summary>The jewels of configurations without jewel mixes, i.e. of the older game versions.</summary>
    private static readonly ItemIdentifier[] JewelsWithoutMix =
    [
        ItemConstants.JewelOfBless,
        ItemConstants.JewelOfSoul,
        ItemConstants.JewelOfChaos,
        ItemConstants.JewelOfLife,
        ItemConstants.JewelOfCreation,
        ItemConstants.JewelOfGuardian,
        ItemConstants.JewelOfHarmony,
    ];

    /// <summary>Gets the key of a jewel in the samples.</summary>
    /// <param name="group">The group.</param>
    /// <param name="number">The number.</param>
    /// <returns>The key, e.g. <c>14-13</c>.</returns>
    public static string GetKey(byte group, short number) => string.Create(CultureInfo.InvariantCulture, $"{group}-{number}");

    /// <summary>Takes the sample of today, if there is none yet.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether a sample was taken.</returns>
    internal async ValueTask<bool> TakeDailySampleAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        if ((await repository.GetSamplesAsync(today, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return false;
        }

        // The count of a sample must be of its day.
        var census = await cache.GetAsync(today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), this.CountAsync, cancellationToken).ConfigureAwait(false);
        await repository.SaveSampleAsync(
            new EconomySample
            {
                Date = DateOnly.FromDateTime(census.CountedAt),
                CountedAt = census.CountedAt,
                InventoryZen = census.InventoryZen,
                VaultZen = census.VaultZen,
                JewelsJson = JsonSerializer.Serialize(census.Jewels.ToDictionary(jewel => GetKey(jewel.Group, jewel.Number), jewel => jewel.Pieces)),
            },
            cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Gets the last count of the money and jewels, or counts them if there is no recent one.</summary>
    /// <param name="refresh">If set to <c>true</c>, they are counted again, unless the last count is just a few minutes old.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The census.</returns>
    internal ValueTask<EconomyCensus> GetCensusAsync(bool refresh, CancellationToken cancellationToken)
        => cache.GetAsync(time.GetUtcNow().UtcDateTime - (refresh ? MaximumAgeOfRefresh : MaximumAge), this.CountAsync, cancellationToken);

    private static List<(ItemDefinition Single, ItemDefinition? Packed)> GetJewels(GameConfiguration configuration)
    {
        var jewels = configuration.JewelMixes
            .Where(mix => mix.SingleJewel is not null)
            .Select(mix => (Single: mix.SingleJewel!, Packed: mix.MixedJewel))
            .DistinctBy(jewel => jewel.Single.GetId())
            .ToList();
        var others = configuration.Items.Where(item => JewelsWithoutMix.Contains(new ItemIdentifier(item.Number, item.Group)) && jewels.All(jewel => jewel.Single.GetId() != item.GetId())).ToList();
        jewels.AddRange(others.Select(item => (item, (ItemDefinition?)null)));
        return jewels.OrderBy(jewel => jewel.Single.Group == ItemConstants.JewelOfBless.Group ? 0 : 1).ThenBy(jewel => jewel.Single.Number).ToList();
    }

    private static long CountPieces(ItemDefinition single, ItemDefinition? packed, ILookup<Guid, ItemAmount> amounts)
    {
        var pieces = amounts[single.GetId()].Sum(amount => single.Durability > 1 ? (long)amount.Durability : amount.Items);

        // The level of packed jewels is the number of their pieces: 10, 20 or 30.
        return pieces + (packed is null ? 0 : amounts[packed.GetId()].Sum(amount => amount.Items * (amount.Level + 1) * 10));
    }

    private async ValueTask<EconomyCensus> CountAsync(CancellationToken cancellationToken)
    {
        using var read = new ConfigurationReadScope();
        await read.LoadAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
        var jewels = GetJewels(read.Configuration);
        var definitions = jewels.SelectMany(jewel => new[] { jewel.Single, jewel.Packed }).OfType<ItemDefinition>().Select(item => item.GetId()).Distinct().ToList();
        var now = time.GetUtcNow().UtcDateTime;
        var count = await repository.CountAsync(definitions, cancellationToken).ConfigureAwait(false);
        var amounts = count.Items.ToLookup(amount => amount.DefinitionId);
        return new EconomyCensus(
            now,
            count.InventoryZen,
            count.VaultZen,
            count.Accounts,
            count.Characters,
            jewels.Select(jewel => new JewelAmount(jewel.Single.Group, jewel.Single.Number, $"{jewel.Single.Name}", CountPieces(jewel.Single, jewel.Packed, amounts))).ToList(),
            count.Unreadable);
    }
}
