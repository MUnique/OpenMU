// <copyright file="PlugInDataController.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Services;

using System.Globalization;
using System.Text.Json.Nodes;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Properties;

/// <summary>
/// A scoped controller to manage the configuration data of plug-ins.
/// </summary>
public sealed class PlugInDataController
{
    private readonly PlugInDataOperations _dataOperations;
    private readonly PlugInDataService _dataService;
    private readonly IModalService _modalService;
    private readonly IToastService _toast;
    private readonly LoadingOverlayService _loadingService;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataController" /> class.
    /// </summary>
    /// <param name="dataOperations">The shared authorized plug-in data operations.</param>
    /// <param name="dataService">The plug-in data service.</param>
    /// <param name="modalService">The modal service.</param>
    /// <param name="toast">The error presentation service.</param>
    /// <param name="loadingService">The loading overlay service.</param>
    public PlugInDataController(
        PlugInDataOperations dataOperations,
        PlugInDataService dataService,
        IModalService modalService,
        IToastService toast,
        LoadingOverlayService loadingService)
    {
        this._dataOperations = dataOperations;
        this._dataService = dataService;
        this._modalService = modalService;
        this._toast = toast;
        this._loadingService = loadingService;
    }

    /// <summary>
    /// Occurs when the installed or orphaned data changed.
    /// </summary>
    public event EventHandler? DataChanged;

    /// <summary>
    /// Gets the installed plug-in data.
    /// </summary>
    public IReadOnlyList<PlugInDataStatus> InstalledData { get; private set; } = [];

    /// <summary>
    /// Gets the orphaned data installations.
    /// </summary>
    public IReadOnlyList<PlugInDataOrphan> OrphanedData { get; private set; } = [];

    /// <summary>
    /// Gets the orphaned plug-in configurations.
    /// </summary>
    public IReadOnlyList<PlugInOrphanedRow> OrphanedPlugInConfigurations { get; private set; } = [];

    /// <summary>
    /// Gets the orphaned configuration updates.
    /// </summary>
    public IReadOnlyList<PlugInOrphanedRow> OrphanedConfigurationUpdates { get; private set; } = [];

    /// <summary>
    /// Gets a value indicating whether a restart is required to apply the last change to running game servers.
    /// </summary>
    public bool RequiresRestart { get; private set; }

    /// <summary>
    /// Loads the installed and orphaned plug-in data.
    /// </summary>
    /// <returns>The task.</returns>
    public async Task LoadDataAsync()
    {
        this.InstalledData = await this._dataService.GetInstalledAsync().ConfigureAwait(true);
        this.OrphanedData = await this._dataService.GetOrphanedAsync().ConfigureAwait(true);
        this.OrphanedPlugInConfigurations = await this._dataService.GetOrphanedPlugInConfigurationsAsync().ConfigureAwait(true);
        this.OrphanedConfigurationUpdates = await this._dataService.GetOrphanedConfigurationUpdatesAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Resets the data of a plug-in to its defaults.
    /// </summary>
    /// <param name="status">The data status.</param>
    /// <returns>The task.</returns>
    public ValueTask ResetDataAsync(PlugInDataStatus status)
        => this.ChangeDataAsync(
            status.PlugInId,
            Resources.ResetPlugInDataTitle,
            string.Format(CultureInfo.CurrentCulture, Resources.ResetPlugInDataQuestion, status.Name),
            (id, apply, token) => this._dataOperations.ResetAsync(id, apply, token, default));

    /// <summary>
    /// Deletes the data of a removed plug-in.
    /// </summary>
    /// <param name="orphan">The orphaned data.</param>
    /// <returns>The task.</returns>
    public ValueTask DeleteOrphanDataAsync(PlugInDataOrphan orphan)
        => this.ChangeDataAsync(
            orphan.PlugInId,
            Resources.DeleteOrphanedPlugInDataTitle,
            string.Format(CultureInfo.CurrentCulture, Resources.DeleteOrphanedPlugInDataQuestion, orphan.Name),
            (id, apply, token) => this._dataOperations.DeleteOrphanAsync(id, apply, token, default));

    /// <summary>
    /// Deletes all orphaned plug-in configuration rows.
    /// </summary>
    /// <returns>The task.</returns>
    public ValueTask DeleteOrphanedPlugInConfigurationsAsync()
        => this.ChangeGlobalAsync(
            Resources.DeleteOrphanedPlugInConfigurationsTitle,
            Resources.DeleteOrphanedPlugInConfigurationsQuestion,
            (apply, token) => this._dataOperations.DeleteOrphanedPlugInConfigurationsAsync(apply, token, default));

    /// <summary>
    /// Deletes all orphaned configuration update rows.
    /// </summary>
    /// <returns>The task.</returns>
    public ValueTask DeleteOrphanedConfigurationUpdatesAsync()
        => this.ChangeGlobalAsync(
            Resources.DeleteOrphanedConfigurationUpdatesTitle,
            Resources.DeleteOrphanedConfigurationUpdatesQuestion,
            (apply, token) => this._dataOperations.DeleteOrphanedConfigurationUpdatesAsync(apply, token, default));

    private async ValueTask ChangeDataAsync(
        Guid plugInId,
        string title,
        string question,
        Func<Guid, bool, string?, ValueTask<JsonObject>> change)
    {
        if (!await this._modalService.ShowQuestionAsync(title, question).ConfigureAwait(true))
        {
            return;
        }

        try
        {
            using var loading = this._loadingService.ShowLoadingIndicator();
            var preview = await change(plugInId, false, null).ConfigureAwait(true);
            await change(plugInId, true, preview["confirmationToken"]!.GetValue<string>()).ConfigureAwait(true);
            this.RequiresRestart = preview["restartRequired"]?.GetValue<bool>() ?? false;
            await this.ApplyChangedAsync().ConfigureAwait(true);
        }
        catch (AdminOperationException exception)
        {
            this._toast.ShowError(exception.Message);
        }
        catch (PlugInDataDependencyException exception)
        {
            this._toast.ShowError(exception.Message);
        }
    }

    private async ValueTask ChangeGlobalAsync(
        string title,
        string question,
        Func<bool, string?, ValueTask<JsonObject>> change)
    {
        if (!await this._modalService.ShowQuestionAsync(title, question).ConfigureAwait(true))
        {
            return;
        }

        try
        {
            using var loading = this._loadingService.ShowLoadingIndicator();
            var preview = await change(false, null).ConfigureAwait(true);
            await change(true, preview["confirmationToken"]!.GetValue<string>()).ConfigureAwait(true);
            this.RequiresRestart = preview["restartRequired"]?.GetValue<bool>() ?? false;
            await this.ApplyChangedAsync().ConfigureAwait(true);
        }
        catch (AdminOperationException exception)
        {
            this._toast.ShowError(exception.Message);
        }
    }

    private async ValueTask ApplyChangedAsync()
    {
        await this.LoadDataAsync().ConfigureAwait(true);
        this.DataChanged?.Invoke(this, EventArgs.Empty);
    }
}
