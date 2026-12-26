// <copyright file="Updates.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// The set-up page.
/// </summary>
public partial class Updates
{
    private bool _isDataInitialized;

    private Exception? _exception;

    private UpdateState _overallState;

    private List<UpdateViewModel> _availableUpdates = new();

    private IReadOnlyList<IConfigurationUpdatePlugIn> _skippedUpdates = [];

    private bool _isBusy;

    private int _appliedCount;

    private enum UpdateState
    {
        NotStarted,

        Started,

        Installed,

        Failed,
    }

    /// <summary>
    /// Gets or sets the setup service.
    /// </summary>
    [Inject]
    public SetupService SetupService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the update manager.
    /// </summary>
    [Inject]
    public DataUpdateService UpdateService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the JavaScript runtime.
    /// </summary>
    [Inject]
    public IJSRuntime JsRuntime { get; set; } = null!;

    [Inject]
    private ILogger<Updates> Logger { get; set; } = null!;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await this.DetermineUpdatesAsync().ConfigureAwait(true);
    }

    private async Task DetermineUpdatesAsync()
    {
        this._isDataInitialized = await this.SetupService.IsDataInitializedAsync().ConfigureAwait(false);
        if (this._isDataInitialized)
        {
            var updates = await this.UpdateService.DetermineAvailableUpdatesAsync().ConfigureAwait(false);
            var installedUpdates = await this.UpdateService.GetInstalledUpdatesAsync().ConfigureAwait(false);
            this._availableUpdates = updates.Select(up => new UpdateViewModel(up, installedUpdates.TryGetValue(up.Key, out var installed) ? installed.Version : null, installed.InstalledAt)).ToList();
            this._skippedUpdates = await this.UpdateService.DetermineSkippedUpdatesAsync().ConfigureAwait(false);
        }
    }

    private async Task OnShowChangesClickAsync(UpdateViewModel update)
    {
        update.IsExpanded = !update.IsExpanded;
        if (!update.IsExpanded || update.Changes is not null)
        {
            return;
        }

        (this._isBusy, update.IsLoadingChanges, update.ChangesError) = (true, true, null);
        try
        {
            // It loads and compares the whole configuration, which must not block the page.
            update.Changes = await Task.Run(() => this.UpdateService.PreviewUpdateAsync(update.UpdatePlugIn).AsTask()).ConfigureAwait(true);
            update.ChangesError = update.Changes is null ? Resources.ChangesCannotBeDetermined : null;
        }
        catch (Exception ex)
        {
            this.Logger.LogWarning(ex, "The changes of the configuration update {Key} couldn't be determined.", update.Key);
            update.ChangesError = $"{Resources.ChangesCannotBeDetermined} {ex.Message}";
        }
        finally
        {
            (this._isBusy, update.IsLoadingChanges) = (false, false);
        }
    }

    /// <summary>
    /// Keeps the selection applicable: a selected update selects the ones it needs, and an update which isn't
    /// selected anymore deselects the ones which need it.
    /// </summary>
    /// <param name="changed">The update whose selection changed.</param>
    private void OnSelectionChanged(UpdateViewModel changed)
    {
        var affected = changed.Selected
            ? this._availableUpdates.Where(other => changed.Needs(other))
            : this._availableUpdates.Where(other => other.Needs(changed));
        foreach (var update in affected.Where(update => update.Selected != changed.Selected))
        {
            update.Selected = changed.Selected;
            this.OnSelectionChanged(update);
        }
    }

    private bool IsNeededByMandatoryUpdate(UpdateViewModel update)
        => this._availableUpdates.Any(other => other.Needs(update) && (other.IsMandatory || this.IsNeededByMandatoryUpdate(other)));

    private Task OnSkipClickAsync(UpdateViewModel update)
        => this.ChangeOfferAsync(() => this.UpdateService.SkipUpdateAsync(update.UpdatePlugIn));

    private Task OnOfferAgainClickAsync(IConfigurationUpdatePlugIn update)
        => this.ChangeOfferAsync(() => this.UpdateService.OfferSkippedUpdateAsync(update));

    private async Task ChangeOfferAsync(Func<ValueTask> changeAsync)
    {
        this._isBusy = true;
        this._exception = null;
        try
        {
            await changeAsync().ConfigureAwait(true);

            // The other updates keep what the user selected.
            var previous = this._availableUpdates;
            await this.DetermineUpdatesAsync().ConfigureAwait(true);
            this._availableUpdates = this._availableUpdates.Select(update => previous.FirstOrDefault(old => old.Key == update.Key) ?? update).ToList();
            foreach (var update in this._availableUpdates.Where(update => update.Selected))
            {
                this.OnSelectionChanged(update);
            }
        }
        catch (Exception ex)
        {
            this._exception = ex;
        }
        finally
        {
            this._isBusy = false;
        }
    }

    private async Task OnUpdateClickAsync()
    {
        this._isBusy = true;
        this._exception = null;
        this._overallState = UpdateState.Started;
        this.StateHasChanged();
        var selectedUpdates = this._availableUpdates.Where(up => up.Selected).Select(up => up.UpdatePlugIn).ToList();
        var valuesToKeep = this._availableUpdates.ToDictionary(up => up.Key, up => (IReadOnlyCollection<PendingValueKey>)up.KeptValues);
        var progress = new Progress<(Guid CurrentUpdatingKey, bool IsCompleted)>();
        progress.ProgressChanged += this.OnUpdateProgressChanged;
        var currentUpdateKey = Guid.Empty;
        progress.ProgressChanged += (_, args) => currentUpdateKey = args.CurrentUpdatingKey;

        try
        {
            await this.UpdateService.ApplyUpdatesAsync(selectedUpdates, progress, valuesToKeep).ConfigureAwait(true);
            this._appliedCount += selectedUpdates.Count;
            await this.DetermineUpdatesAsync().ConfigureAwait(true);
            this._overallState = UpdateState.Installed;
        }
        catch (Exception ex)
        {
            this._exception = ex;
            this._overallState = UpdateState.Failed;
            if (this._availableUpdates.FirstOrDefault(up => up.Key == currentUpdateKey) is { } failedUpdate)
            {
                failedUpdate.State = UpdateState.Failed;
            }
        }
        finally
        {
            this._isBusy = false;
            this.StateHasChanged();
        }
    }

    private void OnUpdateProgressChanged(object? sender, (Guid CurrentUpdatingKey, bool IsCompleted) e)
    {
        if (this._availableUpdates.FirstOrDefault(up => up.Key == e.CurrentUpdatingKey) is not { } updateViewModel)
        {
            return;
        }

        updateViewModel.State = e.IsCompleted ? UpdateState.Installed : UpdateState.Started;
        this.StateHasChanged();
    }

    /// <summary>
    /// The view model for an update.
    /// </summary>
    private class UpdateViewModel
    {
        private readonly IConfigurationUpdatePlugIn _updatePlugIn;
        private bool _selected;
        private UpdateState _state;

        /// <summary>
        /// Initializes a new instance of the <see cref="UpdateViewModel"/> class.
        /// </summary>
        /// <param name="updatePlugIn">The update plugin.</param>
        /// <param name="installedVersion">The installed version of the update, if any.</param>
        /// <param name="installedAt">The installation date of the update, if any.</param>
        public UpdateViewModel(IConfigurationUpdatePlugIn updatePlugIn, int? installedVersion, DateTime? installedAt)
        {
            this._updatePlugIn = updatePlugIn;
            this.InstalledVersion = installedVersion;
            this.InstalledAt = installedAt;
            this.Selected = true;
        }

        public EventCallback<bool> SelectedChanged { get; set; }

        public EventCallback<UpdateState> StateChanged { get; set; }

        public bool Selected
        {
            get
            {
                return this._selected;
            }
            set
            {
                if (this._selected == value)
                {
                    return;
                }

                this._selected = value;
                if (this.SelectedChanged.HasDelegate)
                {
                    _ = this.SelectedChanged.InvokeAsync(value);
                }
            }
        }

        public UpdateState State
        {
            get
            {
                return this._state;
            }
            set
            {
                if (this.State == value)
                {
                    return;
                }

                this._state = value;
                if (this.StateChanged.HasDelegate)
                {
                    _ = this.StateChanged.InvokeAsync(value);
                }
            }
        }

        public string Name => this._updatePlugIn.Name;

        public Guid Key => this._updatePlugIn.Key;

        public int? InstalledVersion { get; }

        public DateTime? InstalledAt { get; }

        public string VersionLabel => this.InstalledVersion is { } installed ? $" (v{installed} → v{this._updatePlugIn.Version})" : string.Empty;

        public string Description => this._updatePlugIn.Description;

        public bool IsMandatory => this._updatePlugIn.IsMandatory;

        public bool IsExpanded { get; set; }

        public bool IsLoadingChanges { get; set; }

        public string? ChangesError { get; set; }

        public IReadOnlyList<PendingChange>? Changes { get; set; }

        public HashSet<PendingValueKey> KeptValues { get; } = new();

        public IConfigurationUpdatePlugIn UpdatePlugIn => this._updatePlugIn;

        /// <summary>
        /// Determines whether this update can only be applied together with the other one.
        /// </summary>
        /// <param name="other">The other available update.</param>
        /// <returns><c>true</c>, if this update depends on the other one, and its installed version isn't sufficient.</returns>
        public bool Needs(UpdateViewModel other)
            => this._updatePlugIn.DependsOn.Any(dependency => dependency.Key == other.Key
                                                              && !(other.InstalledVersion is { } installed && (dependency.MinVersion is null || installed >= dependency.MinVersion)));
    }
}