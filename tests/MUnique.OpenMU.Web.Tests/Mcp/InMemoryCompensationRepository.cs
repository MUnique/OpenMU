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

    /// <summary>Gets or sets a value indicating whether reservations should fail.</summary>
    public bool RejectReservations { get; set; }

    /// <inheritdoc />
    public ValueTask<Guid?> TryReserveAsync(CompensationDelivery delivery, CancellationToken cancellationToken = default)
    {
        if (this.RejectReservations)
        {
            throw new InvalidOperationException("Storage unavailable");
        }

        lock (this._deliveries)
        {
            if (this._deliveries.FirstOrDefault(d => d.CampaignKey == delivery.CampaignKey && d.RecipientId == delivery.RecipientId) is not { } existing)
            {
                this._deliveries.Add(delivery);
                return ValueTask.FromResult<Guid?>(delivery.Id);
            }

            if (existing.Outcome != CompensationOutcome.Failed)
            {
                return ValueTask.FromResult<Guid?>(null);
            }

            existing.Outcome = CompensationOutcome.Pending;
            existing.Message = null;
            existing.StartedAt = delivery.StartedAt;
            return ValueTask.FromResult<Guid?>(existing.Id);
        }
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
}
