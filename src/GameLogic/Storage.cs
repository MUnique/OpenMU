// <copyright file="Storage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// This class wraps the access to the IItemStorage of an character.
/// </summary>
public class Storage : IStorage
{
    private readonly bool[,] _usedSlots;

    private readonly int _rows;
    private readonly int _slotOffset;

    private readonly int _boxOffset;

    /// <summary>
    /// Initializes a new instance of the <see cref="Storage"/> class.
    /// </summary>
    /// <param name="numberOfSlots">The number of slots.</param>
    /// <param name="itemStorage">The item storage.</param>
    public Storage(int numberOfSlots, ItemStorage itemStorage)
        : this(numberOfSlots, 0, 0, itemStorage)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Storage" /> class.
    /// </summary>
    /// <param name="numberOfSlots">The number of slots.</param>
    /// <param name="boxOffset">The box offset, which is the first index where the 2-dimensional box starts.</param>
    /// <param name="slotOffset">The slot offset, which means at which <see cref="Item.ItemSlot" /> this instance starts.</param>
    /// <param name="itemStorage">The item storage.</param>
    /// <param name="putAsideItemWithoutPlace">
    /// Is called for each item which finds no free place, e.g. because the size of its definition grew.
    /// When it returns <c>true</c>, it took the item, and the item is removed from the <paramref name="itemStorage"/>
    /// afterwards, so it isn't lost when the function throws. When it returns <c>false</c>, the item stays in the
    /// <paramref name="itemStorage"/>, but not in this storage; then the caller must place or remove it,
    /// otherwise another item may be placed over it and both are saved at the same place.
    /// When it's <c>null</c>, such an item throws an <see cref="ArgumentException"/>.
    /// </param>
    public Storage(int numberOfSlots, int boxOffset, int slotOffset, ItemStorage itemStorage, Func<Item, bool>? putAsideItemWithoutPlace = null)
    {
        this.ItemArray = new Item?[numberOfSlots];
        this._rows = (numberOfSlots - boxOffset) / InventoryConstants.RowSize;
        this._usedSlots = new bool[this._rows, InventoryConstants.RowSize];
        this.ItemStorage = itemStorage;
        this._slotOffset = slotOffset;
        this._boxOffset = boxOffset;

        var lastSlot = numberOfSlots + slotOffset - 1;
        List<Item>? unfittingItems = null;
        this.ItemStorage.Items
            .Where(item => item.ItemSlot <= lastSlot && item.ItemSlot >= slotOffset)
            .Where(item => item.Definition is not null)
            .ForEach(item =>
            {
                if (!this.AddItemInternal((byte)(item.ItemSlot - slotOffset), item))
                {
                    (unfittingItems ??= new()).Add(item);
                }
            });

        if (unfittingItems is null)
        {
            return;
        }

        // we first try to add them.
        for (var index = unfittingItems.Count - 1; index >= 0; index--)
        {
            var item = unfittingItems[index];
            var freeSlot = this.CheckInvSpace(item);

            if (freeSlot is not null && this.ContainsSlot(freeSlot.Value)
                && this.AddItemInternal((byte)(freeSlot.Value - this._slotOffset), item))
            {
                // The item already belongs to the backing collection. Removing a duplicate
                // after adding it again would clear its persistent storage ownership.
                item.ItemSlot = freeSlot.Value;
                unfittingItems.RemoveAt(index);
            }
        }

        if (unfittingItems.Count == 0)
        {
            return;
        }

        if (putAsideItemWithoutPlace is null)
        {
            throw new ArgumentException($"Some items do not fit into the storage: {string.Join(';', unfittingItems)}");
        }

        foreach (var item in unfittingItems)
        {
            if (putAsideItemWithoutPlace(item))
            {
                this.ItemStorage.Items.Remove(item);
            }
        }
    }

    /// <inheritdoc/>
    public ItemStorage ItemStorage { get; }

    /// <inheritdoc/>
    public IEnumerable<Item> Items
    {
        get { return this.ItemArray.Where(i => i is not null).Select(item => item!).Concat(this.Extensions.SelectMany(ext => ext.Items)); }
    }

    /// <inheritdoc/>
    public IEnumerable<byte> FreeSlots
    {
        get
        {
            for (int row = 0; row < this._rows; row++)
            {
                for (int column = 0; column < InventoryConstants.RowSize; column++)
                {
                    if (!this._usedSlots[row, column])
                    {
                        yield return this.GetSlot(column, row);
                    }
                }
            }

            foreach (var extensionSlot in this.Extensions.SelectMany(e => e.FreeSlots))
            {
                yield return extensionSlot;
            }
        }
    }

    /// <inheritdoc/>
    public IEnumerable<IStorage> Extensions { get; protected set; } = [];

    /// <summary>
    /// Gets the item array with the <see cref="Item.ItemSlot"/> minus <see cref="_slotOffset"/> as index.
    /// </summary>
    protected Item?[] ItemArray { get; }

    /// <inheritdoc/>
    public virtual async ValueTask<bool> AddItemAsync(byte slot, Item item)
    {
        if (this.ContainsSlot(slot))
        {
            return this.AddItem(slot, item);
        }

        if (this.Extensions.FirstOrDefault(ext => ext.ContainsSlot(slot)) is { } extension)
        {
            return await extension.AddItemAsync(slot, item).ConfigureAwait(false);
        }

        return false;
    }

    /// <inheritdoc/>
    public virtual async ValueTask<bool> AddItemAsync(Item item)
    {
        var freeSlot = this.CheckInvSpace(item);
        if (freeSlot is null)
        {
            return false;
        }

        if (this.ContainsSlot((byte)freeSlot))
        {
            return this.AddItem((byte)freeSlot, item);
        }

        foreach (var extension in this.Extensions)
        {
            if (await extension.AddItemAsync(item).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public bool TryAddMoney(int value)
    {
        if (this.ItemStorage.Money + value < 0)
        {
            return false;
        }

        this.ItemStorage.Money = this.ItemStorage.Money + value;
        return true;
    }

    /// <inheritdoc/>
    public bool TryRemoveMoney(int value)
    {
        if (this.ItemStorage.Money - value < 0)
        {
            return false;
        }

        this.ItemStorage.Money = this.ItemStorage.Money - value;
        return true;
    }

    /// <inheritdoc/>
    public bool FitsAfterRemoval(ItemDefinition definition, ICollection<Item> removedItems)
    {
        return this.CanAddItems([new TemporaryItem { Definition = definition }], removedItems);
    }

    /// <inheritdoc/>
    public byte? CheckInvSpace(Item item)
    {
        item.ThrowNotInitializedProperty(item.Definition is null, nameof(item.Definition));

        // Find free Space in the Inventory and return the slot where the Item can be placed
        if (FindPlace(this._usedSlots, item.Definition.Width, item.Definition.Height) is { } place)
        {
            return (byte)((place.Row * InventoryConstants.RowSize) + place.Column + this._boxOffset + this._slotOffset);
        }

        foreach (var extension in this.Extensions)
        {
            if (extension.CheckInvSpace(item) is { } slot)
            {
                return slot;
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public bool CanAddItems(IEnumerable<Item> items, ICollection<Item>? removedItems = null)
    {
        return this.TakeWhatFits(items.ToList(), removedItems ?? []).Count == 0;
    }

    /// <inheritdoc/>
    public async ValueTask<bool> TryTakeAllAsync(IStorage anotherStorage)
    {
        var result = false;

        var itemsWithSlots = anotherStorage.Items.Select(item => (item.ItemSlot, Item: item)).ToList();
        var removedItems = new List<(byte ItemSlot, Item Item)>(itemsWithSlots.Count);
        var addedItems = new List<Item>(itemsWithSlots.Count);
        try
        {
            foreach (var item in itemsWithSlots)
            {
                await anotherStorage.RemoveItemAsync(item.Item).ConfigureAwait(false);
                removedItems.Add(item);
                if (!await this.AddItemAsync(item.Item).ConfigureAwait(false))
                {
                    return false;
                }

                addedItems.Add(item.Item);
            }

            result = true;
        }
        finally
        {
            if (!result)
            {
                // Only the items which were added are removed again. An item which wasn't added still has
                // the slot of the other storage, so removing it here would clear another item of this storage.
                foreach (var item in addedItems)
                {
                    await this.RemoveItemAsync(item).ConfigureAwait(false);
                }

                foreach (var item in removedItems)
                {
                    await anotherStorage.AddItemAsync(item.ItemSlot, item.Item).ConfigureAwait(false);
                }
            }
        }

        return result;
    }

    /// <inheritdoc/>
    public Item? GetItem(byte inventorySlot)
    {
        if (this.ContainsSlot(inventorySlot))
        {
            var index = inventorySlot - this._slotOffset;
            if (index < this.ItemArray.Length)
            {
                return this.ItemArray[index];
            }
        }

        var extension = this.Extensions.FirstOrDefault(ext => ext.ContainsSlot(inventorySlot));
        return extension?.GetItem(inventorySlot);
    }

    /// <inheritdoc />
    public IEnumerable<Item> FindItemsByDefinition(ItemDefinition definition)
    {
        var primaryMatches = this.ItemArray
            .Where(i => i != null && i.Definition == definition)
            .Select(i => i!);

        var extensionMatches = this.Extensions?
            .SelectMany(extension => extension.FindItemsByDefinition(definition))
            ?? Enumerable.Empty<Item>();

        return primaryMatches.Concat(extensionMatches);
    }

    /// <inheritdoc/>
    public virtual async ValueTask RemoveItemAsync(Item item)
    {
        if (this.ContainsSlot(item.ItemSlot))
        {
            var slot = item.ItemSlot - this._slotOffset;
            this.ItemArray[slot] = null;
            if (slot >= this._boxOffset)
            {
                var columnIndex = this.GetColumnIndex(slot);
                var rowIndex = this.GetRowIndex(slot);
                SetUsedSlots(this._usedSlots, item, columnIndex, rowIndex, false);
            }

            this.ItemStorage.Items.Remove(item);
        }
        else if (this.Extensions.FirstOrDefault(ext => ext.ContainsSlot(item.ItemSlot)) is { } extension)
        {
            await extension.RemoveItemAsync(item).ConfigureAwait(false);
        }
        else
        {
            // ignore it.
        }
    }

    /// <inheritdoc/>
    public virtual void Clear()
    {
        this.ItemStorage.Items.Clear();
        this.ItemArray.ClearToDefaults();
        this._usedSlots.ClearToDefaults();

        foreach (var extension in this.Extensions)
        {
            extension.Clear();
        }
    }

    /// <summary>
    /// Determines whether the slot belongs to this storage, or not.
    /// Extensions are not considered here.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <returns>
    ///   <c>true</c> if the slot belongs to this storage; otherwise, <c>false</c>.
    /// </returns>
    public bool ContainsSlot(byte slot)
    {
        if (slot < this._slotOffset)
        {
            return false;
        }

        if (slot >= this._slotOffset + this.ItemArray.Length)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Puts an item, which found no free place when this storage or one of its extensions was loaded,
    /// into the first free place of this storage or its extensions.
    /// </summary>
    /// <param name="item">The item, which still belongs to the item storage.</param>
    /// <returns><c>True</c>, if the item found a place; Otherwise, <c>false</c>.</returns>
    protected bool TryAddItemWithoutPlace(Item item)
    {
        if (this.CheckInvSpace(item) is not { } freeSlot)
        {
            return false;
        }

        var storage = this.ContainsSlot(freeSlot)
            ? this
            : this.Extensions.OfType<Storage>().FirstOrDefault(extension => extension.ContainsSlot(freeSlot));
        if (storage?.AddItemInternal((byte)(freeSlot - storage._slotOffset), item) is not true)
        {
            return false;
        }

        item.ItemSlot = freeSlot;
        return true;
    }

    /// <summary>
    /// Adds the item to the internal data structures.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="item">The item.</param>
    /// <returns><c>True</c>, if successful; Otherwise, <c>false</c>.</returns>
    protected bool AddItemInternal(byte slot, Item item)
    {
        item.ThrowNotInitializedProperty(item.Definition is null, nameof(item.Definition));

        if (this.ItemArray[slot] != null)
        {
            return false;
        }

        if (slot < this._boxOffset)
        {
            if (this.ItemArray[slot] is null)
            {
                this.ItemArray[slot] = item;
                return true;
            }

            return false;
        }

        var columnIndex = this.GetColumnIndex(slot);
        var rowIndex = this.GetRowIndex(slot);
        var itemDef = item.Definition;
        if (!FitsInside(this._usedSlots, (byte)rowIndex, (byte)columnIndex, itemDef.Width, itemDef.Height))
        {
            return false;
        }

        this.ItemArray[slot] = item;
        SetUsedSlots(this._usedSlots, item, columnIndex, rowIndex, true);
        return true;
    }

    private static void SetUsedSlots(bool[,] usedSlots, Item item, int columnIndex, int rowIndex, bool used)
    {
        for (int r = rowIndex; r < rowIndex + item.Definition!.Height; r++)
        {
            for (int c = columnIndex; c < columnIndex + item.Definition.Width; c++)
            {
                if (r < usedSlots.GetLength(0) && c < usedSlots.GetLength(1))
                {
                    usedSlots[r, c] = used;
                }
            }
        }
    }

    /// <summary>
    /// Finds the first place, row by row, where an item of the specified size fits into the used slots.
    /// </summary>
    private static (byte Row, byte Column)? FindPlace(bool[,] usedSlots, byte width, byte height)
    {
        for (byte row = 0; row < usedSlots.GetLength(0); row++)
        {
            for (byte column = 0; column < usedSlots.GetLength(1); column++)
            {
                if (FitsInside(usedSlots, row, column, width, height))
                {
                    return (row, column);
                }
            }
        }

        return null;
    }

    private static bool FitsInside(bool[,] usedSlots, byte row, byte column, byte x, byte y)
    {
        int rowCount = usedSlots.GetLength(0);
        int columnCount = usedSlots.GetLength(1);
        if ((rowCount >= row + y) && (columnCount >= column + x))
        {
            for (byte currentRow = row; currentRow < row + y; currentRow++)
            {
                for (byte currentColumn = column; currentColumn < column + x; currentColumn++)
                {
                    if (usedSlots[currentRow, currentColumn])
                    {
                        return false;
                    }
                }
            }
        }
        else
        {
            return false;
        }

        return true;
    }

    private bool AddItem(byte slot, Item item)
    {
        var result = this.AddItemInternal((byte)(slot - this._slotOffset), item);
        if (result)
        {
            this.ItemStorage.Items.Add(item);
            item.ItemSlot = slot;
        }

        return result;
    }

    /// <summary>
    /// Places the items, in their order, where <see cref="CheckInvSpace"/> would find a place for them, without changing
    /// the storage: an item which fits into this storage takes its place here, the others go to the extensions. The
    /// cells of the removed items which this storage holds count as free. An item without definition finds no place.
    /// </summary>
    /// <remarks>
    /// An extension which isn't a <see cref="Storage"/> takes all the remaining items or none of them, so items may be
    /// refused which would fit into it partly, but no item is accepted which finds no place.
    /// </remarks>
    /// <param name="items">The items.</param>
    /// <param name="removedItems">The removed items.</param>
    /// <returns>The items which find no place.</returns>
    private List<Item> TakeWhatFits(List<Item> items, ICollection<Item> removedItems)
    {
        var usedSlots = (bool[,])this._usedSlots.Clone();
        for (var slot = this._boxOffset; slot < this.ItemArray.Length; slot++)
        {
            if (this.ItemArray[slot] is { } item && removedItems.Contains(item))
            {
                SetUsedSlots(usedSlots, item, this.GetColumnIndex(slot), this.GetRowIndex(slot), false);
            }
        }

        var leftovers = new List<Item>();
        foreach (var item in items)
        {
            if (item.Definition is { } definition && FindPlace(usedSlots, definition.Width, definition.Height) is { } place)
            {
                SetUsedSlots(usedSlots, item, place.Column, place.Row, true);
            }
            else
            {
                leftovers.Add(item);
            }
        }

        foreach (var extension in this.Extensions)
        {
            if (leftovers.Count == 0)
            {
                break;
            }

            // Of another storage, e.g. of a plug-in, it's only known whether it takes all the items or not. When it
            // doesn't, it's assumed to take none of them, so the next extensions must take all of them.
            leftovers = extension switch
            {
                Storage storage => storage.TakeWhatFits(leftovers, removedItems),
                _ when extension.CanAddItems(leftovers, removedItems) => [],
                _ => leftovers,
            };
        }

        return leftovers;
    }

    private byte GetSlot(int column, int row)
    {
        byte result = (byte)(this._slotOffset + this._boxOffset + column + (row * InventoryConstants.RowSize));
        return result;
    }

    private int GetColumnIndex(int slot)
    {
        return (slot - this._boxOffset) % InventoryConstants.RowSize;
    }

    private int GetRowIndex(int slot)
    {
        return (slot - this._boxOffset) / InventoryConstants.RowSize;
    }
}
