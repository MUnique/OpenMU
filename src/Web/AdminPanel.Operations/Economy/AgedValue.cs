// <copyright file="AgedValue.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using System.Threading;

/// <summary>Keeps the last result of an expensive query. Simultaneous requests share one result.</summary>
/// <typeparam name="T">The type of the result.</typeparam>
/// <param name="getTime">Gets the time at which the state of a result was read.</param>
internal sealed class AgedValue<T>(Func<T, DateTime> getTime) : IDisposable
    where T : class
{
    private readonly SemaphoreSlim _lock = new(1);
    private T? _last;

    /// <inheritdoc />
    public void Dispose() => this._lock.Dispose();

    /// <summary>Gets the last result, or loads it if there is no recent one.</summary>
    /// <param name="notBefore">The earliest time of a usable result.</param>
    /// <param name="loadAsync">The function which loads the result.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result.</returns>
    public async ValueTask<T> GetAsync(DateTime notBefore, Func<CancellationToken, ValueTask<T>> loadAsync, CancellationToken cancellationToken)
    {
        if (this._last is { } last && getTime(last) >= notBefore)
        {
            return last;
        }

        await this._lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Somebody else could have loaded it in the meantime.
            if (this._last is not { } current || getTime(current) < notBefore)
            {
                current = await loadAsync(cancellationToken).ConfigureAwait(false);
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
