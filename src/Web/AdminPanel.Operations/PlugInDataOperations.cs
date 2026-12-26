// <copyright file="PlugInDataOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Lists and resets the configuration data of plugins and deletes orphaned data.</summary>
/// <param name="dataService">The plugin data service.</param>
/// <param name="configurations">The active configuration source.</param>
/// <param name="executor">The audit executor.</param>
/// <param name="confirmations">The confirmation coordinator.</param>
/// <param name="settings">The write policy.</param>
public sealed class PlugInDataOperations(
    PlugInDataService dataService,
    IDataSource<GameConfiguration> configurations,
    AdminOperationExecutor executor,
    AdminChangeConfirmation confirmations,
    AdminWriteSettings settings)
{
    /// <summary>Lists installed plugin data and orphaned registry, configuration and update rows.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The status of all plugin data.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<JsonObject> ListAsync(CancellationToken cancellationToken)
    {
        var installed = await dataService.GetInstalledAsync(cancellationToken).ConfigureAwait(false);
        var orphans = await dataService.GetOrphanedAsync(cancellationToken).ConfigureAwait(false);
        var orphanedConfigurations = await dataService.GetOrphanedPlugInConfigurationsAsync(cancellationToken).ConfigureAwait(false);
        var orphanedUpdates = await dataService.GetOrphanedConfigurationUpdatesAsync(cancellationToken).ConfigureAwait(false);
        return AdminReadResult.From(new
        {
            installed = installed.Select(status => new
            {
                pluginId = status.PlugInId,
                name = status.Name,
                dataVersion = status.DataVersion,
                installedAt = status.InstalledAt,
                rowCounts = status.RowCounts,
            }),
            orphanedData = orphans.Select(orphan => new
            {
                pluginId = orphan.PlugInId,
                name = orphan.Name,
                dataVersion = orphan.DataVersion,
                installedAt = orphan.InstalledAt,
                rowCounts = orphan.RowCounts,
            }),
            orphanedPlugInConfigurations = orphanedConfigurations.Select(row => new { id = row.Id, name = row.Name }),
            orphanedConfigurationUpdates = orphanedUpdates.Select(row => new { id = row.Id, name = row.Name }),
            failedExternalAssemblies = dataService.FailedExternalAssemblies,
        });
    }

    /// <summary>Previews or applies the reset of a plugin's owned data to its defaults.</summary>
    /// <param name="pluginId">The plugin identifier.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public ValueTask<JsonObject> ResetAsync(Guid pluginId, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.ChangeAsync(pluginId, apply, confirmationToken, cancellationToken);

    /// <summary>Previews or applies the deletion of the data of a removed plugin.</summary>
    /// <param name="pluginId">The removed plugin identifier.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public ValueTask<JsonObject> DeleteOrphanAsync(Guid pluginId, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.ChangeOrphanAsync(pluginId, apply, confirmationToken, cancellationToken);

    /// <summary>Previews or applies the deletion of all orphaned plugin configuration rows.</summary>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public async ValueTask<JsonObject> DeleteOrphanedPlugInConfigurationsAsync(bool apply, string? confirmationToken, CancellationToken cancellationToken)
    {
        var rows = await dataService.GetOrphanedPlugInConfigurationsAsync(cancellationToken).ConfigureAwait(false);
        var change = new JsonObject
        {
            ["kind"] = "pluginData",
            ["action"] = "deleteOrphanedPlugInConfigurations",
            ["rows"] = JsonSerializer.SerializeToNode(rows.Select(row => new { id = row.Id, name = row.Name })),
        };
        return await this.ChangeGlobalAsync(
            change,
            "plugins_data_delete_orphaned_configurations",
            token => dataService.DeleteOrphanedPlugInConfigurationsAsync(cancellationToken: token),
            apply,
            confirmationToken,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Previews or applies the deletion of all orphaned configuration update rows.</summary>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public async ValueTask<JsonObject> DeleteOrphanedConfigurationUpdatesAsync(bool apply, string? confirmationToken, CancellationToken cancellationToken)
    {
        var rows = await dataService.GetOrphanedConfigurationUpdatesAsync(cancellationToken).ConfigureAwait(false);
        var change = new JsonObject
        {
            ["kind"] = "pluginData",
            ["action"] = "deleteOrphanedConfigurationUpdates",
            ["rows"] = JsonSerializer.SerializeToNode(rows.Select(row => new { id = row.Id, name = row.Name })),
        };
        return await this.ChangeGlobalAsync(
            change,
            "plugins_data_delete_orphaned_configuration_updates",
            token => dataService.DeleteOrphanedConfigurationUpdatesAsync(token),
            apply,
            confirmationToken,
            cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<JsonObject> ChangeAsync(Guid pluginId, bool apply, string? token, CancellationToken cancellationToken)
    {
        var actor = await AdminChangeExecution.RequireAsync(executor, settings, AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        var status = (await dataService.GetInstalledAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(s => s.PlugInId == pluginId)
            ?? throw new AdminOperationException("Plugin data not found.", AdminOperationErrorKind.InvalidInput);
        IReadOnlyList<PlugInDataRow> removedRows;
        try
        {
            removedRows = await dataService.GetResetPreviewAsync(pluginId, cancellationToken).ConfigureAwait(false);
        }
        catch (PlugInDataInUseException exception)
        {
            throw new AdminOperationException(exception.Message, AdminOperationErrorKind.InvalidInput, exception);
        }

        var change = new JsonObject
        {
            ["kind"] = "pluginData",
            ["action"] = "reset",
            ["pluginId"] = pluginId.ToString(),
            ["name"] = status.Name,
            ["rowCounts"] = JsonSerializer.SerializeToNode(status.RowCounts),
            ["removedRows"] = JsonSerializer.SerializeToNode(removedRows.Select(row => new { id = row.Id, entityType = row.EntityType })),
        };
        return await AdminChangeExecution.RunAsync(
            executor,
            confirmations,
            actor,
            AdminRoles.Administrator,
            "plugins_data_reset",
            new { pluginId, action = "reset" },
            change,
            apply,
            token,
            async () =>
            {
                try
                {
                    await dataService.ResetAsync(pluginId, cancellationToken).ConfigureAwait(false);
                }
                catch (PlugInDataInUseException exception)
                {
                    throw new AdminOperationException(exception.Message, AdminOperationErrorKind.InvalidInput, exception);
                }

                await configurations.InvalidateAsync().ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<JsonObject> ChangeOrphanAsync(Guid pluginId, bool apply, string? token, CancellationToken cancellationToken)
    {
        var actor = await AdminChangeExecution.RequireAsync(executor, settings, AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        var orphan = (await dataService.GetOrphanedAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(o => o.PlugInId == pluginId)
            ?? throw new AdminOperationException("Plugin data not found.", AdminOperationErrorKind.InvalidInput);
        var rows = await dataService.GetOwnedRowsAsync(pluginId, cancellationToken).ConfigureAwait(false);
        var change = new JsonObject
        {
            ["kind"] = "pluginData",
            ["action"] = "deleteOrphan",
            ["pluginId"] = pluginId.ToString(),
            ["name"] = orphan.Name,
            ["rowCounts"] = JsonSerializer.SerializeToNode(orphan.RowCounts),
            ["rows"] = JsonSerializer.SerializeToNode(rows.Select(row => new { id = row.Id, entityType = row.EntityType, adopted = row.IsAdopted })),
        };
        return await AdminChangeExecution.RunAsync(
            executor,
            confirmations,
            actor,
            AdminRoles.Administrator,
            "plugins_data_delete_orphan",
            new { pluginId, action = "deleteOrphan" },
            change,
            apply,
            token,
            async () =>
            {
                try
                {
                    await dataService.DeleteAsync(pluginId, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is PlugInDataDependencyException or PlugInDataOrphanDeletionBlockedException or PlugInDataInUseException)
                {
                    throw new AdminOperationException(exception.Message, AdminOperationErrorKind.InvalidInput, exception);
                }

                await configurations.InvalidateAsync().ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<JsonObject> ChangeGlobalAsync(
        JsonObject change,
        string operation,
        Func<CancellationToken, ValueTask> deleteAsync,
        bool apply,
        string? token,
        CancellationToken cancellationToken)
    {
        var actor = await AdminChangeExecution.RequireAsync(executor, settings, AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        return await AdminChangeExecution.RunAsync(
            executor,
            confirmations,
            actor,
            AdminRoles.Administrator,
            operation,
            new { change },
            change,
            apply,
            token,
            async () =>
            {
                try
                {
                    await deleteAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (PlugInDataOrphanDeletionBlockedException exception)
                {
                    throw new AdminOperationException(exception.Message, AdminOperationErrorKind.InvalidInput, exception);
                }

                await configurations.InvalidateAsync().ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }
}
