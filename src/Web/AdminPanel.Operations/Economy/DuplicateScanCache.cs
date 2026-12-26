// <copyright file="DuplicateScanCache.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using System.Collections.Concurrent;
using System.Threading;
using MUnique.OpenMU.Persistence.Economy;

/// <summary>Keeps the last found duplicates, because the search reads all items of the database.</summary>
/// <param name="time">The time provider.</param>
public sealed class DuplicateScanCache(TimeProvider time) : IDisposable
{
    /// <summary>There is one scan for each minimum number of options, of which only a few are allowed.</summary>
    private readonly ConcurrentDictionary<int, AgedValue<TimedScan>> _scans = new();

    /// <summary>Gets the time for which a scan is kept.</summary>
    internal static TimeSpan MaximumAge => TimeSpan.FromMinutes(5);

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var scan in this._scans.Values)
        {
            scan.Dispose();
        }
    }

    /// <summary>Gets the last scan, or scans if there is no recent one.</summary>
    /// <param name="minimumOptions">The least number of options of identical items.</param>
    /// <param name="scanAsync">The function which scans.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The scan with the time of its start.</returns>
    internal ValueTask<TimedScan> GetAsync(int minimumOptions, Func<CancellationToken, ValueTask<DuplicateScan>> scanAsync, CancellationToken cancellationToken)
        => this._scans.GetOrAdd(minimumOptions, _ => new AgedValue<TimedScan>(scan => scan.ScannedAt)).GetAsync(
            time.GetUtcNow().UtcDateTime - MaximumAge,
            async token =>
            {
                var now = time.GetUtcNow().UtcDateTime;
                return new TimedScan(now, await scanAsync(token).ConfigureAwait(false));
            },
            cancellationToken);

    /// <summary>A scan with the time of its start.</summary>
    /// <param name="ScannedAt">The time.</param>
    /// <param name="Scan">The scan.</param>
    internal sealed record TimedScan(DateTime ScannedAt, DuplicateScan Scan);
}
