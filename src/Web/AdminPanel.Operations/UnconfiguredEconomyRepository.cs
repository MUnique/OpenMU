// <copyright file="UnconfiguredEconomyRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Threading;
using MUnique.OpenMU.Persistence.Economy;

/// <summary>Explains why there are no reports when a host has no database, e.g. in the demo mode.</summary>
internal sealed class UnconfiguredEconomyRepository : IEconomyRepository
{
    /// <inheritdoc />
    public ValueTask<EconomyCount> CountAsync(IReadOnlyCollection<Guid> definitionIds, CancellationToken cancellationToken = default) => throw CreateException();

    /// <inheritdoc />
    public ValueTask<StoredItemPage> FindItemsAsync(Guid definitionId, byte minimumLevel, int offset, int limit, CancellationToken cancellationToken = default) => throw CreateException();

    /// <inheritdoc />
    public ValueTask<DuplicateScan> FindDuplicatesAsync(IReadOnlyCollection<Guid> rareOptionTypeIds, Guid socketOptionTypeId, int minimumOptions, int offset, int limit, CancellationToken cancellationToken = default) => throw CreateException();

    /// <inheritdoc />
    public ValueTask SaveSampleAsync(EconomySample sample, CancellationToken cancellationToken = default) => throw CreateException();

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<EconomySample>> GetSamplesAsync(DateOnly from, CancellationToken cancellationToken = default) => throw CreateException();

    private static AdminOperationException CreateException() => new("The economy reports need a database.", AdminOperationErrorKind.Unavailable);
}
