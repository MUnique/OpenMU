// <copyright file="AuditHistory.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// The page which shows the audit history, reverts configuration changes and closes entries without an outcome.
/// </summary>
public partial class AuditHistory : ComponentBase
{
    private const int PageSize = 50;

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private AdminAuditFilter _filter = AdminAuditFilter.None;
    private string? _operation;
    private string? _principal;
    private string? _outcome;
    private DateTime? _since;
    private DateTime? _until;
    private JsonObject? _page;
    private JsonObject? _selected;
    private string _note = string.Empty;
    private int _offset;
    private bool _unavailable;
    private bool _isLoading;

    [Inject]
    private AuditReadOperations Audit { get; set; } = null!;

    [Inject]
    private AuditWriteOperations AuditWrites { get; set; } = null!;

    [Inject]
    private ConfigurationWriteOperations ConfigurationWrites { get; set; } = null!;

    [Inject]
    private ReviewedChangeRunner Changes { get; set; } = null!;

    [Inject]
    private IJSRuntime JavaScript { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private ILogger<AuditHistory> Logger { get; set; } = null!;

    private int CurrentPage => (this._offset / PageSize) + 1;

    private int? TotalPages
        => this._page?["total"] is { } total
            ? Math.Max(1, (total.GetValue<int>() + PageSize - 1) / PageSize)
            : null;

    /// <summary>
    /// Gets the change of the selected entry. A successful one is part of the result, any other was only requested.
    /// </summary>
    private JsonNode? SelectedChange
        => Parse(this._selected?["resultJson"]?.GetValue<string>())?["change"] as JsonObject
           ?? Parse(this._selected?["argumentsJson"]?.GetValue<string>())?["change"] as JsonObject;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // Audit authorization needs the running circuit, which is absent during prerendering.
            await this.LoadAsync().ConfigureAwait(true);
        }
    }

    private static string GetTime(JsonNode? time)
        => time is null ? string.Empty : time.GetValue<DateTime>().ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);

    private static string Shorten(string? text) => text is { Length: > 120 } ? text[..120] + "…" : text ?? string.Empty;

    private static string GetOutcomeClass(string? outcome) => outcome switch
    {
        "Succeeded" => "text-bg-success",
        "Failed" => "text-bg-danger",
        "Pending" => "text-bg-warning",
        _ => "text-bg-secondary",
    };

    private static string GetOutcomeCaption(string? outcome) => outcome switch
    {
        "Succeeded" => Resources.AuditOutcomeSucceeded,
        "Failed" => Resources.AuditOutcomeFailed,
        "Pending" => Resources.AuditOutcomePending,
        "Refused" => Resources.AuditOutcomeRefused,
        AuditWriteOperations.ClosedOutcome => Resources.AuditOutcomeClosed,
        _ => outcome ?? string.Empty,
    };

    private static JsonObject? Parse(string? json)
    {
        try
        {
            return json is null ? null : JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Format(string? json) => Parse(json)?.ToJsonString(IndentedJson) ?? json ?? string.Empty;

    private async Task LoadAsync()
    {
        this._isLoading = true;
        await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
        try
        {
            this._page = await this.Audit.ListAsync(this._filter, this._offset, PageSize, default).ConfigureAwait(true);
            this._unavailable = false;
        }
        catch
        {
            this._unavailable = true;
        }
        finally
        {
            this._isLoading = false;
            await this.InvokeAsync(this.StateHasChanged).ConfigureAwait(true);
        }
    }

    private async Task ApplyFilterAsync()
    {
        this._filter = new AdminAuditFilter(
            this._operation,
            this._principal,
            this._outcome,
            this._since is { } since ? DateTime.SpecifyKind(since.Date, DateTimeKind.Utc) : null,
            this._until is { } until ? DateTime.SpecifyKind(until.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc) : null);
        this._offset = 0;
        this._selected = null;
        await this.LoadAsync().ConfigureAwait(true);
    }

    private async Task GoToPageAsync(int page)
    {
        if (this._isLoading)
        {
            return;
        }

        this._offset = (page - 1) * PageSize;
        this._selected = null;
        await this.LoadAsync().ConfigureAwait(true);
    }

    private void Select(JsonObject? item)
    {
        this._selected = item;
        this._note = string.Empty;
    }

    private async Task ExportAsync()
    {
        this._isLoading = true;
        try
        {
            var csv = await this.Audit.ExportAsync(this._filter, default).ConfigureAwait(true);
            await this.JavaScript.DownloadTextAsync($"audit-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv", csv).ConfigureAwait(true);
        }
        catch (AdminOperationException ex)
        {
            this.ToastService.ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error exporting the audit history.");
            this.ToastService.ShowError(string.Format(Resources.UnexpectedErrorOccurred, ex.Message));
        }
        finally
        {
            this._isLoading = false;
        }
    }

    private Task RevertAsync()
        => this.RunAsync(Resources.Revert, (id, apply, token) => this.ConfigurationWrites.RevertAsync(id, apply, token, default));

    private Task CloseEntryAsync()
        => this.RunAsync(Resources.AuditCloseEntry, (id, apply, token) => this.AuditWrites.CloseAsync(id, this._note, apply, token, default));

    private async Task RunAsync(string title, Func<Guid, bool, string?, ValueTask<JsonObject>> operation)
    {
        var id = this._selected!["id"]!.GetValue<Guid>();
        if (await this.Changes.RunAsync(title, (apply, token) => operation(id, apply, token)).ConfigureAwait(true) is not null)
        {
            this._selected = null;
            await this.LoadAsync().ConfigureAwait(true);
        }
    }
}
