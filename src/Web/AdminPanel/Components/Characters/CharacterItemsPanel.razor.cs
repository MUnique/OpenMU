// <copyright file="CharacterItemsPanel.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components.Characters;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// Changes the items of a character and adds new ones.
/// </summary>
public partial class CharacterItemsPanel : CharacterPanel
{
    private readonly List<ItemRequest> _requests = [];
    private CharacterDetails? _shownCharacter;
    private string _filter = string.Empty;
    private string _eventFilter = string.Empty;
    private IReadOnlyList<(string Name, ItemSpecification Item)> _eventItems = [];
    private CharacterItem? _edited;
    private ItemChoices? _choices;
    private ItemSpecification? _specification;
    private ItemSpecification? _newItem;

    [Inject]
    private CharacterReadOperations Characters { get; set; } = null!;

    [Inject]
    private CharacterItemOperations ItemOperations { get; set; } = null!;

    private IEnumerable<CharacterItem> Items
        => this.Character.Items.Where(item => item.Description.ToString().Contains(this._filter.Trim(), StringComparison.CurrentCultureIgnoreCase));

    private IEnumerable<(string Name, ItemSpecification Item)> EventItems
        => this._eventItems.Where(item => item.Name.Contains(this._eventFilter.Trim(), StringComparison.CurrentCultureIgnoreCase));

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (this._shownCharacter != this.Character)
        {
            this._shownCharacter = this.Character;
            this._edited = null;
        }
    }

    private async Task EditAsync(CharacterItem item)
    {
        this._choices = await this.Characters.GetItemChoicesAsync(item.Specification.Group, item.Specification.Number, default).ConfigureAwait(true);
        this._specification = item.Specification;
        this._edited = item;
    }

    private Task SaveAsync()
    {
        var (item, specification) = (this._edited!, this._specification!);
        return this.RunAsync(item.Description.Name, (apply, token) => this.ItemOperations.UpdateItemAsync(this.Character.Name, item.ItemId, specification, apply, token, default));
    }

    private async Task LoadEventItemsAsync()
    {
        if (this._eventItems.Count == 0)
        {
            this._eventItems = await this.Characters.GetEventItemsAsync(default).ConfigureAwait(true);
        }
    }

    private async Task AddNewItemAsync()
    {
        if (this._newItem is { } item && await this.Characters.DescribeAsync(item, default).ConfigureAwait(true) is { } description)
        {
            this.AddRequest(description.ToString(), item);
        }
    }

    private void AddRequest(string name, ItemSpecification item) => this._requests.Add(new ItemRequest(name, item));

    private void AddAllEventItems()
    {
        foreach (var (name, item) in this.EventItems)
        {
            this.AddRequest(name, item);
        }
    }

    private async Task AddItemsAsync(bool toVault)
    {
        var requests = this._requests.Select(request => new CharacterItemRequest(request.Item, request.Count)).ToList();
        if (await this.RunAsync(Resources.AddItems, (apply, token) => this.ItemOperations.AddItemsAsync(this.Character.Name, requests, toVault, apply, token, default)).ConfigureAwait(true))
        {
            this._requests.Clear();
        }
    }

    /// <summary>
    /// An item which should be added.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="item">The specification.</param>
    private sealed class ItemRequest(string name, ItemSpecification item)
    {
        /// <summary>
        /// Gets the name.
        /// </summary>
        public string Name { get; } = name;

        /// <summary>
        /// Gets the specification.
        /// </summary>
        public ItemSpecification Item { get; } = item;

        /// <summary>
        /// Gets or sets the number of pieces.
        /// </summary>
        public int Count { get; set; } = 1;
    }
}
