// <copyright file="EconomyCensusCache.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using System.Threading;

/// <summary>Keeps the last count of the money and jewels, because counting reads all items of the database.</summary>
/// <param name="time">The time provider.</param>
public sealed class EconomyCensusCache(TimeProvider time) : IDisposable
{
    /// <summary>The time after which a count is not returned anymore.</summary>
    private static readonly TimeSpan MaximumAge = TimeSpan.FromHours(1);

    private readonly SemaphoreSlim _lock = new(1);
    private EconomyCensus? _last;

    /// <inheritdoc />
    public void Dispose() => this._lock.Dispose();

    /// <summary>Gets the last count, or counts if there is no recent one.</summary>
    /// <param name="refresh">If set to <c>true</c>, a count which started before this call is not returned.</param>
    /// <param name="countAsync">The function which counts.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The census.</returns>
    internal async ValueTask<EconomyCensus> GetAsync(bool refresh, Func<CancellationToken, ValueTask<EconomyCensus>> countAsync, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var isUsable = (EconomyCensus? census) => census is not null && (refresh ? census.CountedAt > now : census.CountedAt > now - MaximumAge);
        if (this._last is { } last && isUsable(last))
        {
            return last;
        }

        await this._lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Somebody else could have counted in the meantime.
            if (this._last is not { } current || !isUsable(current))
            {
                current = await countAsync(cancellationToken).ConfigureAwait(false);
                this._last = current;
            }

            return current;
        }
        finally
        {
            this._lock.Release();
        }
    }
}
