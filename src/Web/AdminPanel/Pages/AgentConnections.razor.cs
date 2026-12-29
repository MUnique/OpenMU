// <copyright file="AgentConnections.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// The page which lists and revokes the connections of hosted AI agents.
/// </summary>
/// <remarks>
/// Every user sees the own connections. Administrators see the connections of all users.
/// </remarks>
public partial class AgentConnections : IDisposable
{
    private bool _showsAllUsers;
    private AuthenticationStateChangedHandler? _authenticationStateChangedHandler;
    private Guid? _userId;

    private IReadOnlyList<AgentConnection> Connections { get; set; } = [];

    private IReadOnlyDictionary<Guid, string> UserNames { get; set; } = new Dictionary<Guid, string>();

    private bool IsLoading { get; set; } = true;

    [Inject]
    private IServiceProvider ServiceProvider { get; set; } = null!;

    [Inject]
    private AuthenticationStateProvider AuthenticationStateProvider { get; set; } = null!;

    [Inject]
    private IAdminUserRepository Users { get; set; } = null!;

    [Inject]
    private IModalService ModalService { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private ILogger<AgentConnections> Logger { get; set; } = null!;

    /// <summary>
    /// Gets the service of the agent connections. It's only available when the MCP endpoint and OAuth are enabled.
    /// </summary>
    private IAgentConnectionService? ConnectionService => this.ServiceProvider.GetService<IAgentConnectionService>();

    /// <inheritdoc />
    public void Dispose()
    {
        this.AuthenticationStateProvider.AuthenticationStateChanged -= this._authenticationStateChangedHandler;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        this._authenticationStateChangedHandler = state => _ = this.InvokeAsync(this.RefreshAsync);
        this.AuthenticationStateProvider.AuthenticationStateChanged += this._authenticationStateChangedHandler;
        await this.LoadForCurrentUserAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// The user or its roles can change while the page is open, e.g. when the session is revoked.
    /// </summary>
    private async Task RefreshAsync()
    {
        await this.LoadForCurrentUserAsync().ConfigureAwait(true);
        this.StateHasChanged();
    }

    private async Task LoadForCurrentUserAsync()
    {
        var state = await this.AuthenticationStateProvider.GetAuthenticationStateAsync().ConfigureAwait(true);
        this.Connections = [];
        this.UserNames = new Dictionary<Guid, string>();
        this._showsAllUsers = state.User.IsInRole(AdminRoles.Administrator);
        this._userId = Guid.TryParse(state.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
        await this.LoadAsync().ConfigureAwait(true);
    }

    private async Task LoadAsync()
    {
        try
        {
            if (this.ConnectionService is { } service && (this._showsAllUsers || this._userId is not null))
            {
                this.Connections = await service.GetConnectionsAsync(this._showsAllUsers ? null : this._userId).ConfigureAwait(true);
            }

            if (this._showsAllUsers)
            {
                this.UserNames = (await this.Users.GetAllAsync().ConfigureAwait(true)).ToDictionary(u => u.Id, u => u.LoginName);
            }
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "The agent connections couldn't be loaded.");
            this.ToastService.ShowError(ex.Message);
        }
        finally
        {
            this.IsLoading = false;
        }
    }

    private async Task OnRevokeAsync(AgentConnection connection)
    {
        if (this.ConnectionService is not { } service)
        {
            return;
        }

        var question = string.Format(AgentConnectionResources.RevokeQuestion, connection.ClientName);
        if (!await this.ModalService.ShowQuestionAsync(AgentConnectionResources.Revoke, question).ConfigureAwait(true))
        {
            return;
        }

        try
        {
            await service.RevokeAsync(connection.Id, this._showsAllUsers ? null : this._userId).ConfigureAwait(true);
            this.ToastService.ShowSuccess(AgentConnectionResources.Revoked);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "The agent connection {ConnectionId} couldn't be revoked.", connection.Id);
            this.ToastService.ShowError(ex.Message);
        }

        await this.LoadAsync().ConfigureAwait(true);
    }
}
