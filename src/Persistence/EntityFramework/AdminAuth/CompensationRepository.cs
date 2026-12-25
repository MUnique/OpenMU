// <copyright file="CompensationRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Stores the deliveries of campaigns in the isolated admin schema.</summary>
/// <param name="users">The repository which owns the migrations of the admin schema.</param>
public sealed class CompensationRepository(IAdminUserRepository users) : ICompensationRepository
{
    /// <inheritdoc />
    public async ValueTask<CompensationReservation> TryReserveAsync(CompensationDelivery delivery, CancellationToken cancellationToken = default)
    {
        await using var context = await this.CreateContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        // The reservations of a campaign are made one after another, so that two overlapping campaigns with
        // the same name can't store different gifts. The lock is released at the end of the transaction.
        await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({delivery.CampaignKey}, 0))", cancellationToken).ConfigureAwait(false);
        if (await context.CompensationDeliveries.AnyAsync(d => d.CampaignKey == delivery.CampaignKey && d.GiftJson != delivery.GiftJson, cancellationToken).ConfigureAwait(false))
        {
            return new CompensationReservation(null, true);
        }

        var existing = await context.CompensationDeliveries.FirstOrDefaultAsync(d => d.CampaignKey == delivery.CampaignKey && d.RecipientId == delivery.RecipientId, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            existing = delivery;
            context.CompensationDeliveries.Add(delivery);
        }
        else if (existing.Outcome == CompensationOutcome.Failed)
        {
            // A failed attempt can be repeated.
            existing.Outcome = CompensationOutcome.Pending;
            existing.Message = null;
            existing.RecipientName = delivery.RecipientName;
            existing.SentBy = delivery.SentBy;
            existing.StartedAt = delivery.StartedAt;
        }
        else
        {
            return new CompensationReservation(null, false);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new CompensationReservation(existing.Id, false);
    }

    /// <inheritdoc />
    public async ValueTask CompleteAsync(Guid id, CompensationOutcome outcome, string? message, CancellationToken cancellationToken = default)
    {
        await using var context = await this.CreateContextAsync(cancellationToken).ConfigureAwait(false);
        await context.CompensationDeliveries.Where(d => d.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(d => d.Outcome, outcome).SetProperty(d => d.Message, message), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryClosePendingAsync(Guid id, CompensationOutcome outcome, DateTime startedBefore, CancellationToken cancellationToken = default)
    {
        await using var context = await this.CreateContextAsync(cancellationToken).ConfigureAwait(false);
        return await context.CompensationDeliveries.Where(d => d.Id == id && d.Outcome == CompensationOutcome.Pending && d.StartedAt < startedBefore)
            .ExecuteUpdateAsync(set => set.SetProperty(d => d.Outcome, outcome), cancellationToken).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<CompensationDelivery>> GetDeliveriesAsync(string campaign, CancellationToken cancellationToken = default)
    {
        var key = CompensationDelivery.GetCampaignKey(campaign);
        await using var context = await this.CreateContextAsync(cancellationToken).ConfigureAwait(false);
        return await context.CompensationDeliveries.AsNoTracking().Where(d => d.CampaignKey == key)
            .OrderBy(d => d.RecipientName).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<CompensationCampaign>> GetCampaignsAsync(int limit, CancellationToken cancellationToken = default)
    {
        await using var context = await this.CreateContextAsync(cancellationToken).ConfigureAwait(false);
        var rows = await context.CompensationDeliveries.GroupBy(d => d.CampaignKey)
            .Select(deliveries => new
            {
                Name = deliveries.Min(d => d.Campaign)!,
                LastSentAt = deliveries.Max(d => d.StartedAt),
                Delivered = deliveries.Count(d => d.Outcome == CompensationOutcome.Delivered),
                Failed = deliveries.Count(d => d.Outcome == CompensationOutcome.Failed),
                Pending = deliveries.Count(d => d.Outcome == CompensationOutcome.Pending),
            })
            .OrderByDescending(row => row.LastSentAt).Take(limit).ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.Select(row => new CompensationCampaign(row.Name, row.LastSentAt, row.Delivered, row.Failed, row.Pending)).ToList();
    }

    private async ValueTask<AdminPanelContext> CreateContextAsync(CancellationToken cancellationToken)
    {
        if (!await users.EnsureStorageAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The storage of the admin panel is unavailable; nothing was sent.");
        }

        return new AdminPanelContext();
    }
}
