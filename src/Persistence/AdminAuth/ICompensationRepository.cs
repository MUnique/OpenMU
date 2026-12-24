// <copyright file="ICompensationRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.AdminAuth;

using System.Threading;

/// <summary>Stores which recipients got the gift of a campaign.</summary>
public interface ICompensationRepository
{
    /// <summary>
    /// Reserves the delivery to a recipient before the gift is delivered. At most one caller gets the reservation, also
    /// when several administrators send the same campaign at the same time.
    /// </summary>
    /// <param name="delivery">The delivery.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The identifier of the stored delivery, if the gift can be delivered; <c>null</c>, if the recipient already got it or could have got it.</returns>
    ValueTask<Guid?> TryReserveAsync(CompensationDelivery delivery, CancellationToken cancellationToken = default);

    /// <summary>Stores the outcome of a reserved delivery.</summary>
    /// <param name="id">The identifier of the delivery.</param>
    /// <param name="outcome">The outcome.</param>
    /// <param name="message">The reason, why the delivery failed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ValueTask CompleteAsync(Guid id, CompensationOutcome outcome, string? message, CancellationToken cancellationToken = default);

    /// <summary>Closes a delivery whose outcome isn't known.</summary>
    /// <param name="id">The identifier of the delivery.</param>
    /// <param name="outcome">The outcome which was determined by an administrator.</param>
    /// <param name="startedBefore">The delivery is only closed when it was started before this UTC time, because it could still be running.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c>, if the delivery was pending and is closed now.</returns>
    ValueTask<bool> TryClosePendingAsync(Guid id, CompensationOutcome outcome, DateTime startedBefore, CancellationToken cancellationToken = default);

    /// <summary>Gets the deliveries of a campaign, ordered by the name of the recipient.</summary>
    /// <param name="campaign">The name of the campaign.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The deliveries.</returns>
    ValueTask<IReadOnlyList<CompensationDelivery>> GetDeliveriesAsync(string campaign, CancellationToken cancellationToken = default);

    /// <summary>Gets the latest campaigns, newest first.</summary>
    /// <param name="limit">The maximum number of campaigns.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The campaigns.</returns>
    ValueTask<IReadOnlyList<CompensationCampaign>> GetCampaignsAsync(int limit, CancellationToken cancellationToken = default);
}
