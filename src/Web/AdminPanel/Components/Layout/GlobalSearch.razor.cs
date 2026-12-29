// <copyright file="GlobalSearch.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Layout;

using System.Threading;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared;
using MUnique.OpenMU.Web.Shared.Components;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// The search box in the header, which finds pages, accounts, characters, guilds, items and configuration properties.
/// </summary>
public partial class GlobalSearch : IAsyncDisposable
{
    private static readonly string JsModulePath =
        $"./_content/{typeof(GlobalSearch).Assembly.GetName().Name}/Components/Layout/{nameof(GlobalSearch)}.razor.js";

    private readonly Debouncer _debouncer = new(200);

    private ElementReference _input;
    private IJSObjectReference? _jsModule;
    private IJSObjectReference? _registration;

    private string _searchText = string.Empty;

    /// <summary>
    /// The text to which the results belong, or <c>null</c> when no results are shown.
    /// </summary>
    private string? _searchedText;
    private GlobalSearchResults _results = new([]);
    private bool _isLoading;

    /// <summary>
    /// The running search. A new one replaces and cancels it, no matter if it was started by a key, the focus or the enter key.
    /// </summary>
    private CancellationTokenSource? _runningSearch;
    private bool _isFocused;
    private int _selectedIndex;
    private bool _hasSelectionMoved;

    [Inject]
    private GlobalSearchService SearchService { get; set; } = null!;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    private NavigationHistory NavigationHistory { get; set; } = null!;

    [Inject]
    private IJSRuntime JS { get; set; } = null!;

    private bool IsOpen => this._searchedText is not null;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        this._debouncer.Dispose();
        this.CancelSearch();
        try
        {
            if (this._registration is not null)
            {
                await this._registration.InvokeVoidAsync("dispose").ConfigureAwait(false);
                await this._registration.DisposeAsync().ConfigureAwait(false);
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
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            this._jsModule = await this.JS.ImportModuleAsync(JsModulePath).ConfigureAwait(true);
            if (this._jsModule is { } module)
            {
                this._registration = await module.InvokeIfConnectedAsync<IJSObjectReference>("register", this._input).ConfigureAwait(true);
            }
        }

        if (this._hasSelectionMoved && this._registration is not null)
        {
            this._hasSelectionMoved = false;
            await this._registration.InvokeVoidIfConnectedAsync("showSelected").ConfigureAwait(true);
        }
    }

    private static string GetCaption(GlobalSearchResultKind kind) => kind switch
    {
        GlobalSearchResultKind.Page => Resources.Pages,
        GlobalSearchResultKind.Account => Resources.Accounts,
        GlobalSearchResultKind.Character => Resources.Characters,
        GlobalSearchResultKind.Guild => Resources.Guilds,
        GlobalSearchResultKind.Item => Resources.Items,
        _ => Resources.GameConfiguration,
    };

    private Task OnSearchFocusAsync()
    {
        this._isFocused = true;
        return this.SearchAsync(default);
    }

    private void OnSearchInput()
    {
        this._isFocused = true;
        _ = this._debouncer.DebounceAsync(token => this.InvokeAsync(() => this.SearchAsync(token)));
    }

    private async Task OnSearchBlurAsync()
    {
        this._isFocused = false;
        this._debouncer.Cancel();

        // A click on a result has to be handled first.
        await Task.Delay(100).ConfigureAwait(true);
        if (!this._isFocused)
        {
            this.Close();
        }
    }

    private async Task OnSearchKeyDownAsync(KeyboardEventArgs args)
    {
        switch (args.Key)
        {
            case "Escape":
                this._searchText = string.Empty;
                this.Close();
                break;
            case "ArrowDown" when this._results.Items.Count > 0:
                this.MoveSelection(1);
                break;
            case "ArrowUp" when this._results.Items.Count > 0:
                this.MoveSelection(-1);
                break;
            case "Enter":
                await this.OpenSelectedAsync().ConfigureAwait(true);
                break;
            default:
                // Other keys just change the text.
                break;
        }
    }

    private void MoveSelection(int offset)
    {
        this._selectedIndex = (this._selectedIndex + this._results.Items.Count + offset) % this._results.Items.Count;
        this._hasSelectionMoved = true;
    }

    private async Task OpenSelectedAsync()
    {
        // The key can be faster than the delayed search, and the previous results don't belong to the text anymore.
        if (this._searchedText != this._searchText)
        {
            this._debouncer.Cancel();
            await this.SearchAsync(default).ConfigureAwait(true);
            if (this._searchedText != this._searchText)
            {
                // The text changed again during the search.
                return;
            }
        }

        if (this._selectedIndex < this._results.Items.Count)
        {
            this.NavigateTo(this._results.Items[this._selectedIndex]);
        }
    }

    private async Task SearchAsync(CancellationToken cancellationToken)
    {
        var text = this._searchText;
        if (text.Trim().Length < GlobalSearchOperations.MinimumLength)
        {
            this.Close();
            this.StateHasChanged();
            return;
        }

        this.CancelSearch();
        using var search = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        this._runningSearch = search;
        this._isLoading = true;
        this.StateHasChanged();
        try
        {
            var results = await this.SearchService.SearchAsync(text, search.Token, first => this.InvokeAsync(() => this.ShowResults(search, text, first))).ConfigureAwait(true);
            this.ShowResults(search, text, results);
        }
        catch (OperationCanceledException)
        {
            // The text changed meanwhile, so another search follows.
        }
        finally
        {
            if (this._runningSearch == search)
            {
                this._runningSearch = null;
                this._isLoading = false;
                this.StateHasChanged();
            }
        }
    }

    private void CancelSearch()
    {
        var search = this._runningSearch;
        this._runningSearch = null;
        this._isLoading = false;
        search?.Cancel();
    }

    private void ShowResults(CancellationTokenSource search, string text, GlobalSearchResults results)
    {
        if (this._runningSearch != search || text != this._searchText || !this._isFocused)
        {
            return;
        }

        if (this._searchedText != text || this._selectedIndex >= results.Items.Count)
        {
            // Otherwise, only more results are added, so the user can already select one.
            this._selectedIndex = 0;
        }

        this._results = results;
        this._searchedText = text;
        this.StateHasChanged();
    }

    private void Close()
    {
        this.CancelSearch();
        this._searchedText = null;
        this._results = new([]);
        this._selectedIndex = 0;
    }

    private void NavigateTo(GlobalSearchResult result)
    {
        this._debouncer.Cancel();
        this._searchText = string.Empty;
        this.Close();
        this.NavigationHistory.Clear();
        this.NavigationManager.NavigateTo(result.Url);
    }
}
