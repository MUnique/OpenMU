// <copyright file="ItemPricePreview.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.ItemPrices;

using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Shows the prices which the server charges for the items of the edited <see cref="ItemPriceDefinition"/>.
/// It has to be used inside of the form of the price definition and considers its unsaved changes.
/// </summary>
public sealed partial class ItemPricePreview : IDisposable
{
    private GameConfiguration? _gameConfiguration;
    private IReadOnlyList<ItemDefinition> _items = [];
    private Guid _selectedItemId;
    private byte? _enteredQuantity;
    private EditContext? _subscribedContext;

    /// <summary>
    /// Gets or sets the edited price definition.
    /// </summary>
    [Parameter]
    public ItemPriceDefinition PriceDefinition { get; set; } = null!;

    /// <summary>
    /// Gets or sets the context of the form.
    /// </summary>
    [CascadingParameter]
    public EditContext EditContext { get; set; } = null!;

    /// <summary>
    /// Gets or sets the data source of the game configuration.
    /// </summary>
    [Inject]
    private IDataSource<GameConfiguration> ConfigDataSource { get; set; } = null!;

    private ItemDefinition? SelectedItem => this._items.FirstOrDefault(item => item.GetId() == this._selectedItemId) ?? this._items.FirstOrDefault();

    /// <summary>
    /// Gets the entered quantity. Until one is entered, it follows the scaling which is set in the form.
    /// </summary>
    private byte Quantity => this._enteredQuantity ?? (this.SelectedItem is { } item ? ItemPricePreviewCalculation.GetInitialQuantity(item) : (byte)1);

    /// <inheritdoc />
    public void Dispose()
    {
        if (this._subscribedContext is { } context)
        {
            context.OnFieldChanged -= this.OnFieldChanged;
        }
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (ReferenceEquals(this._subscribedContext, this.EditContext))
        {
            return;
        }

        this.Dispose();
        this._subscribedContext = this.EditContext;
        this.EditContext.OnFieldChanged += this.OnFieldChanged;

        var configuration = await this.ConfigDataSource.GetOwnerAsync().ConfigureAwait(true);
        this._gameConfiguration = configuration;
        this._items = configuration.Items
            .Where(item => ReferenceEquals(item.PriceDefinition, this.PriceDefinition))
            .OrderBy(item => item.GetName(), StringComparer.CurrentCulture)
            .ToList();
    }

    private static string Format(long? price) => price?.ToString("N0", CultureInfo.CurrentCulture) ?? "–";

    private static string GetSourceCaption(ItemPriceSource source) => source switch
    {
        ItemPriceSource.FixedPrice => Resources.PriceSourceFixed,
        ItemPriceSource.Formula => Resources.PriceSourceFormula,
        _ => Resources.PriceSourceAutomatic,
    };

    private IReadOnlyList<ItemPricePreviewRow> GetRows(ItemDefinition item)
        => this._gameConfiguration is { } gameConfiguration
            ? ItemPricePreviewCalculation.Calculate(item, this.Quantity, gameConfiguration)
            : [];

    private void OnFieldChanged(object? sender, FieldChangedEventArgs args) => this.StateHasChanged();

    private void OnItemSelected(ChangeEventArgs args)
    {
        if (Guid.TryParse(args.Value?.ToString(), out var id))
        {
            this._selectedItemId = id;
            this._enteredQuantity = null;
        }
    }

    private void OnQuantityChanged(ChangeEventArgs args)
    {
        if (this.SelectedItem is { } item && int.TryParse(args.Value?.ToString(), CultureInfo.InvariantCulture, out var quantity))
        {
            this._enteredQuantity = (byte)Math.Clamp(quantity, 1, item.Durability);
        }
    }
}
