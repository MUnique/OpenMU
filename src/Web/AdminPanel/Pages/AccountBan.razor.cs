// <copyright file="AccountBan.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// The page which bans an account or lifts its ban.
/// </summary>
public partial class AccountBan : ComponentBase
{
    private const int CustomDuration = 0;
    private const int PermanentDuration = -1;

    private static readonly int[] PresetHours = [1, 6, 24, 3 * 24, 7 * 24, 30 * 24];

    private readonly BanInput _input = new();
    private JsonObject? _account;
    private AccountState _state;
    private string? _error;
    private bool _isProcessing;

    /// <summary>
    /// Gets or sets the login name of the account.
    /// </summary>
    [Parameter]
    public string LoginName { get; set; } = string.Empty;

    [Inject]
    private AccountReadOperations AccountReads { get; set; } = null!;

    [Inject]
    private AccountWriteOperations AccountWrites { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private IModalService ModalService { get; set; } = null!;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // The operations need the running circuit, which is absent during prerendering.
            await this.LoadAsync().ConfigureAwait(true);
            this.StateHasChanged();
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            this._account = await this.AccountReads.GetAsync(this.LoginName, default).ConfigureAwait(true);
            this._state = Enum.Parse<AccountState>(this._account["state"]!.GetValue<string>());
            this._error = null;
        }
        catch (AdminOperationException ex)
        {
            this._error = ex.Message;
        }
    }

    private async Task OnBanAsync()
    {
        DateTimeOffset? until = this._input.Duration switch
        {
            PermanentDuration => null,
            CustomDuration => new DateTimeOffset(DateTime.SpecifyKind(this._input.Until, DateTimeKind.Utc)),
            var hours => DateTimeOffset.UtcNow.AddHours(hours),
        };
        var question = until is { } end
            ? string.Format(Resources.BanUntilQuestion, this.LoginName, $"{end.UtcDateTime:yyyy-MM-dd HH:mm}")
            : string.Format(Resources.BanPermanentlyQuestion, this.LoginName);
        if (await this.ModalService.ShowQuestionAsync(Resources.Ban, question).ConfigureAwait(true))
        {
            await this.RunAsync(() => this.AccountWrites.BanAsync(this.LoginName, until, this._input.Reason, default), Resources.AccountBanned).ConfigureAwait(true);
        }
    }

    private async Task OnUnbanAsync()
    {
        if (string.IsNullOrWhiteSpace(this._input.Reason))
        {
            this.ToastService.ShowError(Resources.BanReasonRequired);
            return;
        }

        await this.RunAsync(() => this.AccountWrites.UnbanAsync(this.LoginName, this._input.Reason, default), Resources.AccountUnbanned).ConfigureAwait(true);
    }

    private async Task RunAsync(Func<ValueTask<JsonObject>> operation, string successMessage)
    {
        this._isProcessing = true;
        try
        {
            await operation().ConfigureAwait(true);
            this.ToastService.ShowSuccess(successMessage);
            this._input.Reason = string.Empty;
        }
        catch (AdminOperationException ex)
        {
            this.ToastService.ShowError(ex.Message);
        }
        finally
        {
            this._isProcessing = false;
        }

        await this.LoadAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// The input for a ban.
    /// </summary>
    private sealed class BanInput
    {
        /// <summary>
        /// Gets or sets the duration in hours, or one of the special values.
        /// </summary>
        public int Duration { get; set; } = 24;

        /// <summary>
        /// Gets or sets the end (UTC), if it's not a preset duration.
        /// </summary>
        public DateTime Until { get; set; } = DateTime.UtcNow.Date.AddDays(1);

        /// <summary>
        /// Gets or sets the reason.
        /// </summary>
        [Required(ErrorMessageResourceType = typeof(Resources), ErrorMessageResourceName = nameof(Resources.BanReasonRequired))]
        [MaxLength(1000)]
        public string Reason { get; set; } = string.Empty;
    }
}
