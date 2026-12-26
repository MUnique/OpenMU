// <copyright file="PendingChangeKind.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// The kind of a <see cref="PendingChange"/>.
/// </summary>
public enum PendingChangeKind
{
    /// <summary>
    /// A value of an object changes.
    /// </summary>
    Modified,

    /// <summary>
    /// An object, or a link to an object, is added.
    /// </summary>
    Added,

    /// <summary>
    /// An object, or a link to an object, is removed.
    /// </summary>
    Removed,
}
