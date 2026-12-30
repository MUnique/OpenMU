// <copyright file="DroppedItem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Threading;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Pathfinding;
using Nito.AsyncEx;

/// <summary>
/// An item that got dropped on the ground of a map.
/// </summary>
public sealed class DroppedItem : AsyncDisposable, ILocateable
{
    private static readonly TimeSpan TimeUntilDropIsFree = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Gets the pickup lock. Used to synchronize pickup requests from the players.
    /// </summary>
    private readonly AsyncLock _pickupLock = new();

    private readonly DateTime _dropTimestamp = DateTime.UtcNow;

    /// <summary>
    /// Indicates if the item was persistent (exists on the database) when it was dropped.
    /// If it wasn't and we clean it up, then we don't need to delete it.
    /// </summary>
    private readonly bool _wasItemPersisted;

    /// <summary>
    /// The durability of the item when it was dropped, which is the one which is saved on the database.
    /// </summary>
    private readonly double _droppedDurability;

    private readonly object _removeTimerLock = new();

    private Player? _dropper;

    private IEnumerable<object>? _owners;

    private Timer? _removeTimer;

    private bool _availableToPick = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="DroppedItem" /> class.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="position">The position where the item was dropped on the map.</param>
    /// <param name="map">The map.</param>
    /// <param name="dropper">The dropper.</param>
    public DroppedItem(Item item, Point position, GameMap map, Player dropper)
        : this(item, position, map, dropper, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DroppedItem" /> class.
    /// The remove timer starts when <see cref="GameMap.AddAsync"/> adds the item, so an item which is never added never expires.
    /// </summary>
    /// <param name="item">The item, which should be detached from any player persistence context.</param>
    /// <param name="position">The position where the item was dropped on the map.</param>
    /// <param name="map">The map.</param>
    /// <param name="dropper">The dropper.</param>
    /// <param name="owners">The owners.</param>
    /// <param name="wasItemPersisted">If set to <c>true</c>, the item was persisted before and exists on the database.</param>
    public DroppedItem(Item item, Point position, GameMap map, Player? dropper, IEnumerable<object>? owners, bool wasItemPersisted = false)
    {
        this.Item = item;
        this.Position = position;
        this.CurrentMap = map;
        this._dropper = dropper;
        this._owners = owners;
        this._wasItemPersisted = wasItemPersisted;
        this._droppedDurability = item.Durability;
    }

    /// <summary>
    /// Gets the item.
    /// </summary>
    public Item Item { get; }

    /// <inheritdoc />
    public Point Position { get; set; }

    /// <summary>
    /// Gets or sets the identifier.
    /// </summary>
    public ushort Id { get; set; }

    /// <inheritdoc/>
    public GameMap CurrentMap { get; }

    /// <summary>
    /// Gets a value indicating whether only the owners can pick up this item, during its whole lifetime on the ground.
    /// </summary>
    public bool OwnerOnly { get; init; }

    /// <summary>
    /// Gets the callback which is invoked when the item disappears from the ground without being picked up.
    /// </summary>
    public Func<DroppedItem, ValueTask>? Expired { get; init; }

    /// <summary>
    /// Gets a value indicating whether the owner-pickup priority period is still active.
    /// </summary>
    public bool IsOwnerPickupPriorityActive => DateTime.UtcNow < this._dropTimestamp.Add(TimeUntilDropIsFree);

    /// <summary>
    /// Tries to pick the item up by the specified player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>
    /// The success.
    /// StackTarget: If the success is <c>true</c>, and this is not <c>null</c>, this dropped item was stacked on an existing item of the player inventory.
    /// </returns>
    /// <remarks>
    /// Can be overwritten, for example, for quest items which dropped only for a specific player.
    /// </remarks>
    public async ValueTask<(bool Success, Item? StackTarget)> TryPickUpByAsync(Player player)
    {
        Item? stackTarget = null;
        if (!this._availableToPick)
        {
            return (false, stackTarget);
        }

        if (this.OwnerOnly && !this.IsPlayerAnOwner(player))
        {
            return (false, stackTarget);
        }

        if (this.Item.IsStackable())
        {
            stackTarget = player.Inventory?.Items.FirstOrDefault(i => i.CanCompletelyStackOn(this.Item));
        }

        if (stackTarget != null)
        {
            if (await this.TryStackOnItemAsync(player, stackTarget).ConfigureAwait(false))
            {
                return (true, stackTarget);
            }

            return (false, stackTarget);
        }

        if (this.Item.Definition!.IsBoundToCharacter && !this.IsPlayerAnOwner(player))
        {
            return (false, stackTarget);
        }

        if (!this.IsPlayerAnOwner(player)
            && DateTime.UtcNow < this._dropTimestamp.Add(TimeUntilDropIsFree))
        {
            return (false, stackTarget);
        }

        if (this.Item.IsStackable())
        {
            // The whole drop doesn't fit on any stack: fill the incomplete stack first, the rest is picked up as usual.
            await this.TryFillPartialStackAsync(player).ConfigureAwait(false);
        }

        return (await this.TryPickUpAsync(player).ConfigureAwait(false), stackTarget);
    }

    /// <summary>
    /// Determines whether the specified player is an owner of this dropped item.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c> if the player is an owner; otherwise, <c>false</c>.</returns>
    public bool IsPlayerAnOwner(Player player)
    {
        return this._owners?.Contains(player) ?? true;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{this.Id}: {this.Item} at {this.CurrentMap.Definition.Name} ({this.Position})";
    }

    /// <summary>
    /// Removes the item from the ground and deletes it, unless a player picked it up before.
    /// It's called when the item lay on the ground long enough.
    /// </summary>
    /// <returns>The task.</returns>
    internal async ValueTask ExpireAsync()
    {
        bool expired;
        using (await this._pickupLock.LockAsync().ConfigureAwait(false))
        {
            expired = this._availableToPick;
            this._availableToPick = false;
        }

        if (!expired)
        {
            // A player picked it up in the meantime, so the item belongs to the player now and must not be deleted.
            // The pickup disposes this instance on its own.
            return;
        }

        await this.DisposeAndDeleteAsync(true).ConfigureAwait(false);
        if (this.Expired is { } expiredCallback)
        {
            await expiredCallback(this).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Starts the timer which removes the item from the map after the <see cref="GameMap.ItemDropDuration"/>.
    /// Called by <see cref="GameMap.AddAsync"/>; does nothing when the timer already runs or the item is disposed.
    /// </summary>
    internal void StartRemoveTimer()
    {
        lock (this._removeTimerLock)
        {
            if (this._removeTimer is not null || this.IsDisposed || this.IsDisposing)
            {
                return;
            }

            this._removeTimer = new Timer(this.OnRemoveTimerElapsed, null, (int)this.CurrentMap.ItemDropDuration.TotalMilliseconds, Timeout.Infinite);
        }
    }

    /// <inheritdoc/>
    protected override async ValueTask DisposeAsyncCore()
    {
        Timer? timer;
        lock (this._removeTimerLock)
        {
            timer = this._removeTimer;
            this._removeTimer = null;
        }

        if (timer is not null)
        {
            await timer.DisposeAsync().ConfigureAwait(false);
        }

        // An item which was never added to the map has the id 0, which may belong to another drop.
        if (this.CurrentMap.GetDrop(this.Id) == this)
        {
            await this.CurrentMap.RemoveAsync(this).ConfigureAwait(false);
        }

        this._dropper = null;
        this._owners = null;
        await base.DisposeAsyncCore().ConfigureAwait(false);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    private async void OnRemoveTimerElapsed(object? state)
    {
        var dropper = this._dropper;
        try
        {
            await this.ExpireAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // we have to catch all errors, because it runs under a pooled thread without an additional safety net ;-)
            dropper?.Logger.LogError(ex, "Error during DroppedItem.OnRemoveTimerElapsed");
        }
    }

    private async ValueTask DisposeAndDeleteAsync(bool expired)
    {
        var player = this._dropper;
        try
        {
            await this.DisposeAsync().ConfigureAwait(false);
            if (player != null)
            {
                await this.DeleteItemAsync(player, expired).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            // A failed deletion must not fail the expiry or the pickup, so it's just logged.
            player?.Logger.LogError(ex, "Error during DroppedItem.DisposeAndDeleteAsync");
        }
    }

    private async ValueTask<bool> TryPickUpAsync(Player player)
    {
        player.Logger.LogDebug("Player {0} tries to pick up {1}", player, this);
        var slot = player.Inventory?.CheckInvSpace(this.Item);
        if (!slot.HasValue || slot < InventoryConstants.LastEquippableItemSlotIndex)
        {
            player.Logger.LogDebug("Inventory full, Player {0}, Item {1}", player, this);
            return false;
        }

        var itemWasTemporary = this.Item is TemporaryItem;
        using (await this._pickupLock.LockAsync().ConfigureAwait(false))
        {
            if (!this._availableToPick)
            {
                player.Logger.LogDebug("Picked up by another player in the mean time, Player {0}, Item {1}", player, this);
                return false;
            }

            if (!itemWasTemporary)
            {
                // We already attach it here so that the next changes are in the context.
                this.AttachTo(player);
            }

            if (!await player.Inventory!.AddItemAsync((byte)slot, this.Item).ConfigureAwait(false))
            {
                player.Logger.LogDebug("Item could not be added to the inventory, Player {0}, Item {1}", player, this);

                if (!itemWasTemporary)
                {
                    player.PersistenceContext.Detach(this.Item);
                }

                return false;
            }

            if (itemWasTemporary)
            {
                // We set the item slot in a temporary item manually, so the further logic can report to the client where the item has been added.
                // If it's temporary, it has been converted into a persistent item before it was added to the inventory. So it's different instance.
                // If it's not temporary, this step is not required because the inventory already set the ItemSlot in the same instance we're holding here.
                this.Item.ItemSlot = (byte)slot;
            }

            this._availableToPick = false;
        }

        player.Logger.LogDebug("Item '{0}' was picked up by player '{1}' and added to his inventory.", this, player);
        var dropper = this._dropper;
        await this.DisposeAsync().ConfigureAwait(false);

        if (!itemWasTemporary)
        {
            // The row of this item has no storage since it was dropped. We save right away, so it
            // doesn't stay like that until the next periodic save (or forever, if that one fails).
            player.Logger.LogInformation("Item picked up: {Player} picked up '{DroppedItem}', dropped by {Dropper}.", player, this, dropper);
            try
            {
                await player.SaveProgressAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                player.Logger.LogError(ex, "Couldn't save after {Player} picked up '{DroppedItem}'.", player, this);
            }
        }

        return true;
    }

    /// <summary>
    /// Attaches the item to the persistence context of the player who picks it up.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <remarks>
    /// A partial stack lowers the durability of the item while it lies on the ground, where no context tracks it.
    /// An attached item is unchanged for the context, so it's attached with the durability which is saved on the
    /// database, and gets its current durability afterwards. This way, the context saves it.
    /// </remarks>
    private void AttachTo(Player player)
    {
        var durability = this.Item.Durability;
        this.Item.Durability = this._droppedDurability;
        player.PersistenceContext.Attach(this.Item);
        this.Item.Durability = durability;
    }

    private async ValueTask TryFillPartialStackAsync(Player player)
    {
        var partialTarget = player.Inventory?.Items.FirstOrDefault(i => this.Item.CanPartiallyStackOn(i));
        if (partialTarget is null)
        {
            return;
        }

        using (await this._pickupLock.LockAsync().ConfigureAwait(false))
        {
            if (!this._availableToPick)
            {
                return;
            }

            var partialAmount = (byte)Math.Min(partialTarget.Definition!.Durability - partialTarget.Durability, this.Item.Durability);
            if (partialAmount <= 0)
            {
                return;
            }

            partialTarget.Durability += partialAmount;
            this.Item.Durability -= partialAmount;
        }

        player.Logger.LogInformation("Item '{0}' partially stacked on '{1}' of player '{2}', durability of the stack is now {3}.", this, partialTarget, player, partialTarget.Durability);
        await player.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(partialTarget, false)).ConfigureAwait(false);

        // Like on the other stacking paths, the stack could be complete now (e.g. a symbol of kundun stack which turns into a lost map).
        if (player.GameContext.PlugInManager.GetPlugInPoint<PlugIns.IItemStackedPlugIn>() is { } itemStackedPlugIn)
        {
            await itemStackedPlugIn.ItemStackedAsync(player, this.Item, partialTarget).ConfigureAwait(false);
        }
    }

    private async ValueTask<bool> TryStackOnItemAsync(Player player, Item stackTarget)
    {
        player.Logger.LogDebug("Player {0} tries to pick up {1}, trying to add to an existing item at slot {2}", player, this, stackTarget.ItemSlot);
        using (await this._pickupLock.LockAsync().ConfigureAwait(false))
        {
            if (!this._availableToPick)
            {
                player.Logger.LogDebug("Picked up by another player in the mean time, Player {0}, Item {1}", player, this);
                return false;
            }

            stackTarget.Durability += this.Item.Durability;
            this._availableToPick = false;
        }

        player.Logger.LogInformation("Item '{0}' got picked up by player '{1}'. Durability of available stack {2} increased to {3}", this, player, stackTarget, stackTarget.Durability);
        await this.DisposeAndDeleteAsync(false).ConfigureAwait(false);
        if (player.GameContext.PlugInManager.GetPlugInPoint<PlugIns.IItemStackedPlugIn>() is { } itemStackedPlugIn)
        {
            await itemStackedPlugIn.ItemStackedAsync(player, this.Item, stackTarget).ConfigureAwait(false);
        }

        return true;
    }

    private async ValueTask DeleteItemAsync(Player player, bool expired)
    {
        player.Logger.LogDebug("Item '{0}' which was dropped by player '{1}' is getting deleted.", this, player);
        if (!this._wasItemPersisted)
        {
            return;
        }

        try
        {
            var repositoryManager = player.GameContext.PersistenceContextProvider;

            // We could use here the persistence context of the dropper - but if it logged out and is not saving anymore, the deletion would not be saved.
            // So we use a new temporary persistence context instead.
            // We use a trade-context as it just focuses on the items. Otherwise, we would track a lot more items.
            using var context = repositoryManager.CreateNewTradeContext();
            context.Attach(this.Item);
            await context.DeleteAsync(this.Item).ConfigureAwait(false);
            await context.SaveChangesAsync().ConfigureAwait(false);
            if (expired)
            {
                player.Logger.LogInformation("Item expired: '{DroppedItem}', dropped by {Player}, wasn't picked up and got deleted.", this, player);
            }
        }
        catch (Exception e)
        {
            player.Logger.LogWarning("Exception during deleting of the item {0}: {1}\n{2}", this, e.Message, e.StackTrace);
        }

        player.GameContext.PlugInManager.GetPlugInPoint<IItemDestroyedPlugIn>()?.ItemDestroyed(this.Item);
    }
}