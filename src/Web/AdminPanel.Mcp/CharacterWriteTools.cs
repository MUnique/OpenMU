// <copyright file="CharacterWriteTools.cs" company="MUnique">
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
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>Thin MCP adapters for support tasks on offline characters.</summary>
[McpServerToolType]
public sealed class CharacterWriteTools
{
    private CharacterWriteTools()
    {
    }

    /// <summary>Preview or move an offline character to a walkable place. Inactive maps and maps of events are refused. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="mapId">Map identifier from config_query.</param>
    /// <param name="x">Target horizontal coordinate.</param>
    /// <param name="y">Target vertical coordinate.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_move", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or move an offline character to a walkable place. Inactive maps and maps of events are refused. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterTaskOperations), nameof(CharacterTaskOperations.MoveAsync))]
    public static ValueTask<JsonObject> CharactersMoveAsync(
        [FromServices] CharacterTaskOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("Map identifier from config_query.")] Guid mapId,
        [Description("Target horizontal coordinate.")] byte x,
        [Description("Target vertical coordinate.")] byte y,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.MoveAsync(characterName, mapId, x, y, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or move a stuck offline character to the safe zone to which it would return when it dies. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_rescue", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or move a stuck offline character to the safe zone to which it would return when it dies. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterTaskOperations), nameof(CharacterTaskOperations.RescueAsync))]
    public static ValueTask<JsonObject> CharactersRescueAsync(
        [FromServices] CharacterTaskOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.RescueAsync(characterName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or rename an offline character. The configured name rules apply and the name must be free. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="newName">The new name.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_rename", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or rename an offline character. The configured name rules apply and the name must be free. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterTaskOperations), nameof(CharacterTaskOperations.RenameAsync))]
    public static ValueTask<JsonObject> CharactersRenameAsync(
        [FromServices] CharacterTaskOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("The new name.")] string newName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.RenameAsync(characterName, newName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or reset the stats of an offline character to the base values of its class. The spent points are returned. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_reset_stats", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or reset the stats of an offline character to the base values of its class. The spent points are returned. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterTaskOperations), nameof(CharacterTaskOperations.ResetStatsAsync))]
    public static ValueTask<JsonObject> CharactersResetStatsAsync(
        [FromServices] CharacterTaskOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.ResetStatsAsync(characterName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or let an offline character learn or forget a skill. Levels of master skills are paid with master points and returned when they are lowered. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="skillId">Skill identifier from characters_details.</param>
    /// <param name="learned">Whether the character should have the skill.</param>
    /// <param name="level">Level of a master skill; ignored for other skills.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_set_skill", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or let an offline character learn or forget a skill. Levels of master skills are paid with master points and returned when they are lowered. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterTaskOperations), nameof(CharacterTaskOperations.SetSkillAsync))]
    public static ValueTask<JsonObject> CharactersSetSkillAsync(
        [FromServices] CharacterTaskOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("Skill identifier from characters_details.")] Guid skillId,
        [Description("Whether the character should have the skill.")] bool learned,
        [Description("Level of a master skill; ignored for other skills.")] int level = 0,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.SetSkillAsync(characterName, skillId, learned, level, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or let an offline character forget all master skills. The spent master points are returned. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_reset_master_skills", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or let an offline character forget all master skills. The spent master points are returned. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterTaskOperations), nameof(CharacterTaskOperations.ResetMasterSkillsAsync))]
    public static ValueTask<JsonObject> CharactersResetMasterSkillsAsync(
        [FromServices] CharacterTaskOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.ResetMasterSkillsAsync(characterName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or set the state of a quest of an offline character. It neither takes the requirements nor gives the rewards; use characters_evolve_class for the class. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="questId">Quest identifier from characters_details.</param>
    /// <param name="status">Active, Finished, or None to reset the whole group of the quest.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_set_quest_state", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or set the state of a quest of an offline character. It neither takes the requirements nor gives the rewards; use characters_evolve_class for the class. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterTaskOperations), nameof(CharacterTaskOperations.SetQuestStateAsync))]
    public static ValueTask<JsonObject> CharactersSetQuestStateAsync(
        [FromServices] CharacterTaskOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("Quest identifier from characters_details.")] Guid questId,
        [Description("Active, Finished, or None to reset the whole group of the quest.")] CharacterQuestStatus status,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.SetQuestStateAsync(characterName, questId, status, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or evolve an offline character into the next generation of its class without the quests. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_evolve_class", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or evolve an offline character into the next generation of its class without the quests. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterTaskOperations), nameof(CharacterTaskOperations.EvolveClassAsync))]
    public static ValueTask<JsonObject> CharactersEvolveClassAsync(
        [FromServices] CharacterTaskOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.EvolveClassAsync(characterName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or add several items with options to an offline character bag or vault. Either all of them find a place or none is added. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="items">The items with their options from items_options, and their number of pieces.</param>
    /// <param name="vault">Use the account vault; otherwise use the base bag.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_add_items", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or add several items with options to an offline character bag or vault. Either all of them find a place or none is added. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterItemOperations), nameof(CharacterItemOperations.AddItemsAsync))]
    public static ValueTask<JsonObject> CharactersAddItemsAsync(
        [FromServices] CharacterItemOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("The items with their options from items_options, and their number of pieces.")] IReadOnlyList<CharacterItemRequest> items,
        [Description("Use the account vault; otherwise use the base bag.")] bool vault = false,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.AddItemsAsync(characterName, items, vault, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or change the level and options of an item of an offline character or its vault. The specification replaces all options which it can describe. An exclusive login reservation prevents concurrent login.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="characterName">Exact offline character name.</param>
    /// <param name="itemId">Item identifier from characters_details.</param>
    /// <param name="item">The complete specification from characters_details with the changed values.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "characters_update_item", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or change the level and options of an item of an offline character or its vault. The specification replaces all options which it can describe. An exclusive login reservation prevents concurrent login.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(CharacterItemOperations), nameof(CharacterItemOperations.UpdateItemAsync))]
    public static ValueTask<JsonObject> CharactersUpdateItemAsync(
        [FromServices] CharacterItemOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact offline character name.")] string characterName,
        [Description("Item identifier from characters_details.")] Guid itemId,
        [Description("The complete specification from characters_details with the changed values.")] ItemSpecification item,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.UpdateItemAsync(characterName, itemId, item, apply, confirmationToken, cancellationToken));
}
