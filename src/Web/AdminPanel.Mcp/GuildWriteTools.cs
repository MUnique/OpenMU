// <copyright file="GuildWriteTools.cs" company="MUnique">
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
using MUnique.OpenMU.Web.AdminPanel.Operations.Guilds;

/// <summary>Thin MCP adapters for changes of guilds.</summary>
[McpServerToolType]
public sealed class GuildWriteTools
{
    private GuildWriteTools()
    {
    }

    /// <summary>Preview or change the notice of a guild.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="guildName">Exact guild name.</param>
    /// <param name="notice">New notice, a single line of at most 100 characters; empty to remove it.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_set_notice", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or change the notice of a guild.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.ChangeNoticeAsync))]
    public static ValueTask<JsonObject> GuildsSetNoticeAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact guild name.")] string guildName,
        [Description("New notice, a single line of at most 100 characters; empty to remove it.")] string notice,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.ChangeNoticeAsync(guildName, notice, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or add a character as a normal member to a guild. The minimum level and the gens rules of the game apply.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="guildName">Exact guild name.</param>
    /// <param name="characterName">Exact character name.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_add_member", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or add a character as a normal member to a guild. The minimum level and the gens rules of the game apply.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.AddMemberAsync))]
    public static ValueTask<JsonObject> GuildsAddMemberAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact guild name.")] string guildName,
        [Description("Exact character name.")] string characterName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.AddMemberAsync(guildName, characterName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or remove a member from a guild. The guild master can't be removed.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="guildName">Exact guild name.</param>
    /// <param name="characterName">Exact character name of the member.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_remove_member", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or remove a member from a guild. The guild master can't be removed.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.RemoveMemberAsync))]
    public static ValueTask<JsonObject> GuildsRemoveMemberAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact guild name.")] string guildName,
        [Description("Exact character name of the member.")] string characterName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.RemoveMemberAsync(guildName, characterName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or change the position of a guild member. A guild has one assistant master, and the level of its master limits the battle masters.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="guildName">Exact guild name.</param>
    /// <param name="characterName">Exact character name of the member.</param>
    /// <param name="position">New position: NormalMember, BattleMaster or AssistantMaster.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_set_position", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or change the position of a guild member. A guild has one assistant master, and the level of its master limits the battle masters.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.ChangePositionAsync))]
    public static ValueTask<JsonObject> GuildsSetPositionAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact guild name.")] string guildName,
        [Description("Exact character name of the member.")] string characterName,
        [Description("New position: NormalMember, BattleMaster or AssistantMaster.")] GuildPosition position,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.ChangePositionAsync(guildName, characterName, position, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or transfer the leadership of a guild to a member, which needs the level to found a guild. The previous guild master becomes a normal member.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="guildName">Exact guild name.</param>
    /// <param name="characterName">Exact character name of the new guild master.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_transfer_leadership", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or transfer the leadership of a guild to a member, which needs the level to found a guild. The previous guild master becomes a normal member.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.TransferLeadershipAsync))]
    public static ValueTask<JsonObject> GuildsTransferLeadershipAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact guild name.")] string guildName,
        [Description("Exact character name of the new guild master.")] string characterName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.TransferLeadershipAsync(guildName, characterName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or add a guild to an alliance. The alliance is founded when the leading guild has none yet.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="allianceGuildName">Exact name of the guild which leads the alliance.</param>
    /// <param name="guildName">Exact name of the guild which joins.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_join_alliance", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or add a guild to an alliance. The alliance is founded when the leading guild has none yet.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.JoinAllianceAsync))]
    public static ValueTask<JsonObject> GuildsJoinAllianceAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact name of the guild which leads the alliance.")] string allianceGuildName,
        [Description("Exact name of the guild which joins.")] string guildName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.JoinAllianceAsync(allianceGuildName, guildName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or remove a guild from its alliance. The alliance is dissolved when the guild leads it or only one guild remains.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="guildName">Exact guild name.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_leave_alliance", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or remove a guild from its alliance. The alliance is dissolved when the guild leads it or only one guild remains.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.LeaveAllianceAsync))]
    public static ValueTask<JsonObject> GuildsLeaveAllianceAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact guild name.")] string guildName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.LeaveAllianceAsync(guildName, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or create or end the rivalry of two guilds.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="guildName">Exact guild name.</param>
    /// <param name="rivalGuildName">Exact name of the other guild.</param>
    /// <param name="create">True creates the rivalry; false ends it.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_set_rivalry", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or create or end the rivalry of two guilds.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.ChangeRivalryAsync))]
    public static ValueTask<JsonObject> GuildsSetRivalryAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact guild name.")] string guildName,
        [Description("Exact name of the other guild.")] string rivalGuildName,
        [Description("True creates the rivalry; false ends it.")] bool create,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.ChangeRivalryAsync(guildName, rivalGuildName, create, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or permanently disband a guild, also if members are online.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="guildName">Exact guild name.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "guilds_disband", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or permanently disband a guild, also if members are online.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(GuildWriteOperations), nameof(GuildWriteOperations.DisbandAsync))]
    public static ValueTask<JsonObject> GuildsDisbandAsync(
        [FromServices] GuildWriteOperations operations,
        CancellationToken cancellationToken,
        [Description("Exact guild name.")] string guildName,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.DisbandAsync(guildName, apply, confirmationToken, cancellationToken));
}
