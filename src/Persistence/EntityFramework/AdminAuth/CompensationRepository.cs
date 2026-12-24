// <copyright file="CompensationRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using MUnique.OpenMU.Persistence.AdminAuth;
using Npgsql;

/// <summary>Stores the deliveries of campaigns in the isolated admin schema.</summary>
/// <param name="users">The repository which owns the migrations of the admin schema.</param>
public sealed class CompensationRepository(IAdminUserRepository users) : ICompensationRepository
{
    /// <inheritdoc />
    public async ValueTask<Guid?> TryReserveAsync(CompensationDelivery delivery, CancellationToken cancellationToken = default)
    {
        await using var context = await this.CreateContextAsync(cancellationToken).ConfigureAwait(false);
        context.CompensationDeliveries.Add(delivery);
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return delivery.Id;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // There was an attempt before. It can only be repeated if it failed, and just one caller can change it back to pending.
            var existing = context.CompensationDeliveries.Where(d => d.CampaignKey == delivery.CampaignKey && d.RecipientId == delivery.RecipientId);
            var updated = await existing.Where(d => d.Outcome == CompensationOutcome.Failed)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(d => d.Outcome, CompensationOutcome.Pending)
                        .SetProperty(d => d.Message, (string?)null)
                        .SetProperty(d => d.RecipientName, delivery.RecipientName)
                        .SetProperty(d => d.SentBy, delivery.SentBy)
                        .SetProperty(d => d.StartedAt, delivery.StartedAt),
                    cancellationToken).ConfigureAwait(false);
            return updated == 1
                ? await existing.Select(d => (Guid?)d.Id).SingleAsync(cancellationToken).ConfigureAwait(false)
                : null;
        }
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
