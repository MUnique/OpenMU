// <copyright file="InMemoryCompensationRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Threading;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>A synchronized store of deliveries for operation tests.</summary>
public sealed class InMemoryCompensationRepository : ICompensationRepository
{
    private readonly List<CompensationDelivery> _deliveries = [];
    private bool _rejectReads;

    /// <summary>Gets or sets a value indicating whether reservations should fail.</summary>
    public bool RejectReservations { get; set; }

    /// <summary>Gets or sets a value indicating whether the next reservation is stored, but its confirmation gets lost.</summary>
    public bool LoseNextConfirmation { get; set; }

    /// <summary>Gets or sets a value indicating whether the deliveries can't be read after a lost confirmation.</summary>
    public bool RejectReadsAfterLoss { get; set; }

    /// <summary>Gets or sets an action which is executed before a reservation, e.g. to simulate an overlapping campaign.</summary>
    public Action<CompensationDelivery>? BeforeReservation { get; set; }

    /// <summary>Adds a delivery.</summary>
    /// <param name="delivery">The delivery.</param>
    public void Add(CompensationDelivery delivery)
    {
        lock (this._deliveries)
        {
            this._deliveries.Add(delivery);
        }
    }

    /// <inheritdoc />
    public ValueTask<CompensationReservation> TryReserveAsync(CompensationDelivery delivery, CancellationToken cancellationToken = default)
    {
        var reservation = this.Reserve(delivery);
        if (this.LoseNextConfirmation)
        {
            this.LoseNextConfirmation = false;
            this._rejectReads = this.RejectReadsAfterLoss;
            throw new TimeoutException();
        }

        return ValueTask.FromResult(reservation);
    }

    /// <inheritdoc />
    public ValueTask CompleteAsync(Guid id, CompensationOutcome outcome, string? message, CancellationToken cancellationToken = default)
    {
        lock (this._deliveries)
        {
            var delivery = this._deliveries.Single(d => d.Id == id);
            delivery.Outcome = outcome;
            delivery.Message = message;
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask<bool> TryClosePendingAsync(Guid id, CompensationOutcome outcome, DateTime startedBefore, CancellationToken cancellationToken = default)
    {
        lock (this._deliveries)
        {
            if (this._deliveries.FirstOrDefault(d => d.Id == id && d.Outcome == CompensationOutcome.Pending && d.StartedAt < startedBefore) is not { } delivery)
            {
                return ValueTask.FromResult(false);
            }

            delivery.Outcome = outcome;
            return ValueTask.FromResult(true);
        }
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<CompensationDelivery>> GetDeliveriesAsync(string campaign, CancellationToken cancellationToken = default)
    {
        if (this._rejectReads)
        {
            throw new InvalidOperationException("Storage unavailable");
        }

        lock (this._deliveries)
        {
            return ValueTask.FromResult<IReadOnlyList<CompensationDelivery>>(this._deliveries.Where(d => d.CampaignKey == CompensationDelivery.GetCampaignKey(campaign)).OrderBy(d => d.RecipientName, StringComparer.Ordinal).ToList());
        }
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<CompensationCampaign>> GetCampaignsAsync(int limit, CancellationToken cancellationToken = default)
    {
        lock (this._deliveries)
        {
            return ValueTask.FromResult<IReadOnlyList<CompensationCampaign>>(this._deliveries.GroupBy(d => d.CampaignKey)
                .Select(group => new CompensationCampaign(group.First().Campaign, group.Max(d => d.StartedAt), Count(group, CompensationOutcome.Delivered), Count(group, CompensationOutcome.Failed), Count(group, CompensationOutcome.Pending)))
                .OrderByDescending(campaign => campaign.LastSentAt).Take(limit).ToList());
        }

        static int Count(IEnumerable<CompensationDelivery> deliveries, CompensationOutcome outcome) => deliveries.Count(d => d.Outcome == outcome);
    }

    private CompensationReservation Reserve(CompensationDelivery delivery)
    {
        this.BeforeReservation?.Invoke(delivery);
        if (this.RejectReservations)
        {
            throw new InvalidOperationException("Storage unavailable");
        }

        lock (this._deliveries)
        {
            if (this._deliveries.Any(d => d.CampaignKey == delivery.CampaignKey && d.GiftJson != delivery.GiftJson))
            {
                return new CompensationReservation(null, true);
            }

            if (this._deliveries.FirstOrDefault(d => d.CampaignKey == delivery.CampaignKey && d.RecipientId == delivery.RecipientId) is not { } existing)
            {
                this._deliveries.Add(delivery);
                return new CompensationReservation(delivery.Id, false);
            }

            if (existing.Outcome != CompensationOutcome.Failed)
            {
                return new CompensationReservation(null, false);
            }

            existing.Outcome = CompensationOutcome.Pending;
            existing.Message = null;
            (existing.SentBy, existing.StartedAt) = (delivery.SentBy, delivery.StartedAt);
            return new CompensationReservation(existing.Id, false);
        }
    }
}
