// <copyright file="AuditWriteOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Closes audit entries whose outcome was never recorded.</summary>
/// <param name="executor">The authorization and audit executor.</param>
/// <param name="audit">The audit repository.</param>
/// <param name="confirmations">The shared preview coordinator.</param>
/// <param name="settings">The write safety policy.</param>
/// <param name="time">The time provider.</param>
public sealed class AuditWriteOperations(AdminOperationExecutor executor, IAdminAuditRepository audit, AdminChangeConfirmation confirmations, AdminWriteSettings settings, TimeProvider time)
{
    /// <summary>The outcome of an entry which was closed by an administrator, because nobody knows what the operation did.</summary>
    public const string ClosedOutcome = "Closed";

    /// <summary>The age after which a pending entry counts as stuck. Before that, its operation may still be running.</summary>
    public static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(5);

    /// <summary>Closes a stuck pending audit entry with a note about what the administrator found.</summary>
    /// <param name="auditId">The audit entry.</param>
    /// <param name="note">The note about the actual state.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or the closed entry.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public async ValueTask<JsonObject> CloseAsync(Guid auditId, string note, bool apply, string? confirmationToken, CancellationToken cancellationToken)
    {
        var actor = await AdminChangeExecution.RequireAsync(executor, settings, AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(note) || note.Length > 1000)
        {
            throw new AdminOperationException("Write a note of 1 to 1000 characters about what you found.", AdminOperationErrorKind.InvalidInput);
        }

        var entry = await audit.GetAsync(auditId, cancellationToken).ConfigureAwait(false)
            ?? throw new AdminOperationException("Audit entry not found.", AdminOperationErrorKind.InvalidInput);
        if (entry.Outcome != "Pending")
        {
            throw new AdminOperationException("The entry already has an outcome.", AdminOperationErrorKind.Conflict);
        }

        if (time.GetUtcNow().UtcDateTime - entry.StartedAt < StuckAfter)
        {
            throw new AdminOperationException("The operation started less than five minutes ago and may still be running. Try again later.", AdminOperationErrorKind.Conflict);
        }

        var change = new JsonObject
        {
            ["id"] = auditId.ToString(),
            ["operation"] = entry.Operation,
            ["principal"] = entry.PrincipalName,
            ["before"] = new JsonObject { ["outcome"] = entry.Outcome },
            ["after"] = new JsonObject { ["outcome"] = ClosedOutcome, ["note"] = note },
        };
        return await AdminChangeExecution.RunAsync(
            executor,
            confirmations,
            actor,
            AdminRoles.Administrator,
            "audit_close",
            new { auditId, note },
            change,
            apply,
            confirmationToken,
            async () =>
            {
                var result = AdminAuditSanitizer.Serialize(new { note, closedBy = actor.Name });
                if (!await audit.TryClosePendingAsync(auditId, ClosedOutcome, result, cancellationToken).ConfigureAwait(false))
                {
                    throw new AdminOperationException("The entry got its outcome in the meantime.", AdminOperationErrorKind.Conflict);
                }
            },
            cancellationToken).ConfigureAwait(false);
    }
}
