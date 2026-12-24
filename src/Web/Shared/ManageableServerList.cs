// <copyright file="ManageableServerList.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared;

using System.Collections;
using System.Collections.Immutable;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// The list of the servers of this process. It can be enumerated while servers are added, removed or replaced,
/// because every change creates a new list.
/// </summary>
public class ManageableServerList : IList<IManageableServer>
{
    private ImmutableList<IManageableServer> _servers = [];

    /// <inheritdoc />
    public int Count => this._servers.Count;

    /// <inheritdoc />
    public bool IsReadOnly => false;

    /// <inheritdoc />
    public IManageableServer this[int index]
    {
        get => this._servers[index];
        set => ImmutableInterlocked.Update(ref this._servers, servers => servers.SetItem(index, value));
    }

    /// <summary>
    /// Replaces a server at its place in the list. If it isn't in the list, the new server is added.
    /// </summary>
    /// <param name="previous">The previous server.</param>
    /// <param name="replacement">The server which replaces it.</param>
    public void Replace(IManageableServer previous, IManageableServer replacement)
        => ImmutableInterlocked.Update(ref this._servers, servers => servers.Contains(previous) ? servers.Replace(previous, replacement) : servers.Add(replacement));

    /// <inheritdoc />
    public void Add(IManageableServer item) => ImmutableInterlocked.Update(ref this._servers, servers => servers.Add(item));

    /// <inheritdoc />
    public void Insert(int index, IManageableServer item) => ImmutableInterlocked.Update(ref this._servers, servers => servers.Insert(index, item));

    /// <inheritdoc />
    public bool Remove(IManageableServer item) => ImmutableInterlocked.Update(ref this._servers, servers => servers.Remove(item));

    /// <inheritdoc />
    public void RemoveAt(int index) => ImmutableInterlocked.Update(ref this._servers, servers => servers.RemoveAt(index));

    /// <inheritdoc />
    public void Clear() => ImmutableInterlocked.Update(ref this._servers, servers => servers.Clear());

    /// <inheritdoc />
    public bool Contains(IManageableServer item) => this._servers.Contains(item);

    /// <inheritdoc />
    public int IndexOf(IManageableServer item) => this._servers.IndexOf(item);

    /// <inheritdoc />
    public void CopyTo(IManageableServer[] array, int arrayIndex) => this._servers.CopyTo(array, arrayIndex);

    /// <inheritdoc />
    public IEnumerator<IManageableServer> GetEnumerator() => this._servers.GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
