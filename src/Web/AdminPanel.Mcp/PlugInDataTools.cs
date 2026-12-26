// <copyright file="PlugInDataTools.cs" company="MUnique">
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

/// <summary>Tools for listing, resetting and deleting plug-in configuration data.</summary>
[McpServerToolType]
public sealed class PlugInDataTools
{
    private PlugInDataTools()
    {
    }

    /// <summary>List installed plug-in data and orphaned data, configurations and updates.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The read result.</returns>
    [McpServerTool(Name = "plugins_data_list", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("List installed plug-in data with owned row counts and orphaned plug-in data, configurations and updates.")]
    [Authorize(Roles = "Viewer")]
    [ExposesOperation(typeof(PlugInDataOperations), nameof(PlugInDataOperations.ListAsync))]
    public static ValueTask<JsonObject> PluginsDataListAsync(
        [FromServices] PlugInDataOperations operations,
        CancellationToken cancellationToken)
        => AdminToolExecution.ExecuteAsync(() => operations.ListAsync(cancellationToken));

    /// <summary>Reset the data of an installed plug-in to its defaults after preview.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="pluginId">Plugin type identifier from plugins_data_list.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The preview or applied result.</returns>
    [McpServerTool(Name = "plugins_data_reset", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Reset the owned data of an installed plug-in to its defaults after preview. Customizations of owned rows are lost; identifiers are kept.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(PlugInDataOperations), nameof(PlugInDataOperations.ResetAsync))]
    public static ValueTask<JsonObject> PluginsDataResetAsync(
        [FromServices] PlugInDataOperations operations,
        CancellationToken cancellationToken,
        [Description("Plugin type identifier from plugins_data_list.")] Guid pluginId,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.ResetAsync(pluginId, apply, confirmationToken, cancellationToken));

    /// <summary>Delete the data of a removed plug-in after preview.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="pluginId">Removed plug-in identifier from plugins_data_list.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The preview or applied result.</returns>
    [McpServerTool(Name = "plugins_data_delete_orphan", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Delete the orphaned data of a removed plug-in after preview.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(PlugInDataOperations), nameof(PlugInDataOperations.DeleteOrphanAsync))]
    public static ValueTask<JsonObject> PluginsDataDeleteOrphanAsync(
        [FromServices] PlugInDataOperations operations,
        CancellationToken cancellationToken,
        [Description("Removed plug-in identifier from plugins_data_list.")] Guid pluginId,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.DeleteOrphanAsync(pluginId, apply, confirmationToken, cancellationToken));

    /// <summary>Delete all orphaned plug-in configuration rows after preview.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The preview or applied result.</returns>
    [McpServerTool(Name = "plugins_data_delete_orphaned_configurations", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Delete all orphaned plug-in configuration rows after preview.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(PlugInDataOperations), nameof(PlugInDataOperations.DeleteOrphanedPlugInConfigurationsAsync))]
    public static ValueTask<JsonObject> PluginsDataDeleteOrphanedConfigurationsAsync(
        [FromServices] PlugInDataOperations operations,
        CancellationToken cancellationToken,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.DeleteOrphanedPlugInConfigurationsAsync(apply, confirmationToken, cancellationToken));

    /// <summary>Delete all orphaned configuration update rows after preview.</summary>
    /// <param name="operations">The shared operations.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="apply">False returns a preview; true applies exactly that preview.</param>
    /// <param name="confirmationToken">Single-use token from the preview; expires after five minutes.</param>
    /// <returns>The preview or applied result.</returns>
    [McpServerTool(Name = "plugins_data_delete_orphaned_updates", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false, UseStructuredContent = true)]
    [Description("Delete all orphaned configuration update rows after preview.")]
    [Authorize(Roles = "Administrator")]
    [ExposesOperation(typeof(PlugInDataOperations), nameof(PlugInDataOperations.DeleteOrphanedConfigurationUpdatesAsync))]
    public static ValueTask<JsonObject> PluginsDataDeleteOrphanedUpdatesAsync(
        [FromServices] PlugInDataOperations operations,
        CancellationToken cancellationToken,
        [Description("False returns a preview; true applies exactly that preview.")] bool apply = false,
        [Description("Single-use token from the preview; expires after five minutes.")] string? confirmationToken = null)
        => AdminToolExecution.ExecuteAsync(() => operations.DeleteOrphanedConfigurationUpdatesAsync(apply, confirmationToken, cancellationToken));
}
