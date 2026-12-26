// <copyright file="AdminAuditFilter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Restricts which audit entries are read. Values which are <c>null</c> or empty don't restrict anything.</summary>
/// <param name="Operation">A case-insensitive part of the operation name.</param>
/// <param name="Principal">A case-insensitive part of the principal's display name.</param>
/// <param name="Outcome">The exact outcome, e.g. Pending.</param>
/// <param name="Since">The inclusive UTC lower bound of the start time.</param>
/// <param name="Until">The inclusive UTC upper bound of the start time.</param>
public sealed record AdminAuditFilter(string? Operation = null, string? Principal = null, string? Outcome = null, DateTime? Since = null, DateTime? Until = null)
{
    /// <summary>Gets a filter which matches every entry.</summary>
    public static AdminAuditFilter None { get; } = new();

    /// <summary>Applies the filter to a query.</summary>
    /// <param name="entries">The entries.</param>
    /// <returns>The matching entries.</returns>
    public IQueryable<AdminAuditEntry> Apply(IQueryable<AdminAuditEntry> entries)
    {
        if (!string.IsNullOrWhiteSpace(this.Operation))
        {
            var operation = this.Operation.Trim().ToLowerInvariant();
            entries = entries.Where(e => e.Operation.ToLower().Contains(operation));
        }

        if (!string.IsNullOrWhiteSpace(this.Principal))
        {
            var principal = this.Principal.Trim().ToLowerInvariant();
            entries = entries.Where(e => e.PrincipalName.ToLower().Contains(principal));
        }

        if (!string.IsNullOrEmpty(this.Outcome))
        {
            entries = entries.Where(e => e.Outcome == this.Outcome);
        }

        if (this.Since is { } since)
        {
            entries = entries.Where(e => e.StartedAt >= since);
        }

        if (this.Until is { } until)
        {
            entries = entries.Where(e => e.StartedAt <= until);
        }

        return entries;
    }
}
