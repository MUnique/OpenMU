// <copyright file="AuditReadOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Globalization;
using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Reads administrative audit history for administrators.</summary>
/// <param name="executor">The authorization service.</param>
/// <param name="audit">The audit repository.</param>
public sealed class AuditReadOperations(AdminOperationExecutor executor, IAdminAuditRepository audit)
{
    /// <summary>The maximum number of exported entries.</summary>
    public const int MaximumExportRows = 10_000;

    /// <summary>The outcomes of an entry.</summary>
    public static readonly IReadOnlyList<string> Outcomes = ["Pending", "Succeeded", "Refused", "Failed", AuditWriteOperations.ClosedOutcome];

    /// <summary>Reads a bounded page of audit entries, newest first.</summary>
    /// <param name="filter">The filter.</param>
    /// <param name="offset">The number of entries to skip.</param>
    /// <param name="limit">The maximum number of entries.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The audit page.</returns>
    [AdminOperation(AdminRole.Administrator)]
    public async ValueTask<JsonObject> ListAsync(AdminAuditFilter filter, int offset, int limit, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        AdminReadResult.ValidatePage(offset, limit);
        ValidateFilter(filter);
        var (items, total) = await audit.ReadAsync(filter, offset, limit, cancellationToken).ConfigureAwait(false);
        return AdminReadResult.Page(items, total, offset, limit);
    }

    /// <summary>Exports the matching audit entries as CSV, newest first.</summary>
    /// <param name="filter">The filter.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The CSV text with at most <see cref="MaximumExportRows"/> entries.</returns>
    [AdminOperation(AdminRole.Administrator)]
    [NotExposedToAgents("A file for spreadsheets; agents page through audit_list.")]
    public async ValueTask<string> ExportAsync(AdminAuditFilter filter, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        ValidateFilter(filter);

        // New entries would shift the pages while they are read, so the export stops at the current time.
        var now = DateTime.UtcNow;
        filter = filter with { Until = filter.Until < now ? filter.Until : now };
        var csv = new StringBuilder("StartedAt,CompletedAt,Principal,Frontend,Operation,Outcome,Arguments,Result\r\n");
        for (var offset = 0; offset < MaximumExportRows; offset += AdminReadResult.MaximumRows)
        {
            var (items, _) = await audit.ReadAsync(filter, offset, AdminReadResult.MaximumRows, cancellationToken).ConfigureAwait(false);
            foreach (var item in items)
            {
                csv.AppendJoin(',', new[] { Timestamp(item.StartedAt), Timestamp(item.CompletedAt), item.PrincipalName, item.Frontend, item.Operation, item.Outcome, item.ArgumentsJson, item.ResultJson }.Select(CsvText.Escape)).Append("\r\n");
            }

            if (items.Count < AdminReadResult.MaximumRows)
            {
                break;
            }
        }

        return csv.ToString();
    }

    private static string Timestamp(DateTime? value) => value?.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture) ?? string.Empty;

    private static void ValidateFilter(AdminAuditFilter filter)
    {
        if (filter.Operation?.Length > 100 || filter.Principal?.Length > 200 || (!string.IsNullOrEmpty(filter.Outcome) && !Outcomes.Contains(filter.Outcome)))
        {
            throw new AdminOperationException($"Use an outcome of {string.Join(", ", Outcomes)}, and short filter texts.", AdminOperationErrorKind.InvalidInput);
        }
    }
}
