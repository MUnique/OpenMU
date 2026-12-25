// <copyright file="GameDataReadTools.cs" company="MUnique">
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

/// <summary>Thin MCP adapter to read where items come from, crafting recipes and warps.</summary>
[McpServerToolType]
public sealed class GameDataReadTools
{
    private GameDataReadTools()
    {
    }

    /// <summary>List everything which provides an item: monsters, boxes, merchants, cash shop, crafting, ancient sets, quests and mini games, with real chances.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="group">Item group.</param>
    /// <param name="number">Item number.</param>
    /// <param name="offset">Number of entries to skip.</param>
    /// <param name="limit">Maximum entries, 1-100.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "item_sources", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List everything which provides an item: monsters, boxes, merchants, cash shop, crafting, ancient sets, quests and mini games, with real chances.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(ItemSourceOperations), nameof(ItemSourceOperations.FindAsync))]
    public static ValueTask<JsonObject> ItemSourcesAsync(
        [FromServices] ItemSourceOperations operations,
        CancellationToken cancellationToken,
        [Description("Item group.")] byte group,
        [Description("Item number.")] short number,
        [Description("Number of entries to skip.")] int offset = 0,
        [Description("Maximum entries, 1-100.")] int limit = 50)
        => AdminToolExecution.ExecuteAsync(() => operations.FindAsync(group, number, offset, limit, cancellationToken));

    /// <summary>Search the sources of items by name, e.g. a monster, map, box or merchant, to get their keys.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="query">Part of the name of the source or its map.</param>
    /// <param name="offset">Number of entries to skip.</param>
    /// <param name="limit">Maximum entries, 1-100.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "sources_search", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Search the sources of items by name, e.g. a monster, map, box or merchant, to get their keys.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(ItemSourceOperations), nameof(ItemSourceOperations.SearchSourcesAsync))]
    public static ValueTask<JsonObject> SourcesSearchAsync(
        [FromServices] ItemSourceOperations operations,
        CancellationToken cancellationToken,
        [Description("Part of the name of the source or its map.")] string query,
        [Description("Number of entries to skip.")] int offset = 0,
        [Description("Maximum entries, 1-100.")] int limit = 50)
        => AdminToolExecution.ExecuteAsync(() => operations.SearchSourcesAsync(query, offset, limit, cancellationToken));

    /// <summary>List the items which one source provides, and the real chances of its drop groups.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="key">Source key from sources_search or item_sources.</param>
    /// <param name="offset">Number of entries to skip.</param>
    /// <param name="limit">Maximum entries, 1-100.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "source_items", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List the items which one source provides, and the real chances of its drop groups.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(ItemSourceOperations), nameof(ItemSourceOperations.GetSourceAsync))]
    public static ValueTask<JsonObject> SourceItemsAsync(
        [FromServices] ItemSourceOperations operations,
        CancellationToken cancellationToken,
        [Description("Source key from sources_search or item_sources.")] string key,
        [Description("Number of entries to skip.")] int offset = 0,
        [Description("Maximum entries, 1-100.")] int limit = 50)
        => AdminToolExecution.ExecuteAsync(() => operations.GetSourceAsync(key, offset, limit, cancellationToken));

    /// <summary>List crafting recipes with price, success rate and the number of attempts they need.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="query">Optional part of the name of the recipe or NPC.</param>
    /// <param name="targetPercent">Probability in percent with which attemptsForTarget succeed at least once, 1-99.</param>
    /// <param name="offset">Number of entries to skip.</param>
    /// <param name="limit">Maximum entries, 1-100.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "recipes_list", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List crafting recipes with price, success rate and the number of attempts they need.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(RecipeOperations), nameof(RecipeOperations.ListAsync))]
    public static ValueTask<JsonObject> RecipesListAsync(
        [FromServices] RecipeOperations operations,
        CancellationToken cancellationToken,
        [Description("Optional part of the name of the recipe or NPC.")] string? query = null,
        [Description("Probability in percent with which attemptsForTarget succeed at least once, 1-99.")] int targetPercent = 90,
        [Description("Number of entries to skip.")] int offset = 0,
        [Description("Maximum entries, 1-100.")] int limit = 50)
        => AdminToolExecution.ExecuteAsync(() => operations.ListAsync(query, targetPercent, offset, limit, cancellationToken));

    /// <summary>List the warps with their price and required level.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="offset">Number of entries to skip.</param>
    /// <param name="limit">Maximum entries, 1-100.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "warps_list", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List the warps with their price and required level.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(WarpOperations), nameof(WarpOperations.ListAsync))]
    public static ValueTask<JsonObject> WarpsListAsync(
        [FromServices] WarpOperations operations,
        CancellationToken cancellationToken,
        [Description("Number of entries to skip.")] int offset = 0,
        [Description("Maximum entries, 1-100.")] int limit = 50)
        => AdminToolExecution.ExecuteAsync(() => operations.ListAsync(offset, limit, cancellationToken));
}
