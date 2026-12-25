// <copyright file="IPendingChangesContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// A context which knows the changes of the configuration which weren't saved yet.
/// </summary>
public interface IPendingChangesContext
{
    /// <summary>
    /// Gets the changes of the configuration which weren't saved yet.
    /// The members of an added or removed object aren't listed, but counted (<see cref="PendingChange.MemberCount"/>).
    /// </summary>
    /// <returns>The changes.</returns>
    IReadOnlyList<PendingChange> GetPendingChanges();

    /// <summary>
    /// Handles the current changes as if they were saved, without saving them. The next changes are compared with them,
    /// and only the next ones could still be saved, so it's only meant for contexts which are never saved.
    /// </summary>
    void AcceptPendingChanges();

    /// <summary>
    /// Sets changed values back to the ones of the database, so that they aren't saved.
    /// </summary>
    /// <param name="keys">The keys of the values. The ones which didn't change are ignored.</param>
    void DiscardPendingValues(IEnumerable<PendingValueKey> keys);
}
