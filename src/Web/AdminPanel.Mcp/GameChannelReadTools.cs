// <copyright file="GameChannelReadTools.cs" company="MUnique">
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

/// <summary>Thin MCP adapter to read the state of single game servers.</summary>
[McpServerToolType]
public sealed class GameChannelReadTools
{
    private GameChannelReadTools()
    {
    }

    /// <summary>Read whether a game server accepts logins, and how many players and offline leveling characters would be disconnected by stopping it.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="serverId">Game server identifier from server_overview.</param>
    /// <returns>The safe operation result.</returns>
    [McpServerTool(Name = "channel_get", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Read whether a game server accepts logins, and how many players and offline leveling characters would be disconnected by stopping it.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(GameChannelOperations), nameof(GameChannelOperations.GetStateAsync))]
    public static ValueTask<JsonObject> ChannelGetAsync(
        [FromServices] GameChannelOperations operations,
        CancellationToken cancellationToken,
        [Description("Game server identifier from server_overview.")] int serverId)
        => AdminToolExecution.ExecuteAsync(() => operations.GetStateAsync(serverId, cancellationToken));
}
