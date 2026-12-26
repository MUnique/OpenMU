// <copyright file="Compensation.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// Sends a gift to many characters or accounts, and shows who got the gifts of previous campaigns.
/// </summary>
public partial class Compensation : ComponentBase
{
    private static readonly char[] Separators = ['\r', '\n', ',', ';', '\t', ' '];

    private string _campaign = string.Empty;
    private string _recipients = string.Empty;
    private bool _areLoginNames;
    private CompensationGiftType _type;
    private int _amount;
    private ItemSpecification? _item;

    private CompensationRequest? _request;
    private CompensationBatch? _batch;
    private bool _wasSent;
    private bool _isProcessing;
    private bool _isSending;

    private IReadOnlyList<CompensationCampaign>? _campaigns;
    private IReadOnlyList<CompensationDelivery> _deliveries = [];
    private string? _selectedCampaign;

    [Inject]
    private CompensationOperations Operations { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private ILogger<Compensation> Logger { get; set; } = null!;

    private string GiftText => this._batch?.ItemName ?? $"{this._amount.ToString("N0", CultureInfo.CurrentCulture)} {GetCaption(this._type)}";

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Operations need an interactive circuit, so nothing can be loaded while the page is prerendered.
        if (firstRender)
        {
            await this.RunAsync(this.LoadCampaignsAsync).ConfigureAwait(true);
            this.StateHasChanged();
        }
    }

    private static string GetCaption(CompensationGiftType type) => type switch
    {
        CompensationGiftType.Zen => Resources.Zen,
        CompensationGiftType.Item => Resources.Item,
        _ => CashShopCoinCaption.Get(Enum.Parse<CashShopCoinType>(type.ToString())),
    };

    private static string GetCaption(CompensationStatus status) => status switch
    {
        CompensationStatus.Ready => Resources.GiftReady,
        CompensationStatus.Delivered => Resources.GiftDelivered,
        CompensationStatus.Inbox => Resources.GiftInInbox,
        CompensationStatus.AlreadyHandled => Resources.GiftAlreadyHandled,
        CompensationStatus.Failed => Resources.GiftFailed,
        CompensationStatus.Unclear => Resources.GiftUnclear,
        CompensationStatus.Ambiguous => Resources.RecipientAmbiguous,
        _ => Resources.RecipientNotFound,
    };

    private static string GetBadge(CompensationStatus status) => status switch
    {
        CompensationStatus.Ready => "text-bg-primary",
        CompensationStatus.Delivered => "text-bg-success",
        CompensationStatus.Inbox => "text-bg-info",
        CompensationStatus.AlreadyHandled => "text-bg-secondary",
        CompensationStatus.Failed => "text-bg-danger",
        _ => "text-bg-warning",
    };

    private static CompensationStatus GetStatus(CompensationOutcome outcome) => outcome switch
    {
        CompensationOutcome.Delivered => CompensationStatus.Delivered,
        CompensationOutcome.Failed => CompensationStatus.Failed,
        _ => CompensationStatus.Unclear,
    };

    /// <summary>
    /// Changes the input, which makes the shown review outdated.
    /// </summary>
    private void Change(Action change)
    {
        change();
        this._batch = null;
        this._request = null;
    }

    private Task AddOnlineCharactersAsync() => this.RunAsync(async () =>
    {
        var names = await this.Operations.GetOnlineCharactersAsync(default).ConfigureAwait(true);
        if (names.Count == 0)
        {
            this.ToastService.ShowInfo(Resources.NobodyOnline);
            return;
        }

        this.Change(() =>
        {
            this._areLoginNames = false;
            this._recipients = string.Join(Environment.NewLine, this._recipients.Split(Separators, StringSplitOptions.RemoveEmptyEntries).Union(names, StringComparer.Ordinal));
        });
    });

    private Task CheckAsync() => this.RunAsync(async () =>
    {
        this._batch = null;
        var names = this._recipients.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        var request = new CompensationRequest(this._campaign, names, this._areLoginNames, new CompensationGift(this._type, this._amount, this._type == CompensationGiftType.Item ? this._item : null));
        this._batch = await this.Operations.SendAsync(request, false, null, default).ConfigureAwait(true);
        this._request = request;
        this._wasSent = false;
    });

    private Task SendAsync() => this.RunAsync(async () =>
    {
        if (this._request is not { } request || this._batch?.ConfirmationToken is not { } token)
        {
            return;
        }

        this._isSending = true;
        this.StateHasChanged();
        try
        {
            var result = await this.Operations.SendAsync(request, true, token, default).ConfigureAwait(true);
            this._batch = result;
            this._wasSent = true;
        }
        catch
        {
            // The token can only be used once, so a new review is needed.
            this._batch = null;
            throw;
        }
        finally
        {
            this._isSending = false;
        }

        await this.LoadCampaignsAsync().ConfigureAwait(true);
    });

    private Task SelectCampaignAsync(string? campaign) => this.RunAsync(async () =>
    {
        this._deliveries = campaign is null ? [] : await this.Operations.GetDeliveriesAsync(campaign, default).ConfigureAwait(true);
        this._selectedCampaign = campaign;
    });

    private Task ResolveAsync(CompensationDelivery delivery, bool wasDelivered) => this.RunAsync(async () =>
    {
        await this.Operations.ResolveAsync(delivery.Id, wasDelivered, default).ConfigureAwait(true);
        await this.LoadCampaignsAsync().ConfigureAwait(true);
    });

    private async Task LoadCampaignsAsync()
    {
        this._campaigns = await this.Operations.GetCampaignsAsync(default).ConfigureAwait(true);
        if (this._selectedCampaign is { } selected)
        {
            this._deliveries = await this.Operations.GetDeliveriesAsync(selected, default).ConfigureAwait(true);
        }
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (this._isProcessing)
        {
            return;
        }

        this._isProcessing = true;
        try
        {
            await action().ConfigureAwait(true);
        }
        catch (AdminOperationException ex)
        {
            this.ToastService.ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "An unexpected error occurred on the compensation page.");
            this.ToastService.ShowError(string.Format(Resources.UnexpectedErrorOccurred, ex.Message));
        }
        finally
        {
            this._isProcessing = false;
        }
    }
}
