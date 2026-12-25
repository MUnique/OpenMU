// <copyright file="EconomyCensusCache.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

using System.Threading;

/// <summary>Keeps the last count of the money and jewels, because counting reads all items of the database.</summary>
public sealed class EconomyCensusCache : IDisposable
{
    private readonly AgedValue<EconomyCensus> _census = new(census => census.CountedAt);

    /// <inheritdoc />
    public void Dispose() => this._census.Dispose();

    /// <summary>Gets the last count, or counts if there is no recent one.</summary>
    /// <param name="notBefore">The earliest time of a usable count.</param>
    /// <param name="countAsync">The function which counts.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The census.</returns>
    internal ValueTask<EconomyCensus> GetAsync(DateTime notBefore, Func<CancellationToken, ValueTask<EconomyCensus>> countAsync, CancellationToken cancellationToken)
        => this._census.GetAsync(notBefore, countAsync, cancellationToken);
}
