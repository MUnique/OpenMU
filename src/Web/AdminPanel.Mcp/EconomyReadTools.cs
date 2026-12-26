// <copyright file="EconomyReadTools.cs" company="MUnique">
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
using MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

/// <summary>Thin MCP adapters to read the reports about the money and items of all players.</summary>
[McpServerToolType]
public sealed class EconomyReadTools
{
    /// <summary>
    /// The most rows of the items in several places, and of the identical items, so that both together stay within the
    /// maximum of one response.
    /// </summary>
    private const int MaximumDuplicateRows = AdminReadResult.MaximumRows / 2;

    private EconomyReadTools()
    {
    }

    /// <summary>Count the zen and jewels of all players in inventories and vaults, without bots and templates. Unreadable items make it partial.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="refresh">Whether to count again instead of returning a count of the last hour. A count of the last five minutes is still returned.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "economy_census", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Count the zen and jewels of all players in inventories and vaults, without bots and templates. Unreadable items make it partial.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(EconomyOperations), nameof(EconomyOperations.GetCensusAsync))]
    public static ValueTask<JsonObject> EconomyCensusAsync(
        [FromServices] EconomyOperations operations,
        CancellationToken cancellationToken,
        [Description("Count again, which reads all items, unless the last count is less than five minutes old. Otherwise, a count of the last hour is returned, see countedAt.")] bool refresh = false)
        => AdminToolExecution.ExecuteAsync(async () => AdminReadResult.From(await operations.GetCensusAsync(refresh, cancellationToken).ConfigureAwait(false)));

    /// <summary>Read the daily samples of the zen and jewels of all players. Jewels are keyed by item group and number.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="days">Number of days, 1-366.</param>
    /// <param name="offset">Number of samples to skip.</param>
    /// <param name="limit">Maximum samples, 1-100.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "economy_trend", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Read the daily samples of the zen and jewels of all players. Jewels are keyed by item group and number.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(EconomyOperations), nameof(EconomyOperations.GetTrendAsync))]
    public static ValueTask<JsonObject> EconomyTrendAsync(
        [FromServices] EconomyOperations operations,
        CancellationToken cancellationToken,
        [Description("Number of days, 1-366.")] int days = 30,
        [Description("Number of samples to skip, starting with the oldest one.")] int offset = 0,
        [Description("Maximum samples, 1-100.")] int limit = AdminReadResult.MaximumRows)
        => AdminToolExecution.ExecuteAsync(async () =>
        {
            AdminReadResult.ValidatePage(offset, limit);
            var samples = await operations.GetTrendAsync(days, cancellationToken).ConfigureAwait(false);
            return AdminReadResult.Page(samples.Skip(offset).Take(limit), samples.Count, offset, limit);
        });

    /// <summary>Find out who has an item, across all inventories and vaults, starting with the highest level.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="group">Item group.</param>
    /// <param name="number">Item number.</param>
    /// <param name="minimumLevel">Lowest item level.</param>
    /// <param name="offset">Number of entries to skip.</param>
    /// <param name="limit">Maximum entries, 1-100.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "economy_item_holders", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Find out who has an item, across all inventories and vaults, starting with the highest level.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(EconomyOperations), nameof(EconomyOperations.FindHoldersAsync))]
    public static ValueTask<JsonObject> EconomyItemHoldersAsync(
        [FromServices] EconomyOperations operations,
        CancellationToken cancellationToken,
        [Description("Item group.")] byte group,
        [Description("Item number.")] short number,
        [Description("Lowest item level.")] byte minimumLevel = 0,
        [Description("Number of entries to skip.")] int offset = 0,
        [Description("Maximum entries, 1-100.")] int limit = 50)
        => AdminToolExecution.ExecuteAsync(async () =>
        {
            var holders = await operations.FindHoldersAsync(group, number, minimumLevel, offset, limit, cancellationToken).ConfigureAwait(false);
            var result = AdminReadResult.Page(holders.Items.Select(Describe), holders.Total, offset, limit);
            result["itemName"] = holders.ItemName;
            result["pieces"] = holders.Pieces;
            return result;
        });

    /// <summary>Find items which could have been duplicated: items in more than one place, and excellent, ancient, socket or harmony items with identical options. Identical items are a hint, no proof.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="minimumOptions">Least number of options of identical items, 1-10.</param>
    /// <param name="offset">Number of groups of identical items to skip. Only the first 500 are available.</param>
    /// <param name="limit">Maximum groups, 1-100. Fewer are returned when they have many items.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "economy_duplicates", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Find items which could have been duplicated: items in more than one place, and excellent, ancient, socket or harmony items with identical options. Identical items are a hint, no proof.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(EconomyOperations), nameof(EconomyOperations.FindDuplicatesAsync))]
    public static ValueTask<JsonObject> EconomyDuplicatesAsync(
        [FromServices] EconomyOperations operations,
        CancellationToken cancellationToken,
        [Description("Least number of options of identical items, 1-10.")] int minimumOptions = 4,
        [Description("Number of groups of identical items to skip. Only the first 500 are available.")] int offset = 0,
        [Description("Maximum groups, 1-100. Fewer are returned when they have many items, so continue with nextOffset until it is null.")] int limit = 20)
        => AdminToolExecution.ExecuteAsync(async () =>
        {
            var report = await operations.FindDuplicatesAsync(minimumOptions, offset, limit, cancellationToken).ConfigureAwait(false);
            var rows = 0;
            var groups = report.Identical.TakeWhile(group => (rows += group.Items.Count) <= MaximumDuplicateRows).ToList();
            var result = AdminReadResult.Page(groups.Select(group => new { group.Total, items = group.Items.Select(Describe) }), report.IdenticalTotal, offset, limit);
            var isCut = groups.Count < report.Identical.Count || (groups.Count == limit && offset + limit < report.IdenticalTotal);
            result["nextOffset"] = isCut ? offset + groups.Count : null;
            var details = AdminReadResult.From(new { inSeveralPlaces = report.InSeveralPlaces.Take(MaximumDuplicateRows).Select(Describe), report.InSeveralPlacesTotal, report.Unreadable });
            result["inSeveralPlaces"] = details["inSeveralPlaces"]?.DeepClone();
            result["inSeveralPlacesTotal"] = details["inSeveralPlacesTotal"]?.DeepClone();
            result["unreadable"] = details["unreadable"]?.DeepClone();
            return result;
        });

    private static object Describe(HeldItem item)
        => new { item.Id, name = item.Description.Name, item.Description.Options, item.LoginName, item.CharacterName, place = item.Place.ToString(), item.Slot, item.Pieces };
}
