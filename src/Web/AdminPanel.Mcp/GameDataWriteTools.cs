// <copyright file="GameDataWriteTools.cs" company="MUnique">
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

/// <summary>Thin MCP adapter to change crafting recipes and warps.</summary>
[McpServerToolType]
public sealed class GameDataWriteTools
{
    private GameDataWriteTools()
    {
    }

    /// <summary>Change the base price and base success rate of a crafting recipe after preview.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="recipeId">Recipe identifier from recipes_list.</param>
    /// <param name="money">Base price in Zen.</param>
    /// <param name="successPercent">Base success rate, 0-100.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "recipes_update", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Change the base price and base success rate of a crafting recipe after preview.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(RecipeOperations), nameof(RecipeOperations.UpdateAsync))]
    public static ValueTask<JsonObject> RecipesUpdateAsync(
        [FromServices] RecipeOperations operations,
        CancellationToken cancellationToken,
        [Description("Recipe identifier from recipes_list.")] Guid recipeId,
        [Description("Base price in Zen.")] int money,
        [Description("Base success rate, 0-100.")] int successPercent,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.UpdateAsync(recipeId, money, successPercent, apply, confirmationToken, cancellationToken));

    /// <summary>Change the price and required level of a warp after preview.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="warpId">Warp identifier from warps_list.</param>
    /// <param name="costs">Price in Zen.</param>
    /// <param name="levelRequirement">Required character level.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "warps_update", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Change the price and required level of a warp after preview.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(WarpOperations), nameof(WarpOperations.UpdateAsync))]
    public static ValueTask<JsonObject> WarpsUpdateAsync(
        [FromServices] WarpOperations operations,
        CancellationToken cancellationToken,
        [Description("Warp identifier from warps_list.")] Guid warpId,
        [Description("Price in Zen.")] int costs,
        [Description("Required character level.")] int levelRequirement,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.UpdateAsync(warpId, costs, levelRequirement, apply, confirmationToken, cancellationToken));
}
