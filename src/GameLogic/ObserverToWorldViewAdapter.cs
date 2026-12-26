// <copyright file="ObserverToWorldViewAdapter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Diagnostics;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views.World;
using Nito.AsyncEx;

/// <summary>
/// Adapts the incoming calls from the <see cref="IBucketMapObserver"/> to the available view plugins.
/// </summary>
public sealed class ObserverToWorldViewAdapter : AsyncDisposable, IBucketMapObserver
{
    private readonly AsyncReaderWriterLock _observingLock = new();
    private readonly ISet<IObservable> _observingObjects = new HashSet<IObservable>();
    private readonly IWorldObserver _adaptee;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObserverToWorldViewAdapter" /> class.
    /// </summary>
    /// <param name="adaptee">The adaptee.</param>
    /// <param name="infoRange">The information range.</param>
    public ObserverToWorldViewAdapter(IWorldObserver adaptee, int infoRange)
    {
        this._adaptee = adaptee;
        this.InfoRange = infoRange;
    }

    /// <inheritdoc/>
    public int InfoRange { get; }

    /// <inheritdoc/>
    public IList<Bucket<ILocateable>> ObservingBuckets { get; } = new List<Bucket<ILocateable>>();

    /// <inheritdoc/>
    public async ValueTask LocateableAddedAsync(ILocateable item)
    {
        if (this.IsDisposed || this.IsDisposing)
        {
            return;
        }

        if (item is IHasBucketInformation { OldBucket: { } oldBucket } && this.IsObservingBucket(oldBucket))
        {
            // we already observe the bucket where the object came from
            return;
        }

        // An object which arrives by teleport is still flagged as teleporting here. It has to be observed nevertheless,
        // otherwise it would stay invisible for this observer. The view is updated by the following
        // IObjectMovedPlugIn call with MoveType.Teleport, which is only sent to the observers of the object.
        var arrivesByTeleport = item is IAttackable { IsAlive: true, IsTeleporting: true };
        if (!item.IsActive() && !arrivesByTeleport)
        {
            return;
        }

        using (await this._observingLock.WriterLockAsync().ConfigureAwait(false))
        {
            if (arrivesByTeleport)
            {
                // shown by the teleport itself, see above.
            }
            else if (item is Player { IsInvisible: false } player)
            {
                await this._adaptee.InvokeViewPlugInAsync<INewPlayersInScopePlugIn>(p => p.NewPlayersInScopeAsync(player.GetAsEnumerable())).ConfigureAwait(false);
            }
            else if (item is NonPlayerCharacter { IsInvisible: false } npc)
            {
                await this._adaptee.InvokeViewPlugInAsync<INewNpcsInScopePlugIn>(p => p.NewNpcsInScopeAsync(npc.GetAsEnumerable())).ConfigureAwait(false);
            }
            else if (item is DroppedItem droppedItem)
            {
                await this._adaptee.InvokeViewPlugInAsync<IShowDroppedItemsPlugIn>(p => p.ShowDroppedItemsAsync(droppedItem.GetAsEnumerable(), true)).ConfigureAwait(false);
            }
            else if (item is DroppedMoney droppedMoney)
            {
                await this._adaptee.InvokeViewPlugInAsync<IShowMoneyDropPlugIn>(p => p.ShowMoneyAsync(droppedMoney.Id, true, this.GetVisibleAmount(droppedMoney), droppedMoney.Position)).ConfigureAwait(false);
            }
            else
            {
                // no action required.
            }

            if (item is IObservable observable and not Player { IsInvisible: true })
            {
                if (!this._observingObjects.Contains(observable))
                {
                    this._observingObjects.Add(observable);
                }

                await observable.AddObserverAsync(this._adaptee).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask LocateableRemovedAsync(ILocateable item)
    {
        if (this.IsDisposed || this.IsDisposing)
        {
            return;
        }

        if (Equals(item, this._adaptee))
        {
            return; // we are always observing ourselves
        }

        var hasBucketInfo = item as IHasBucketInformation;
        if (hasBucketInfo?.NewBucket != null && this.IsObservingBucket(hasBucketInfo.NewBucket))
        {
            // CurrentBucket contains the new bucket if the object is moving. So in this case we still observe the new bucket and don't need to remove the object from observation.
            return;
        }

        using (await this._observingLock.WriterLockAsync().ConfigureAwait(false))
        {
            if (item is IObservable observable)
            {
                this._observingObjects.Remove(observable);

                await observable.RemoveObserverAsync(this._adaptee).ConfigureAwait(false);
            }

            if (item is DroppedItem || item is DroppedMoney)
            {
                await this._adaptee.InvokeViewPlugInAsync<IDroppedItemsDisappearedPlugIn>(p => p.DroppedItemsDisappearedAsync(item.GetAsEnumerable().Select(i => i.Id))).ConfigureAwait(false);
            }
            else
            {
                if (item.IsActive())
                {
                    await this._adaptee.InvokeViewPlugInAsync<IObjectsOutOfScopePlugIn>(p => p.ObjectsOutOfScopeAsync(item.GetAsEnumerable())).ConfigureAwait(false);
                }
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask LocateablesOutOfScopeAsync(IEnumerable<ILocateable> oldObjects)
    {
        if (this.IsDisposed || this.IsDisposing)
        {
            return;
        }

        IEnumerable<ILocateable> oldItems;
        using (await this._observingLock.WriterLockAsync().ConfigureAwait(false))
        {
            oldItems = oldObjects.Where(this.ObjectWillBeOutOfScope).ToList();
            oldItems
                .OfType<IObservable>()
                .ForEach(item => this._observingObjects.Remove(item));

            await oldItems
                .OfType<IObservable>()
                .ForEachAsync(item => item.RemoveObserverAsync(this._adaptee))
                .ConfigureAwait(false);

            if (this._adaptee is IHasBucketInformation { NewBucket: null })
            {
                // adaptee (player) left the map or disconnected; it's not required to update the view
            }
            else
            {
                var droppedItems = oldItems.Where(item => item is DroppedItem || item is DroppedMoney);
                var nonItems = oldItems.Except(droppedItems).WhereActive();
                if (nonItems.Any())
                {
                    await this._adaptee.InvokeViewPlugInAsync<IObjectsOutOfScopePlugIn>(p => p.ObjectsOutOfScopeAsync(nonItems)).ConfigureAwait(false);
                }

                if (droppedItems.Any())
                {
                    await this._adaptee.InvokeViewPlugInAsync<IDroppedItemsDisappearedPlugIn>(p => p.DroppedItemsDisappearedAsync(droppedItems.Select(item => item.Id))).ConfigureAwait(false);
                }
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask NewLocateablesInScopeAsync(IEnumerable<ILocateable> newObjects)
    {
        if (this.IsDisposed || this.IsDisposing)
        {
            return;
        }

        IEnumerable<IObservable> newItems;
        using (await this._observingLock.WriterLockAsync().ConfigureAwait(false))
        {
            newItems = newObjects.OfType<IObservable>().Where(item => !this._observingObjects.Contains(item)).ToList();
            newItems.ForEach(item => this._observingObjects.Add(item));
        }

        var players = newItems.OfType<Player>().WhereActive().WhereNotInvisible();
        if (players.Any())
        {
            await this._adaptee.InvokeViewPlugInAsync<INewPlayersInScopePlugIn>(p => p.NewPlayersInScopeAsync(players, false)).ConfigureAwait(false);
        }

        var npcs = newItems.OfType<NonPlayerCharacter>().WhereActive().Where(npc => !npc.IsInvisible);

        if (npcs.Any())
        {
            await this._adaptee.InvokeViewPlugInAsync<INewNpcsInScopePlugIn>(p => p.NewNpcsInScopeAsync(npcs, false)).ConfigureAwait(false);
        }

        var droppedItems = newObjects.OfType<DroppedItem>();
        if (droppedItems.Any())
        {
            await this._adaptee.InvokeViewPlugInAsync<IShowDroppedItemsPlugIn>(p => p.ShowDroppedItemsAsync(droppedItems, false)).ConfigureAwait(false);
        }

        var droppedMoney = newObjects.OfType<DroppedMoney>();
        foreach (var money in droppedMoney)
        {
            await this._adaptee.InvokeViewPlugInAsync<IShowMoneyDropPlugIn>(p => p.ShowMoneyAsync(money.Id, false, this.GetVisibleAmount(money), money.Position)).ConfigureAwait(false);
        }

        await newItems.ForEachAsync(item => item.AddObserverAsync(this._adaptee)).ConfigureAwait(false);
    }

    /// <summary>
    /// Clears the observing object list.
    /// </summary>
    internal async ValueTask ClearObservingObjectsListAsync()
    {
        using (await this._observingLock.WriterLockAsync().ConfigureAwait(false))
        {
            this._observingObjects.Clear();
        }
    }

    /// <inheritdoc/>
    protected override async ValueTask DisposeAsyncCore()
    {
        lock (this.ObservingBuckets)
        {
            if (this.ObservingBuckets.Count > 0)
            {
                Debug.Fail($"ObservingBuckets not empty when this instance is disposed. Count: {this.ObservingBuckets.Count}. Maybe observer wasn't correctly removed from the game map.");
                this.ObservingBuckets.Clear();
            }
        }

        if (this._observingObjects.Count > 0)
        {
            await this.ClearObservingObjectsListAsync().ConfigureAwait(false);
        }

        await base.DisposeAsyncCore().ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the bucket is currently observed. Synchronized with the updates of <see cref="ObservingBuckets"/>,
    /// which is a plain list that's modified by the movement of this observer (potentially from other threads).
    /// </summary>
    private bool IsObservingBucket(Bucket<ILocateable> bucket)
    {
        lock (this.ObservingBuckets)
        {
            return this.ObservingBuckets.Contains(bucket);
        }
    }

    /// <summary>
    /// Gets the amount to show for the dropped money. It depends on the observer, because every player has its own money rate.
    /// </summary>
    private uint GetVisibleAmount(DroppedMoney money)
    {
        return this._adaptee is Player player
            ? MoneyDistribution.GetVisibleAmount(player, money.Amount)
            : money.Amount;
    }

    private bool ObjectWillBeOutOfScope(ILocateable locateable)
    {
        var myBucketInformations = this._adaptee as IHasBucketInformation;
        if (myBucketInformations is null)
        {
            return true;
        }

        if (myBucketInformations.NewBucket is null)
        {
            // I'll leave, so will be out of scope
            return true;
        }

        if (locateable is IHasBucketInformation locateableBucketInformations)
        {
            if (locateableBucketInformations.NewBucket is null)
            {
                // It's leaving the map, so will be out of scope
                return true;
            }

            // If we observe the target bucket of the observable, it will be in our range
            return !this.IsObservingBucket(locateableBucketInformations.NewBucket);
        }

        // We have to assume that this observable will be
        // out of scope since it can't tell us where it goes.
        // That's okay, because otherwise, we wouldn't get here.
        return true;
    }
}