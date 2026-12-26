// <copyright file="GameChannelWriteTools.cs" company="MUnique">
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

/// <summary>Thin MCP adapters to stop, restart and reload single game servers.</summary>
[McpServerToolType]
public sealed class GameChannelWriteTools
{
    private GameChannelWriteTools()
    {
    }

    /// <summary>Preview or pause new logins of a game server, e.g. to empty it before a restart, or allow them again. Online players can continue to play.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="serverId">Game server identifier from server_overview.</param>
    /// <param name="paused">True refuses new logins; false allows them again.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "channel_pause_logins", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or pause new logins of a game server, e.g. to empty it before a restart, or allow them again. Online players can continue to play.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GameChannelOperations), nameof(GameChannelOperations.SetLoginsPausedAsync))]
    public static ValueTask<JsonObject> ChannelPauseLoginsAsync(
        [FromServices] GameChannelOperations operations,
        CancellationToken cancellationToken,
        [Description("Game server identifier from server_overview.")] int serverId,
        [Description("True refuses new logins; false allows them again.")] bool paused,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.SetLoginsPausedAsync(serverId, paused, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or stop a single game server. Start it again with server_start.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="serverId">Game server identifier from server_overview.</param>
    /// <param name="disconnectPlayers">True approves to disconnect everyone; otherwise the game server has to be empty.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "channel_stop", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or stop a single game server. Start it again with server_start.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GameChannelOperations), nameof(GameChannelOperations.StopAsync))]
    public static ValueTask<JsonObject> ChannelStopAsync(
        [FromServices] GameChannelOperations operations,
        CancellationToken cancellationToken,
        [Description("Game server identifier from server_overview.")] int serverId,
        [Description("True approves to disconnect everyone; otherwise the game server has to be empty.")] bool disconnectPlayers = false,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.StopAsync(serverId, disconnectPlayers, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or restart a single game server with its already loaded configuration.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="serverId">Game server identifier from server_overview.</param>
    /// <param name="disconnectPlayers">True approves to disconnect everyone; otherwise the game server has to be empty.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "channel_restart", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or restart a single game server with its already loaded configuration.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GameChannelOperations), nameof(GameChannelOperations.RestartAsync))]
    public static ValueTask<JsonObject> ChannelRestartAsync(
        [FromServices] GameChannelOperations operations,
        CancellationToken cancellationToken,
        [Description("Game server identifier from server_overview.")] int serverId,
        [Description("True approves to disconnect everyone; otherwise the game server has to be empty.")] bool disconnectPlayers = false,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.RestartAsync(serverId, disconnectPlayers, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or restart a single game server with the saved configuration. The other game servers continue to run.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="serverId">Game server identifier from server_overview.</param>
    /// <param name="disconnectPlayers">True approves to disconnect everyone; otherwise the game server has to be empty.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "channel_reload_configuration", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or restart a single game server with the saved configuration. The other game servers continue to run.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GameChannelOperations), nameof(GameChannelOperations.ReloadConfigurationAsync))]
    public static ValueTask<JsonObject> ChannelReloadConfigurationAsync(
        [FromServices] GameChannelOperations operations,
        CancellationToken cancellationToken,
        [Description("Game server identifier from server_overview.")] int serverId,
        [Description("True approves to disconnect everyone; otherwise the game server has to be empty.")] bool disconnectPlayers = false,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.ReloadConfigurationAsync(serverId, disconnectPlayers, apply, confirmationToken, cancellationToken));

    /// <summary>Preview or apply the saved drop groups and drop rules to a running game server, without disconnecting anyone. Game servers of the same process which share the configuration get them as well.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="serverId">Game server identifier from server_overview.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "channel_reload_drops", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Preview or apply the saved drop groups and drop rules to a running game server, without disconnecting anyone. Game servers of the same process which share the configuration get them as well.")]
    [Authorize(Roles = "Operator")]
    [ExposesOperation(typeof(GameChannelOperations), nameof(GameChannelOperations.ReloadDropRulesAsync))]
    public static ValueTask<JsonObject> ChannelReloadDropsAsync(
        [FromServices] GameChannelOperations operations,
        CancellationToken cancellationToken,
        [Description("Game server identifier from server_overview.")] int serverId,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.ReloadDropRulesAsync(serverId, apply, confirmationToken, cancellationToken));
}
