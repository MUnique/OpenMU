// <copyright file="CompensationWriteTools.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp;

using System.ComponentModel;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelContextProtocol.Server;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

/// <summary>Thin MCP adapters to send gifts to many characters or accounts.</summary>
[McpServerToolType]
public sealed class CompensationWriteTools
{
    private CompensationWriteTools()
    {
    }

    /// <summary>Preview or send a gift to up to 1000 characters or accounts, online or offline. Nobody gets the gift of a campaign twice, so repeating a campaign only serves the missing recipients. A gift which does not fit into the inventory, or whose character cannot get it now, waits in the inbox of the character until the player claims it.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="campaign">Name of the campaign, at most 100 characters.</param>
    /// <param name="recipients">Names of the recipients.</param>
    /// <param name="giftType">Type of the gift. Zen and items go to a character, coins to its account.</param>
    /// <param name="areLoginNames">True for login names, false for character names.</param>
    /// <param name="amount">Amount of zen or coins.</param>
    /// <param name="item">Item group, number, level and configured options.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "compensation_send", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or send a gift to up to 1000 characters or accounts, online or offline. Nobody gets the gift of a campaign twice, so repeating a campaign only serves the missing recipients. A gift which does not fit into the inventory, or whose character cannot get it now, waits in the inbox of the character until the player claims it.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(CompensationOperations), nameof(CompensationOperations.SendAsync))]
    public static ValueTask<JsonObject> CompensationSendAsync(
        [FromServices] CompensationOperations operations,
        CancellationToken cancellationToken,
        [Description("Name of the campaign, at most 100 characters.")] string campaign,
        [Description("Names of the recipients.")] string[] recipients,
        [Description("Type of the gift. Zen and items go to a character, coins to its account.")] CompensationGiftType giftType,
        [Description("True for login names, false for character names.")] bool areLoginNames = false,
        [Description("Amount of zen or coins.")] int amount = 0,
        [Description("Item group, number, level and configured options.")] ItemSpecification? item = null,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(async () =>
        {
            var batch = await operations.SendAsync(new CompensationRequest(campaign, recipients, areLoginNames, new CompensationGift(giftType, amount, item)), apply, confirmationToken, cancellationToken).ConfigureAwait(false);
            var rows = batch.Recipients.OrderBy(recipient => recipient.Status is CompensationStatus.Ready or CompensationStatus.Delivered)
                .Take(AdminReadResult.MaximumRows)
                .Select(recipient => new { recipient.Name, recipient.LoginName, status = recipient.Status.ToString(), recipient.Message });
            return AdminReadResult.From(new
            {
                summary = apply ? "Unclear recipients may have the gift: check them, then use compensation_resolve." : "Preview only. Repeat exactly the same arguments with apply=true and the confirmationToken.",
                counts = batch.Recipients.GroupBy(recipient => recipient.Status).ToDictionary(group => group.Key.ToString(), group => group.Count()),
                recipients = rows,
                total = batch.Recipients.Count,
                batch.ConfirmationToken,
            });
        });

    /// <summary>Close a pending delivery after checking whether the recipient has the gift.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="deliveryId">Identifier from compensation_deliveries.</param>
    /// <param name="wasDelivered">True if the recipient has the gift; false allows to send it again.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "compensation_resolve", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Close a pending delivery after checking whether the recipient has the gift.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(CompensationOperations), nameof(CompensationOperations.ResolveAsync))]
    public static ValueTask<JsonObject> CompensationResolveAsync(
        [FromServices] CompensationOperations operations,
        CancellationToken cancellationToken,
        [Description("Identifier from compensation_deliveries.")] Guid deliveryId,
        [Description("True if the recipient has the gift; false allows to send it again.")] bool wasDelivered)
        => AdminToolExecution.ExecuteAsync(async () =>
        {
            await operations.ResolveAsync(deliveryId, wasDelivered, cancellationToken).ConfigureAwait(false);
            return new JsonObject { ["status"] = "applied" };
        });
}
