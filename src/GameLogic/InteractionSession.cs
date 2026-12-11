// <copyright file="InteractionSession.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Threading;

/// <summary>
/// The common ended state of a single interaction, e.g. an NPC dialog or a party invitation.
/// </summary>
public abstract class InteractionSession
{
    private int _ended;

    /// <summary>
    /// Gets a value indicating whether this interaction session has ended.
    /// </summary>
    public bool HasEnded => Volatile.Read(ref this._ended) != 0;

    /// <summary>
    /// Marks this interaction session as ended.
    /// </summary>
    /// <returns><c>true</c> if this call ended the session; <c>false</c> if it had already ended.</returns>
    internal bool TryEnd()
    {
        return Interlocked.Exchange(ref this._ended, 1) == 0;
    }
}
