// <copyright file="SessionExpiryNotice.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Layout;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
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

    /// <summary>
    /// The dismissed notice: <c>true</c> for the one about the ended session, <c>false</c> for the warning.
    /// </summary>
    private bool? _dismissed;

    [Inject]
    private AuthenticationStateProvider AuthenticationStateProvider { get; set; } = null!;

    [Inject]
    private IJSRuntime JS { get; set; } = null!;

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
        await this.StopWatchingAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Until the first user exists, the panel works without a session.
        if (!firstRender || (await this.AuthenticationStateProvider.GetAuthenticationStateAsync().ConfigureAwait(true)).User.Identity?.IsAuthenticated is not true || this._isDisposed)
        {
            return;
        }

        this._reference = DotNetObjectReference.Create(this);
        try
        {
            this._jsModule = await this.JS.InvokeAsync<IJSObjectReference>("import", JsModulePath).ConfigureAwait(true);
            if (!this._isDisposed)
            {
                this._watcher = await this._jsModule.InvokeAsync<IJSObjectReference>("watch", this._reference).ConfigureAwait(true);
            }
        }
        catch (Exception ex) when (this._isDisposed && ex is (JSDisconnectedException or OperationCanceledException or ObjectDisposedException))
        {
            // The page was closed in the meantime.
        }

        if (this._isDisposed)
        {
            // It was too early to stop it when the notice was disposed.
            await this.StopWatchingAsync().ConfigureAwait(false);
        }
    }

    private async ValueTask StopWatchingAsync()
    {
        try
        {
            if (this._watcher is not null)
            {
                await this._watcher.InvokeVoidAsync("dispose").ConfigureAwait(false);
                await this._watcher.DisposeAsync().ConfigureAwait(false);
            }

            if (this._jsModule is not null)
            {
                await this._jsModule.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (JSDisconnectedException)
        {
            // The browser tab was closed.
        }

        this._reference?.Dispose();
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
        finally
        {
            this._isExtending = false;
        }
    }

    private void Dismiss() => this._dismissed = this.HasEnded;
}
