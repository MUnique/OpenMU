// <copyright file="AgentConsent.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// The page on which a user allows or denies the connection of a hosted AI agent.
/// </summary>
/// <remarks>
/// The authorization endpoint validates the request of the agent and redirects to this page with
/// a protected <see cref="AgentConsentRequest"/>. The decision is posted back to the authorization
/// endpoint as a plain form, together with the original parameters of the request.
/// </remarks>
public partial class AgentConsent : IDisposable
{
    private AgentConsentRequest? _request;
    private AuthenticationStateChangedHandler? _authenticationStateChangedHandler;

    /// <summary>
    /// Gets or sets the protected consent request.
    /// </summary>
    [SupplyParameterFromQuery(Name = "request")]
    public string? ProtectedRequest { get; set; }

    private string? PreselectedRole { get; set; }

    private bool IsLoading { get; set; } = true;

    [Inject]
    private IDataProtectionProvider DataProtectionProvider { get; set; } = null!;

    [Inject]
    private AuthenticationStateProvider AuthenticationStateProvider { get; set; } = null!;

    /// <inheritdoc />
    public void Dispose()
    {
        this.AuthenticationStateProvider.AuthenticationStateChanged -= this._authenticationStateChangedHandler;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        this._authenticationStateChangedHandler = state => _ = this.InvokeAsync(this.RefreshAsync);
        this.AuthenticationStateProvider.AuthenticationStateChanged += this._authenticationStateChangedHandler;
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync().ConfigureAwait(true);
        await this.LoadRequestAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// The request is only shown to the user for whom it was created, so it's checked again when the user changes.
    /// </summary>
    private async Task RefreshAsync()
    {
        await this.LoadRequestAsync().ConfigureAwait(true);
        this.StateHasChanged();
    }

    private async Task LoadRequestAsync()
    {
        var state = await this.AuthenticationStateProvider.GetAuthenticationStateAsync().ConfigureAwait(true);
        this._request = this.Unprotect(state.User);
        this.PreselectedRole = this._request?.GrantableRoles.FirstOrDefault(role => role == AdminRoles.Viewer)
                                ?? this._request?.GrantableRoles.FirstOrDefault();
        this.IsLoading = false;
    }

    private AgentConsentRequest? Unprotect(ClaimsPrincipal user)
    {
        if (string.IsNullOrEmpty(this.ProtectedRequest)
            || !Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return null;
        }

        try
        {
            var json = this.DataProtectionProvider
                .CreateProtector(AgentConsentRequest.ProtectorPurpose)
                .ToTimeLimitedDataProtector()
                .Unprotect(this.ProtectedRequest);
            var request = JsonSerializer.Deserialize<AgentConsentRequest>(json);

            // A request is only shown to the user for whom it was created.
            return request?.UserId == userId ? request : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }
}
