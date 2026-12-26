// <copyright file="CharacterReadTools.cs" company="MUnique">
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
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>Thin MCP adapters which read what's needed to edit characters.</summary>
[McpServerToolType]
public sealed class CharacterReadTools
{
    private CharacterReadTools()
    {
    }

    /// <summary>Reads the saved data of a character.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact character name.</param>
    /// <returns>The details.</returns>
    [McpServerTool(Name = "characters_details", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Read the saved place, stats, possible skills, quests and items with their options of one character. The data of an online character may be outdated.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(CharacterReadOperations), nameof(CharacterReadOperations.GetDetailsAsync))]
    public static ValueTask<JsonObject> CharactersDetailsAsync(
        [FromServices] CharacterReadOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact character name.")] string characterName)
        => AdminToolExecution.ExecuteAsync(async () => AdminReadResult.From(await operations.GetDetailsAsync(characterName, cancellationToken).ConfigureAwait(false)));

    /// <summary>Reads which pieces of ancient sets a character owns.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact character name.</param>
    /// <param name="offset">The number of sets to skip.</param>
    /// <param name="limit">The page size.</param>
    /// <returns>The page of sets.</returns>
    [McpServerTool(Name = "characters_ancient_sets", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Read which pieces of the ancient sets a character has equipped, in its inventory and in the vault. The most complete sets come first; pieces with zero counts are missing.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(CharacterReadOperations), nameof(CharacterReadOperations.GetAncientSetsAsync))]
    public static ValueTask<JsonObject> CharactersAncientSetsAsync(
        [FromServices] CharacterReadOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact character name.")] string characterName,
        [Description("Number of sets to skip.")] int offset = 0,
        [Description("Page size.")] int limit = 20)
        => AdminToolExecution.ExecuteAsync(async () =>
        {
            AdminReadResult.ValidatePage(offset, limit);
            var sets = await operations.GetAncientSetsAsync(characterName, cancellationToken).ConfigureAwait(false);
            return AdminReadResult.Page(sets.Skip(offset).Take(limit), sets.Count, offset, limit);
        });

    /// <summary>Reads the options which an item offers.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="group">Item group.</param>
    /// <param name="number">Item number.</param>
    /// <returns>The options.</returns>
    [McpServerTool(Name = "items_options", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Read the levels, excellent, ancient, harmony and socket options which an item offers, with the values for an item specification.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(CharacterReadOperations), nameof(CharacterReadOperations.GetItemChoicesAsync))]
    public static ValueTask<JsonObject> ItemsOptionsAsync(
        [FromServices] CharacterReadOperations operations,
        CancellationToken cancellationToken,
        [Description("Item group.")] byte group,
        [Description("Item number.")] short number)
        => AdminToolExecution.ExecuteAsync(async () => AdminReadResult.From(await operations.GetItemChoicesAsync(group, number, cancellationToken).ConfigureAwait(false)));
}
