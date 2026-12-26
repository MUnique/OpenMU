// <copyright file="ItemSources.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Globalization;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Drops;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Page which shows where an item comes from, and what a source of items provides.
/// </summary>
public partial class ItemSources : ComponentBase
{
    /// <summary>
    /// The most matches of a search which are shown.
    /// </summary>
    private const int MaximumMatches = 30;

    private string _filter = string.Empty;
    private ItemSourceFinder? _finder;
    private IReadOnlyList<ItemDefinition> _items = [];
    private ItemDefinition? _item;
    private IReadOnlyList<(ItemSource Source, SourceItem Item)> _sources = [];
    private ItemSource? _source;
    private ItemSourceContent? _content;

    /// <summary>
    /// Gets or sets the operations.
    /// </summary>
    [Inject]
    public ItemSourceOperations Operations { get; set; } = null!;

    /// <summary>
    /// Gets or sets the selected item as group and number, e.g. <c>14-13</c>.
    /// </summary>
    [SupplyParameterFromQuery(Name = "item")]
    public string? SelectedItem { get; set; }

    /// <summary>
    /// Gets or sets the key of the selected source.
    /// </summary>
    [SupplyParameterFromQuery(Name = "source")]
    public string? SelectedSource { get; set; }

    /// <summary>
    /// Gets or sets the view; <c>source</c>, to search for sources instead of items.
    /// </summary>
    [SupplyParameterFromQuery(Name = "view")]
    public string? View { get; set; }

    private bool IsBySource => this.View == "source" || this.SelectedSource is not null;

    private IEnumerable<(string Caption, string? Details, string Link)> Matches
        => (this.IsBySource
            ? this._finder!.Sources
                .Where(source => this.IsMatching(source.Name) || this.IsMatching(source.Details))
                .OrderByDescending(source => this.IsPrefixOf(source.Name))
                .Select(source => (source.Name, (string?)$"{source.Details} – {GetCaption(source.Kind)}", SourceLink(source)))
            : this._items
                .Where(item => this.IsMatching($"{item.Name}") || this.IsMatching(item.Name.ValueInNeutralLanguage))
                .OrderByDescending(item => this.IsPrefixOf($"{item.Name}"))
                .Select(item => ($"{item.Name}", (string?)$"({item.Group}, {item.Number})", ItemLink(item))))
            .Take(MaximumMatches);

    /// <inheritdoc />
    protected override void OnParametersSet() => this.Select();

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Operations need an interactive circuit, so nothing can be loaded while the page is prerendered.
        if (firstRender)
        {
            (this._finder, this._items) = await this.Operations.CreateFinderAsync(default).ConfigureAwait(true);
            this.Select();
            this.StateHasChanged();
        }
    }

    private static string ItemLink(ItemDefinition item) => string.Create(CultureInfo.InvariantCulture, $"item-sources?item={item.Group}-{item.Number}");

    private static string SourceLink(ItemSource source) => $"item-sources?source={Uri.EscapeDataString(source.Key)}";

    private static string EditLink(Type type, Guid id) => $"edit-config/{type.FullName}/{id}";

    private static string EditLink(ItemSource source) => source.Kind == ItemSourceKind.CashShop ? "cash-shop-catalog" : EditLink(source.TargetType, source.TargetId);

    private static bool HasChances(ItemSourceKind kind) => kind is ItemSourceKind.Monster or ItemSourceKind.Box or ItemSourceKind.MiniGame;

    private static string GetCaption(ItemSourceKind kind) => kind switch
    {
        ItemSourceKind.Monster => Resources.Monster,
        ItemSourceKind.Box => Resources.ItemBox,
        ItemSourceKind.Merchant => Resources.Merchant,
        ItemSourceKind.CashShop => Resources.CashShopSource,
        ItemSourceKind.Crafting => Resources.CraftingResult,
        ItemSourceKind.CraftingIngredient => Resources.CraftingIngredient,
        ItemSourceKind.AncientSet => Resources.AncientSet,
        ItemSourceKind.Quest => Resources.QuestReward,
        ItemSourceKind.MiniGame => Resources.MiniGameReward,
        _ => kind.ToString(),
    };

    private bool IsMatching(string? text)
        => text is not null && CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, this._filter.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private bool IsPrefixOf(string text)
        => CultureInfo.CurrentCulture.CompareInfo.IsPrefix(text, this._filter.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    private void Select()
    {
        if (this._finder is not { } finder)
        {
            return;
        }

        this._item = this.SelectedItem is { } selected
            ? this._items.FirstOrDefault(item => string.Create(CultureInfo.InvariantCulture, $"{item.Group}-{item.Number}") == selected)
            : null;
        this._sources = this._item is null ? [] : finder.FindSources(this._item);
        this._source = this.SelectedSource is null ? null : finder.Sources.FirstOrDefault(source => source.Key == this.SelectedSource);
        this._content = this._source is null ? null : finder.GetContent(this._source.Key);
    }
}
