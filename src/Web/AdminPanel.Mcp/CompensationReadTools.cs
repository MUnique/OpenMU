// <copyright file="CompensationReadTools.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp;

using System.ComponentModel;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelContextProtocol.Server;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

/// <summary>Thin MCP adapters to read the campaigns of bulk compensations.</summary>
[McpServerToolType]
public sealed class CompensationReadTools
{
    private CompensationReadTools()
    {
    }

    /// <summary>List the latest 50 compensation campaigns with the number of delivered, failed and unclear gifts.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "compensation_campaigns", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List the latest 50 compensation campaigns with the number of delivered, failed and unclear gifts.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(CompensationOperations), nameof(CompensationOperations.GetCampaignsAsync))]
    public static ValueTask<JsonObject> CompensationCampaignsAsync(
        [FromServices] CompensationOperations operations,
        CancellationToken cancellationToken)
        => AdminToolExecution.ExecuteAsync(async () => AdminReadResult.From(new { campaigns = await operations.GetCampaignsAsync(cancellationToken).ConfigureAwait(false) }));

    /// <summary>List the recipients of a compensation campaign. Pending means that it is unknown whether the gift arrived.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="campaign">Name of the campaign.</param>
    /// <param name="offset">Number of entries to skip.</param>
    /// <param name="limit">Maximum entries, 1-100.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "compensation_deliveries", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List the recipients of a compensation campaign. Pending means that it is unknown whether the gift arrived.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(CompensationOperations), nameof(CompensationOperations.GetDeliveriesAsync))]
    public static ValueTask<JsonObject> CompensationDeliveriesAsync(
        [FromServices] CompensationOperations operations,
        CancellationToken cancellationToken,
        [Description("Name of the campaign.")] string campaign,
        [Description("Number of entries to skip.")] int offset = 0,
        [Description("Maximum entries, 1-100.")] int limit = 50)
        => AdminToolExecution.ExecuteAsync(async () =>
        {
            AdminReadResult.ValidatePage(offset, limit);
            var deliveries = await operations.GetDeliveriesAsync(campaign, cancellationToken).ConfigureAwait(false);
            var rows = deliveries.Skip(offset).Take(limit)
                .Select(delivery => new { delivery.Id, delivery.RecipientName, outcome = delivery.Outcome.ToString(), delivery.Message, delivery.GiftJson, delivery.SentBy, delivery.StartedAt });
            return AdminReadResult.Page(rows, deliveries.Count, offset, limit);
        });
}
