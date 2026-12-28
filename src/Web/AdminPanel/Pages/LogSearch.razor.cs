// <copyright file="LogSearch.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared;
using MUnique.OpenMU.Web.Shared.Components.Toast;

/// <summary>
/// The page which searches all log files of the server process.
/// </summary>
public partial class LogSearch : ComponentBase, IDisposable
{
    private const int CustomRange = 0;
    private const int MaximumLines = 100;

    private static readonly int[] RangeHours = [1, 6, 24, 7 * 24, 30 * 24];
    private static readonly TimeSpan LiveInterval = TimeSpan.FromSeconds(3);

    private readonly CancellationTokenSource _disposeCts = new();
    private JsonObject? _result;
    private string? _error;
    private string _text = string.Empty;
    private string? _level;
    private int _range = 24;
    private DateTime _since = DateTime.UtcNow.Date;
    private DateTime _until = DateTime.UtcNow.Date.AddDays(1);
    private bool _isLoading;
    private bool _isLive;

    [Inject]
    private LogOperations Logs { get; set; } = null!;

    [Inject]
    private IJSRuntime JavaScript { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private ILogger<LogSearch> Logger { get; set; } = null!;

    /// <inheritdoc />
    public void Dispose()
    {
        this._isLive = false;
        this._disposeCts.Cancel();
        this._disposeCts.Dispose();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // The operations need the running circuit, which is absent during prerendering.
            await this.SearchAsync().ConfigureAwait(true);

            // It isn't rendered automatically after this method.
            this.StateHasChanged();
        }
    }

    private static string? GetLevelClass(string? level) => level switch
    {
        "Error" or "Fatal" => "text-danger",
        "Warning" => "text-warning-emphasis",
        _ => null,
    };

    private (DateTimeOffset Since, DateTimeOffset? Until) GetRange()
        => this._range == CustomRange
            ? (new DateTimeOffset(DateTime.SpecifyKind(this._since, DateTimeKind.Utc)), new DateTimeOffset(DateTime.SpecifyKind(this._until, DateTimeKind.Utc)))
            : (DateTimeOffset.UtcNow.AddHours(-this._range).AddSeconds(1), null);

    private async Task SearchAsync()
    {
        this._isLoading = true;
        var cancellationToken = this._disposeCts.Token;
        try
        {
            var (since, until) = this.GetRange();
            this._result = await this.Logs.SearchAsync(this._text, since, until, string.IsNullOrEmpty(this._level) ? null : this._level, MaximumLines, 0, true, cancellationToken).ConfigureAwait(true);
            this._error = null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (AdminOperationException ex)
        {
            this._error = ex.Message;
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error searching the log files.");
            this._error = string.Format(Resources.UnexpectedErrorOccurred, ex.Message);
        }
        finally
        {
            this._isLoading = false;
        }
    }

    private async Task ToggleLiveAsync(ChangeEventArgs e)
    {
        this._isLive = e.Value is true;
        if (!this._isLive)
        {
            return;
        }

        var cancellationToken = this._disposeCts.Token;
        using var timer = new PeriodicTimer(LiveInterval);
        try
        {
            // The filters can be changed while following; a custom time range has a fixed end, so there is nothing to follow.
            while (this._isLive && this._range != CustomRange)
            {
                await this.SearchAsync().ConfigureAwait(true);
                this.StateHasChanged();
                await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(true);
            }

            this._isLive = false;
        }
        catch (OperationCanceledException)
        {
            // The page was left.
        }
    }

    private async Task ExportAsync()
    {
        this._isLoading = true;
        try
        {
            var (since, until) = this.GetRange();
            var text = await this.Logs.ExportAsync(this._text, since, until, string.IsNullOrEmpty(this._level) ? null : this._level, this._disposeCts.Token).ConfigureAwait(true);
            await this.JavaScript.DownloadTextAsync($"log-{DateTime.UtcNow:yyyyMMdd-HHmmss}.txt", text).ConfigureAwait(true);
        }
        catch (AdminOperationException ex)
        {
            this.ToastService.ShowError(ex.Message);
        }
        catch (Exception) when (this._disposeCts.IsCancellationRequested)
        {
            // The page was left.
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error exporting the log.");
            this.ToastService.ShowError(string.Format(Resources.UnexpectedErrorOccurred, ex.Message));
        }
        finally
        {
            this._isLoading = false;
        }
    }
}
