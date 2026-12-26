// <copyright file="ItemNameSnapshot.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.GlobalSearch;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Keeps a copy of the saved item names. The loaded configuration can't be searched directly, because administrators
/// edit it at the same time: it may contain unsaved names, and its list may change while it's read.
/// </summary>
/// <param name="time">The time provider.</param>
public sealed class ItemNameSnapshot(TimeProvider time)
{
    /// <summary>It's searched with nearly every key which somebody presses, so it isn't copied each time.</summary>
    private static readonly TimeSpan MaximumAge = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Unsaved changes require to load a copy of the configuration, so the names are kept longer then.
    /// </summary>
    private static readonly TimeSpan MaximumAgeDuringChanges = TimeSpan.FromMinutes(1);

    private readonly Lock _lock = new();

    private Snapshot? _last;

    /// <summary>It changes when the names are cleared, so that names which are just loaded aren't kept.</summary>
    private int _generation;

    /// <summary>Forgets the names, e.g. because the database was initialized again.</summary>
    public void Clear()
    {
        lock (this._lock)
        {
            this._generation++;
            this._last = null;
        }
    }

    /// <summary>Gets the names.</summary>
    /// <param name="persistence">The persistence provider.</param>
    /// <param name="configurations">The data source of the configuration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names of all items.</returns>
    internal async ValueTask<IReadOnlyList<ItemNames>> GetAsync(IPersistenceContextProvider persistence, IDataSource<GameConfiguration> configurations, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Snapshot? last;
            int generation;
            lock (this._lock)
            {
                last = this._last;
                generation = this._generation;
            }

            if (last is not null && time.GetUtcNow() - last.CreatedAt is var age
                && (age < MaximumAge || (age < MaximumAgeDuringChanges && (await configurations.GetContextAsync(cancellationToken).ConfigureAwait(false))?.HasChanges is true)))
            {
                return last.Items;
            }

            using var read = new ConfigurationReadScope();
            await read.LoadAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
            try
            {
                var items = read.Configuration.Items.Select(item => new ItemNames(item.GetId(), item.Group, item.Number, item.Name)).ToList();
                if (!read.LoadedConfigurationChanged && this.TryKeep(items, generation))
                {
                    return items;
                }
            }
            catch (InvalidOperationException) when (read.LoadedConfigurationChanged)
            {
                // Somebody added or removed an item in the meantime.
            }
        }
    }

    private bool TryKeep(IReadOnlyList<ItemNames> items, int generation)
    {
        lock (this._lock)
        {
            if (generation != this._generation)
            {
                return false;
            }

            this._last = new Snapshot(items, time.GetUtcNow());
            return true;
        }
    }

    /// <summary>The names of an item.</summary>
    /// <param name="Id">The identifier of the definition.</param>
    /// <param name="Group">The group.</param>
    /// <param name="Number">The number.</param>
    /// <param name="Name">The name in all languages.</param>
    internal sealed record ItemNames(Guid Id, byte Group, short Number, LocalizedString Name);

    private sealed record Snapshot(IReadOnlyList<ItemNames> Items, DateTimeOffset CreatedAt);
}
