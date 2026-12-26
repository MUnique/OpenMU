// <copyright file="CraftingRequiredItemLink.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;

/// <summary>
/// Defines which actual items of the <see cref="Player.TemporaryStorage"/> are fulfilling a specific item requirement.
/// </summary>
public class CraftingRequiredItemLink
{
    private readonly IReadOnlyDictionary<Item, int>? _pieces;

    /// <summary>
    /// Initializes a new instance of the <see cref="CraftingRequiredItemLink"/> class.
    /// </summary>
    /// <param name="items">The items which are linked to the <see cref="ItemCraftingRequiredItem"/>.</param>
    /// <param name="requiredItem">The required item.</param>
    public CraftingRequiredItemLink(IEnumerable<Item> items, ItemCraftingRequiredItem requiredItem)
    {
        this.Items = items;
        this.ItemRequirement = requiredItem;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CraftingRequiredItemLink"/> class, whose items may be
    /// only partly linked, e.g. the share of a stack which one run of a crafting takes.
    /// </summary>
    /// <param name="items">The items which are linked to the <see cref="ItemCraftingRequiredItem"/>.</param>
    /// <param name="requiredItem">The required item.</param>
    /// <param name="pieces">The linked pieces of each item, by reference.</param>
    public CraftingRequiredItemLink(IEnumerable<Item> items, ItemCraftingRequiredItem requiredItem, IReadOnlyDictionary<Item, int> pieces)
        : this(items, requiredItem)
    {
        this._pieces = pieces;
    }

    /// <summary>
    /// Gets or sets the he items which are linked to the <see cref="ItemCraftingRequiredItem"/>.
    /// </summary>
    public IEnumerable<Item> Items { get; set; }

    /// <summary>
    /// Gets or sets the item requirement.
    /// </summary>
    public ItemCraftingRequiredItem ItemRequirement { get; set; }

    /// <summary>
    /// Gets the number of linked pieces of all <see cref="Items"/>.
    /// </summary>
    public int PieceCount => this.Items.Sum(this.GetPieces);

    /// <summary>
    /// Gets the number of pieces of an item, as the requirement of a crafting counts them: the durability of a stack, otherwise 1.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The number of pieces.</returns>
    public static int GetAllPieces(Item item) => item.IsStackable() ? (int)item.Durability : 1;

    /// <summary>
    /// Gets the number of linked pieces of the item: all of its pieces, unless only a share of it is linked.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The number of linked pieces.</returns>
    public int GetPieces(Item item) => this._pieces is { } pieces && pieces.TryGetValue(item, out var count) ? count : GetAllPieces(item);
}