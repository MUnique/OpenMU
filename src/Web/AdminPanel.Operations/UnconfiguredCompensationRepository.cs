// <copyright file="UnconfiguredCompensationRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Threading;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Prevents deliveries when a host has not installed a durable repository for them.</summary>
internal sealed class UnconfiguredCompensationRepository : ICompensationRepository
{
    /// <inheritdoc />
    public ValueTask<CompensationReservation> TryReserveAsync(CompensationDelivery delivery, CancellationToken cancellationToken = default) => throw CreateException();

    /// <inheritdoc />
    public ValueTask CompleteAsync(Guid id, CompensationOutcome outcome, string? message, CancellationToken cancellationToken = default) => throw CreateException();

    /// <inheritdoc />
    public ValueTask<bool> TryClosePendingAsync(Guid id, CompensationOutcome outcome, DateTime startedBefore, CancellationToken cancellationToken = default) => throw CreateException();

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<CompensationDelivery>> GetDeliveriesAsync(string campaign, CancellationToken cancellationToken = default) => throw CreateException();

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<CompensationCampaign>> GetCampaignsAsync(int limit, CancellationToken cancellationToken = default) => throw CreateException();

    private static AdminOperationException CreateException() => new("The storage of the deliveries is not configured; nothing was sent.", AdminOperationErrorKind.Unavailable);
}
