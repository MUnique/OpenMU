// <copyright file="ItemSpecificationPicker.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.Shared.Components;

/// <summary>
/// Lets the user select an item definition by its name and configure its options.
/// </summary>
public sealed partial class ItemSpecificationPicker : ComponentBase, IDisposable
{
    private const int MinimumSearchLength = 2;

    private readonly Debouncer _debouncer = new(300);
    private string _text = string.Empty;
    private IReadOnlyList<ItemChoices>? _results;
    private ItemChoices? _choices;

    /// <summary>
    /// Gets or sets the specification of the selected item.
    /// </summary>
    [Parameter]
    public ItemSpecification? Value { get; set; }

    /// <summary>
    /// Gets or sets the callback which is invoked when the specification changes.
    /// </summary>
    [Parameter]
    public EventCallback<ItemSpecification?> ValueChanged { get; set; }

    /// <summary>
    /// Gets or sets the prefix of the identifiers of the inputs.
    /// </summary>
    [Parameter]
    public string Id { get; set; } = "new-item";

    [Inject]
    private CharacterReadOperations Characters { get; set; } = null!;

    /// <inheritdoc />
    public void Dispose() => this._debouncer.Dispose();

    private Task OnSearchAsync(string text)
    {
        this._text = text;
        return this._debouncer.DebounceAsync(() => this.InvokeAsync(this.SearchAsync));
    }

    private async Task SearchAsync()
    {
        this._results = this._text.Trim().Length < MinimumSearchLength ? null : await this.Characters.FindItemsAsync(this._text, default).ConfigureAwait(true);
        this.StateHasChanged();
    }

    private Task SelectAsync(ItemChoices item)
    {
        this._choices = item;
        this._results = null;
        this._text = item.Name;
        return this.ValueChanged.InvokeAsync(new ItemSpecification(item.Group, item.Number));
    }
}
