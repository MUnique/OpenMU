// <copyright file="Typeahead.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

/// <summary>
/// A custom typeahead component that supports single and multiple selections.
/// </summary>
/// <typeparam name="TItem">The type of the item.</typeparam>
/// <typeparam name="TValue">The type of the value.</typeparam>
public partial class Typeahead<TItem, TValue> : ComponentBase, IDisposable
{
    private Debouncer _searchDebouncer = null!;

    private bool _isOpen;
    private bool _isLoading;
    private int _focusedIndex = -1;
    private string _searchText = string.Empty;
    private ElementReference _searchInput;
    private CancellationTokenSource? _searchCts;
    private List<TItem> _suggestions = new();

    /// <summary>
    /// Gets or sets the debounce delay in milliseconds.
    /// </summary>
    [Parameter]
    public int DebounceTime { get; set; } = 300;

    /// <summary>
    /// Gets or sets the element id.
    /// </summary>
    [Parameter]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the placeholder.
    /// </summary>
    [Parameter]
    public string Placeholder { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the compact size variant should be used.
    /// </summary>
    [Parameter]
    public bool Small { get; set; }

    /// <summary>
    /// Gets or sets the search method.
    /// </summary>
    [Parameter]
    public Func<string, CancellationToken, Task<IEnumerable<TItem>>> SearchMethod { get; set; } = null!;

    /// <summary>
    /// Gets or sets a function to extract the value from the item.
    /// </summary>
    [Parameter]
    public Func<TItem, TValue>? ValueSelector { get; set; }

    /// <summary>
    /// Gets or sets a function to extract the item from the value.
    /// </summary>
    [Parameter]
    public Func<TValue, TItem>? ItemSelector { get; set; }

    /// <summary>
    /// Gets or sets a function to extract the display text from the item.
    /// </summary>
    [Parameter]
    public Func<TItem, string>? TextSelector { get; set; }

    /// <summary>
    /// Gets or sets the single value.
    /// </summary>
    [Parameter]
    public TValue? Value { get; set; }

    /// <summary>
    /// Gets or sets the value changed callback.
    /// </summary>
    [Parameter]
    public EventCallback<TValue?> ValueChanged { get; set; }

    /// <summary>
    /// Gets or sets the value expression.
    /// </summary>
    [Parameter]
    public System.Linq.Expressions.Expression<Func<TValue>>? ValueExpression { get; set; }

    /// <summary>
    /// Gets or sets the multiple values.
    /// </summary>
    [Parameter]
    public IList<TValue>? Values { get; set; }

    /// <summary>
    /// Gets or sets the values changed callback.
    /// </summary>
    [Parameter]
    public EventCallback<IList<TValue>?> ValuesChanged { get; set; }

    /// <summary>
    /// Gets or sets the values expression.
    /// </summary>
    [Parameter]
    public System.Linq.Expressions.Expression<Func<IList<TValue>>>? ValuesExpression { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the dropdown is enabled.
    /// </summary>
    [Parameter]
    public bool EnableDropDown { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to show the dropdown on focus.
    /// </summary>
    [Parameter]
    public bool ShowDropDownOnFocus { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the search text should be cleared when the field receives focus.
    /// </summary>
    [Parameter]
    public bool ClearSearchOnFocus { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of suggestions.
    /// </summary>
    [Parameter]
    public int MaximumSuggestions { get; set; } = 10;

    /// <summary>
    /// Gets or sets the selected item template.
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? SelectedTemplate { get; set; }

    /// <summary>
    /// Gets or sets the result item template.
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? ResultTemplate { get; set; }

    private bool IsMultiple => this.Values != null || this.ValuesChanged.HasDelegate;

    /// <inheritdoc />
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
#pragma warning disable VSTHRD103 // Dispose(bool) is synchronous, so CancelAsync can't be awaited here.
            this._searchCts?.Cancel();
#pragma warning restore VSTHRD103
            this._searchCts?.Dispose();
            this._searchCts = null;
            this._searchDebouncer?.Dispose();
        }
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        this._searchDebouncer = new Debouncer(this.DebounceTime);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (!this.IsMultiple && !EqualityComparer<TValue>.Default.Equals(this.Value!, default!))
        {
            var text = this.GetItemText(this.GetItemFromValue(this.Value!));
            if (this._searchText != text && !this._isOpen)
            {
                this._searchText = text;
            }
        }
        else if (!this.IsMultiple && EqualityComparer<TValue>.Default.Equals(this.Value!, default!))
        {
            if (!this._isOpen)
            {
                this._searchText = string.Empty;
            }
        }
        else
        {
            // Multiple selection mode, no action needed for single-value parameter.
        }
    }

    private async Task OnSearchInputAsync()
    {
        if (!this.IsMultiple)
        {
            if (string.IsNullOrEmpty(this._searchText))
            {
                this._searchDebouncer.Cancel();
                this._isOpen = false;
                await this.SelectResultAsync(default).ConfigureAwait(false);
                return;
            }
        }

        this._isOpen = true;
        this._isLoading = true;
        this.StateHasChanged();

        _ = this._searchDebouncer.DebounceAsync(async () =>
        {
            await this.InvokeAsync(async () =>
            {
                await this.PerformSearchAsync().ConfigureAwait(false);
            }).ConfigureAwait(true);
        });
    }

    private async Task OnFocusAsync()
    {
        if (this.ShowDropDownOnFocus)
        {
            this._searchDebouncer.Cancel();

            if (this.ClearSearchOnFocus)
            {
                this._searchText = string.Empty;
            }

            await this.PerformSearchAsync().ConfigureAwait(false);
        }
    }

    private async Task OnFocusOutAsync(FocusEventArgs args)
    {
        // Allow time for click events on results to process
        await Task.Delay(150).ConfigureAwait(true);
        this._isOpen = false;
        if (!this.IsMultiple)
        {
            this._searchText = EqualityComparer<TValue>.Default.Equals(this.Value!, default!) ? string.Empty : this.GetItemText(this.GetItemFromValue(this.Value!));
        }
        else
        {
            this._searchText = string.Empty;
        }

        this.StateHasChanged();
    }

    private async Task PerformSearchAsync()
    {
        if (this._searchCts is { } previousCts)
        {
            await previousCts.CancelAsync().ConfigureAwait(true);
            previousCts.Dispose();
        }

        var cts = new CancellationTokenSource();
        this._searchCts = cts;
        var token = cts.Token;

        this._isLoading = true;
        this._isOpen = true;
        this._focusedIndex = -1;
        this.StateHasChanged();

        try
        {
            var results = await this.SearchMethod(this._searchText, token).ConfigureAwait(true);
            if (!token.IsCancellationRequested)
            {
                IEnumerable<TItem> filteredResults = results ?? Enumerable.Empty<TItem>();
                if (this.IsMultiple && this.Values != null)
                {
                    filteredResults = filteredResults.Where(s => !this.Values.Contains(
                        this.ValueSelector != null ? this.ValueSelector(s!) : (TValue)(object)s!));
                }

                this._suggestions = filteredResults.Take(this.MaximumSuggestions).ToList();
            }
        }
        catch (TaskCanceledException)
        {
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                this._isLoading = false;
                this.StateHasChanged();
            }

            if (this._searchCts == cts)
            {
                this._searchCts = null;
                cts.Dispose();
            }
        }
    }

    private async Task OnKeyDownAsync(KeyboardEventArgs args)
    {
        if (!this._isOpen && args.Key == "ArrowDown")
        {
            this._searchDebouncer.Cancel();
            await this.PerformSearchAsync().ConfigureAwait(false);
            return;
        }

        if (this._isOpen && this._suggestions.Any())
        {
            if (args.Key == "ArrowDown")
            {
                this._focusedIndex = Math.Min(this._focusedIndex + 1, this._suggestions.Count - 1);
            }
            else if (args.Key == "ArrowUp")
            {
                this._focusedIndex = Math.Max(this._focusedIndex - 1, 0);
            }
            else if (args.Key == "Enter")
            {
                if (this._focusedIndex >= 0 && this._focusedIndex < this._suggestions.Count)
                {
                    await this.SelectResultAsync(this._suggestions[this._focusedIndex]).ConfigureAwait(false);
                }
            }
            else if (args.Key == "Escape")
            {
                this._isOpen = false;
            }
            else
            {
                // Other keys are not handled.
            }
        }
    }

    private async Task SelectResultAsync(TItem? item)
    {
        if (this.IsMultiple)
        {
            if (!EqualityComparer<TItem>.Default.Equals(item!, default!))
            {
                var val = this.ValueSelector != null ? this.ValueSelector(item!) : (TValue)(object)item!;
                var newValues = this.Values == null ? new List<TValue>() : new List<TValue>(this.Values);
                if (!newValues.Contains(val!))
                {
                    newValues.Add(val!);
                    await this.ValuesChanged.InvokeAsync(newValues).ConfigureAwait(false);
                }
            }

            this._searchText = string.Empty;
            this._isOpen = false;
        }
        else
        {
            if (EqualityComparer<TItem>.Default.Equals(item!, default!))
            {
                await this.ValueChanged.InvokeAsync(default).ConfigureAwait(false);
                this._searchText = string.Empty;
            }
            else
            {
                var val = this.ValueSelector != null ? this.ValueSelector(item!) : (TValue)(object)item!;
                await this.ValueChanged.InvokeAsync(val).ConfigureAwait(false);
                this._searchText = this.GetItemText(item);
            }

            this._isOpen = false;
        }

        this.StateHasChanged();
    }

    private async Task RemoveValueAsync(TValue value)
    {
        if (this.Values != null)
        {
            var newValues = new List<TValue>(this.Values);
            if (newValues.Remove(value))
            {
                await this.ValuesChanged.InvokeAsync(newValues).ConfigureAwait(false);
            }
        }
    }

    private async Task ClearValueAsync()
    {
        await this.ValueChanged.InvokeAsync(default).ConfigureAwait(false);
        this._searchText = string.Empty;
        this._isOpen = true;
        this.StateHasChanged();
        await this.PerformSearchAsync().ConfigureAwait(false);
    }

    private TItem? GetItemFromValue(TValue? value)
    {
        if (EqualityComparer<TValue>.Default.Equals(value!, default!))
        {
            return default;
        }

        if (this.ItemSelector != null)
        {
            return this.ItemSelector(value!);
        }

        return (TItem)(object)value!;
    }

    private string GetItemText(TItem? item)
    {
        if (EqualityComparer<TItem>.Default.Equals(item!, default!))
        {
            return string.Empty;
        }

        return this.TextSelector != null ? this.TextSelector(item!) : item!.ToString() ?? string.Empty;
    }
}