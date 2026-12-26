// <copyright file="GameChannelActions.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components;

using System.ComponentModel;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// The actions which stop, restart or reload one game server.
/// </summary>
public partial class GameChannelActions : IDisposable
{
    private IManageableServer? _observedServer;
    private bool _isMenuOpen;
    private bool _isProcessing;
    private bool _areLoginsPaused;

    /// <summary>
    /// Gets or sets the game server.
    /// </summary>
    [Parameter]
    public IManageableServer Server { get; set; } = null!;

    /// <summary>
    /// Gets or sets the callback which is called after the game server was replaced by a new one.
    /// </summary>
    [Parameter]
    public EventCallback OnReplaced { get; set; }

    /// <summary>
    /// Gets or sets the operations.
    /// </summary>
    [Inject]
    public GameChannelOperations Operations { get; set; } = null!;

    /// <summary>
    /// Gets or sets the runner which shows a review before a change is applied.
    /// </summary>
    [Inject]
    public ReviewedChangeRunner Runner { get; set; } = null!;

    /// <summary>
    /// Gets or sets the toast service.
    /// </summary>
    [Inject]
    public IToastService ToastService { get; set; } = null!;

    /// <summary>
    /// Gets or sets the logger.
    /// </summary>
    [Inject]
    public ILogger<GameChannelActions> Logger { get; set; } = null!;

    /// <inheritdoc />
    public void Dispose()
    {
        if (this._observedServer is { } server)
        {
            server.PropertyChanged -= this.OnServerPropertyChanged;
        }

        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (ReferenceEquals(this._observedServer, this.Server))
        {
            return;
        }

        if (this._observedServer is { } previous)
        {
            previous.PropertyChanged -= this.OnServerPropertyChanged;
        }

        this._observedServer = this.Server;
        this.Server.PropertyChanged += this.OnServerPropertyChanged;
        await this.RefreshLoginsPausedAsync().ConfigureAwait(true);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    private async void OnServerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(IManageableServer.ServerState))
        {
            return;
        }

        try
        {
            await this.InvokeAsync(async () =>
            {
                await this.RefreshLoginsPausedAsync().ConfigureAwait(true);
                this.StateHasChanged();
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this.Logger.LogDebug(ex, "The state of the game server couldn't be shown.");
        }
    }

    private Task StopAsync()
        => this.RunAsync(Resources.Stop, (disconnectPlayers, apply, token) => this.Operations.StopAsync(this.Server.Id, disconnectPlayers, apply, token, default));

    private Task RestartAsync()
        => this.RunAsync(Resources.RestartGameServer, (disconnectPlayers, apply, token) => this.Operations.RestartAsync(this.Server.Id, disconnectPlayers, apply, token, default));

    private async Task ReloadConfigurationAsync()
    {
        await this.RunAsync(Resources.ReloadConfiguration, (disconnectPlayers, apply, token) => this.Operations.ReloadConfigurationAsync(this.Server.Id, disconnectPlayers, apply, token, default)).ConfigureAwait(true);
        await this.OnReplaced.InvokeAsync().ConfigureAwait(true);
    }

    private Task ReloadDropRulesAsync()
        => this.RunAsync(Resources.ReloadDropRules, (_, apply, token) => this.Operations.ReloadDropRulesAsync(this.Server.Id, apply, token, default));

    private Task ToggleLoginsAsync()
    {
        var pause = !this._areLoginsPaused;
        return this.RunAsync(pause ? Resources.PauseLogins : Resources.AllowLogins, (_, apply, token) => this.Operations.SetLoginsPausedAsync(this.Server.Id, pause, apply, token, default));
    }

    private async Task RunAsync(string caption, Func<bool, bool, string?, ValueTask<JsonObject>> operation)
    {
        this._isMenuOpen = false;
        this._isProcessing = true;
        try
        {
            // The review shows how many players are disconnected, so applying it is the approval to do that.
            var state = await this.Operations.GetStateAsync(this.Server.Id, default).ConfigureAwait(true);
            var disconnectPlayers = state["onlinePlayers"]!.GetValue<int>() + state["offlineCharacters"]!.GetValue<int>() > 0;
            await this.Runner.RunAsync($"{caption}: {this.Server.Description}", (apply, token) => operation(disconnectPlayers, apply, token)).ConfigureAwait(true);
        }
        catch (AdminOperationException ex)
        {
            this.ToastService.ShowError(ex.Message);
        }
        finally
        {
            this._isProcessing = false;
        }

        await this.RefreshLoginsPausedAsync().ConfigureAwait(true);
    }

    private async Task RefreshLoginsPausedAsync()
    {
        try
        {
            var state = await this.Operations.GetStateAsync(this.Server.Id, default).ConfigureAwait(true);
            this._areLoginsPaused = state["loginsPaused"]!.GetValue<bool>();
        }
        catch (AdminOperationException ex)
        {
            // It's just shown as not paused, e.g. while a remote game server is started again.
            this._areLoginsPaused = false;
            this.Logger.LogDebug(ex, "The state of the game server couldn't be read.");
        }
    }
}
