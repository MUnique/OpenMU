// <copyright file="Economy.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Operations.Economy;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// Shows the money and jewels of all players, who has an item, and which items could have been duplicated.
/// </summary>
public partial class Economy : ComponentBase
{
    private const string ItemsView = "items";
    private const string DuplicatesView = "duplicates";
    private const int PageSize = 50;
    private const int MaximumGroups = 100;
    private static readonly int[] Periods = [30, 90, 365];

    private EconomyCensus? _census;
    private IReadOnlyList<EconomyTrendPoint> _trend = [];
    private string _measure = string.Empty;
    private int _days = Periods[0];

    private string _search = string.Empty;
    private IReadOnlyList<ItemChoices>? _matches;
    private ItemChoices? _item;
    private int _minimumLevel;
    private int _page = 1;
    private ItemHolders? _holders;

    private int _minimumOptions = 4;
    private DuplicateReport? _duplicates;
    private bool _isProcessing;
    private bool _hasFailed;

    /// <summary>
    /// Gets or sets the view: <c>items</c>, <c>duplicates</c>, or none for the money and jewels.
    /// </summary>
    [SupplyParameterFromQuery(Name = "view")]
    public string? View { get; set; }

    [Inject]
    private EconomyOperations Operations { get; set; } = null!;

    [Inject]
    private CharacterReadOperations Items { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private ILogger<Economy> Logger { get; set; } = null!;

    private bool IsCensus => this.View is not (ItemsView or DuplicatesView);

    private string MeasureName => this._census?.Jewels.FirstOrDefault(jewel => EconomyCounter.GetKey(jewel.Group, jewel.Number) == this._measure)?.Name ?? Resources.TotalZen;

    /// <summary>
    /// Gets the values of the selected measure. The current count takes the place of the sample of today.
    /// </summary>
    private IReadOnlyList<(DateOnly Date, long Value)> TrendValues
    {
        get
        {
            var today = this._census is { } census ? DateOnly.FromDateTime(census.CountedAt) : default;
            var values = this._trend.Where(point => point.Date != today)
                .Select(point => (point.Date, Value: this._measure.Length == 0 ? point.InventoryZen + point.VaultZen : point.Jewels.TryGetValue(this._measure, out var pieces) ? pieces : (long?)null))
                .Where(point => point.Value is not null)
                .Select(point => (point.Date, Value: point.Value!.Value))
                .ToList();
            if (this._census is { } current)
            {
                values.Add((today, this._measure.Length == 0 ? current.InventoryZen + current.VaultZen : current.Jewels.First(jewel => EconomyCounter.GetKey(jewel.Group, jewel.Number) == this._measure).Pieces));
            }

            return values.OrderBy(value => value.Date).ToList();
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Operations need an interactive circuit, so nothing can be loaded while the page is prerendered.
        if (this.IsCensus && this._census is null && !this._isProcessing && !this._hasFailed)
        {
            await this.RunAsync(() => this.LoadCensusAsync(false)).ConfigureAwait(true);
            this._hasFailed = this._census is null;
            this.StateHasChanged();
        }
    }

    private static string Format(long value) => value.ToString("N0", CultureInfo.CurrentCulture);

    private async Task LoadCensusAsync(bool refresh)
    {
        this.StateHasChanged();
        this._census = await this.Operations.GetCensusAsync(refresh, default).ConfigureAwait(true);

        // The count is shown even if the trend can't be loaded.
        this.StateHasChanged();
        this._trend = await this.Operations.GetTrendAsync(this._days, default).ConfigureAwait(true);
    }

    private Task RefreshCensusAsync() => this.RunAsync(() => this.LoadCensusAsync(true));

    private Task ChangeDaysAsync(int days) => this.RunAsync(async () =>
    {
        this._days = days;
        this._trend = await this.Operations.GetTrendAsync(days, default).ConfigureAwait(true);
    });

    private Task SearchAsync(string text) => this.TryAsync(async () =>
    {
        this._search = text;
        var matches = string.IsNullOrWhiteSpace(text) ? null : await this.Items.FindItemsAsync(text, default).ConfigureAwait(true);

        // A later input could have been faster.
        if (this._search == text)
        {
            this._matches = matches;
        }
    });

    private Task SelectItemAsync(ItemChoices item)
    {
        this._item = item;
        this._search = string.Empty;
        this._matches = null;
        return this.LoadHoldersAsync(1);
    }

    private Task ChangeMinimumLevelAsync(int level)
    {
        this._minimumLevel = Math.Clamp(level, 0, 15);
        return this._item is null ? Task.CompletedTask : this.LoadHoldersAsync(1);
    }

    private Task LoadHoldersAsync(int page) => this.RunAsync(async () =>
    {
        var item = this._item!;
        this._holders = await this.Operations.FindHoldersAsync(item.Group, item.Number, (byte)this._minimumLevel, (page - 1) * PageSize, PageSize, default).ConfigureAwait(true);
        this._page = page;
    });

    private Task ScanAsync() => this.RunAsync(async () =>
    {
        this._duplicates = null;
        this._duplicates = await this.Operations.FindDuplicatesAsync(this._minimumOptions, 0, MaximumGroups, default).ConfigureAwait(true);
    });

    private async Task RunAsync(Func<Task> action)
    {
        if (this._isProcessing)
        {
            return;
        }

        this._isProcessing = true;
        await this.TryAsync(action).ConfigureAwait(true);
        this._isProcessing = false;
    }

    private async Task TryAsync(Func<Task> action)
    {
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
            this.Logger.LogError(ex, "An unexpected error occurred on the economy page.");
            this.ToastService.ShowError(string.Format(CultureInfo.CurrentCulture, Resources.UnexpectedErrorOccurred, ex.Message));
        }
    }
}
