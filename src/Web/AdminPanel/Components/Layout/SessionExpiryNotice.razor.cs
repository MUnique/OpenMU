// <copyright file="SessionExpiryNotice.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Layout;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// Warns the user shortly before its session ends. The page stays usable, so that the user can save first.
/// </summary>
public partial class SessionExpiryNotice : IAsyncDisposable
{
    private static readonly string JsModulePath =
        $"./_content/{typeof(SessionExpiryNotice).Assembly.GetName().Name}/Components/Layout/{nameof(SessionExpiryNotice)}.razor.js";

    private DotNetObjectReference<SessionExpiryNotice>? _reference;
    private IJSObjectReference? _jsModule;
    private IJSObjectReference? _watcher;
    private AdminSessionState? _state;
    private bool _isExtending;
    private bool _hasFailed;
    private bool _isDisposed;
    private bool _isWatching;
    private bool _isUpdating;
    private bool _hasUserChanged;

    /// <summary>
    /// The dismissed notice: <c>true</c> for the one about the ended session, <c>false</c> for the warning.
    /// </summary>
    private bool? _dismissed;

    [Inject]
    private AuthenticationStateProvider AuthenticationStateProvider { get; set; } = null!;

    [Inject]
    private IJSRuntime JS { get; set; } = null!;

    [Inject]
    private ILogger<SessionExpiryNotice> Logger { get; set; } = null!;

    private bool HasEnded => this._state?.RemainingSeconds is 0;

    private bool IsVisible => this._state is { } state && state.RemainingSeconds <= state.WarningSeconds && this._dismissed != this.HasEnded;

    private int RemainingMinutes => (int)Math.Ceiling((this._state?.RemainingSeconds ?? 0) / 60.0);

    /// <summary>
    /// Shows the current state of the session. It's called by the browser.
    /// </summary>
    /// <param name="state">The state of the session.</param>
    /// <returns>A task.</returns>
    [JSInvokable]
    public Task ShowStateAsync(AdminSessionState state) => this.InvokeAsync(() =>
    {
        this._state = state;
        if (state.RemainingSeconds > state.WarningSeconds)
        {
            this._dismissed = null;
        }

        if (state.RemainingSeconds > state.WarningSeconds || this.HasEnded)
        {
            // There is nothing to try again.
            this._hasFailed = false;
        }

        this.StateHasChanged();
    });

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        this._isDisposed = true;
        this._isWatching = false;
        this.AuthenticationStateProvider.AuthenticationStateChanged -= this.OnAuthenticationStateChanged;
        await this.StopWatchingAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            this.AuthenticationStateProvider.AuthenticationStateChanged += this.OnAuthenticationStateChanged;
            await this.UpdateWatchingAsync().ConfigureAwait(true);
        }
    }

    private static bool IsInteropFailure(Exception exception)
        => exception is JSException or JSDisconnectedException or OperationCanceledException or ObjectDisposedException;

    /// <summary>
    /// The user can sign in without loading the page again, e.g. after the first user was created.
    /// </summary>
    private void OnAuthenticationStateChanged(Task<AuthenticationState> state) => _ = this.InvokeAsync(this.UpdateWatchingAsync);

    private async Task UpdateWatchingAsync()
    {
        this._hasUserChanged = true;
        if (this._isUpdating)
        {
            // Two starts at the same time would leave one which nobody stops. The running update considers the change afterwards.
            return;
        }

        this._isUpdating = true;
        try
        {
            while (this._hasUserChanged)
            {
                this._hasUserChanged = false;
                await this.StartOrStopWatchingAsync().ConfigureAwait(true);
            }
        }
        finally
        {
            this._isUpdating = false;
        }
    }

    private async Task StartOrStopWatchingAsync()
    {
        // Until the first user exists, the panel works without a session.
        var isAuthenticated = (await this.AuthenticationStateProvider.GetAuthenticationStateAsync().ConfigureAwait(true)).User.Identity?.IsAuthenticated is true;
        if (this._isDisposed || this._isWatching == isAuthenticated)
        {
            return;
        }

        this._isWatching = isAuthenticated;
        if (isAuthenticated)
        {
            await this.StartWatchingAsync().ConfigureAwait(true);
        }
        else
        {
            await this.StopWatchingAsync().ConfigureAwait(true);
            this._state = null;
            this.StateHasChanged();
        }
    }

    private async Task StartWatchingAsync()
    {
        this._reference ??= DotNetObjectReference.Create(this);
        try
        {
            this._jsModule ??= await this.JS.InvokeAsync<IJSObjectReference>("import", JsModulePath).ConfigureAwait(true);
            if (this._isWatching && this._watcher is null)
            {
                this._watcher = await this._jsModule.InvokeAsync<IJSObjectReference>("watch", this._reference).ConfigureAwait(true);
            }
        }
        catch (Exception ex) when (IsInteropFailure(ex))
        {
            // The page is usable without the notice, or was closed in the meantime.
            this.Logger.Log(this._isDisposed ? LogLevel.Debug : LogLevel.Warning, ex, "The end of the session can't be watched.");
        }

        if (!this._isWatching)
        {
            // It was too early to stop it when the notice was disposed.
            await this.StopWatchingAsync().ConfigureAwait(false);
        }
    }

    private async ValueTask StopWatchingAsync()
    {
        var (watcher, module, reference) = (this._watcher, this._jsModule, this._reference);
        (this._watcher, this._jsModule, this._reference) = (null, null, null);
        try
        {
            if (watcher is not null)
            {
                await watcher.InvokeVoidAsync("dispose").ConfigureAwait(false);
                await watcher.DisposeAsync().ConfigureAwait(false);
            }

            if (module is not null)
            {
                await module.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (IsInteropFailure(ex))
        {
            // The browser tab was closed, or doesn't answer anymore. There is nothing left to stop then.
            this.Logger.LogDebug(ex, "The browser couldn't stop watching the session.");
        }

        reference?.Dispose();
    }

    private async Task ExtendAsync()
    {
        if (this._watcher is null)
        {
            return;
        }

        this._isExtending = true;
        try
        {
            this._hasFailed = !await this._watcher.InvokeAsync<bool>("extend").ConfigureAwait(true) && !this.HasEnded;
        }
        catch (Exception ex) when (IsInteropFailure(ex))
        {
            // The user can try it again. An unhandled exception would end the page with its unsaved changes.
            this.Logger.LogWarning(ex, "The session couldn't be extended.");
            this._hasFailed = !this.HasEnded;
        }
        finally
        {
            this._isExtending = false;
        }
    }

    private void Dismiss() => this._dismissed = this.HasEnded;
}
