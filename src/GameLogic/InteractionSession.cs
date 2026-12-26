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
    /// Gets a value indicating whether this session is still the current interaction.
    /// </summary>
    public abstract bool IsCurrent { get; }

    /// <summary>
    /// Gets a value indicating whether deferred output for this interaction may still be presented.
    /// </summary>
    public abstract bool CanPresentOutput { get; }

    /// <summary>
    /// Invokes the output only if the session may still present it.
    /// </summary>
    /// <param name="output">The output action to invoke.</param>
    /// <returns><c>true</c> if the output was invoked; otherwise, <c>false</c>.</returns>
    public async ValueTask<bool> TryPresentAsync(Func<ValueTask> output)
    {
        if (!this.CanPresentOutput)
        {
            return false;
        }

        await output().ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Marks this interaction session as ended.
    /// </summary>
    /// <returns><c>true</c> if this call ended the session; <c>false</c> if it had already ended.</returns>
    internal virtual bool TryEnd()
    {
        return Interlocked.Exchange(ref this._ended, 1) == 0;
    }
}
