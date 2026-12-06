// <copyright file="PartyInvitation.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Threading;

/// <summary>
/// Identifies a single pending party invitation so that delayed auto-accept checks or
/// continuations from an earlier invitation cannot act on a newer invitation from the same requester.
/// </summary>
internal sealed class PartyInvitation
{
    private int _ended;

    /// <summary>
    /// Initializes a new instance of the <see cref="PartyInvitation"/> class.
    /// </summary>
    /// <param name="recipient">The invited player.</param>
    /// <param name="requester">The inviting player.</param>
    internal PartyInvitation(Player recipient, Player requester)
    {
        this.Recipient = recipient;
        this.Requester = requester;
    }

    /// <summary>
    /// Gets the invited player.
    /// </summary>
    public Player Recipient { get; }

    /// <summary>
    /// Gets the inviting player.
    /// </summary>
    public Player Requester { get; }

    /// <summary>
    /// Gets a value indicating whether this invitation has ended.
    /// </summary>
    public bool HasEnded => Volatile.Read(ref this._ended) != 0;

    /// <summary>
    /// Gets a value indicating whether this invitation is still the active pending invitation
    /// between living players in <see cref="PlayerState.PartyRequest"/>.
    /// </summary>
    public bool IsCurrent => !this.HasEnded
        && ReferenceEquals(this.Recipient.PendingPartyInvitation, this)
        && ReferenceEquals(this.Recipient.LastPartyRequester, this.Requester)
        && this.Recipient.IsAlive
        && this.Requester.IsAlive
        && this.Recipient.PlayerState.CurrentState == PlayerState.PartyRequest;

    /// <summary>
    /// Marks this invitation as ended.
    /// </summary>
    /// <returns><c>true</c> if this call ended the invitation; <c>false</c> if it had already ended.</returns>
    public bool TryEnd()
    {
        return Interlocked.Exchange(ref this._ended, 1) == 0;
    }

    /// <summary>
    /// Clears this pending invitation and returns the recipient to <see cref="PlayerState.EnteredWorld"/>
    /// if this invitation is still the active one.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    public async ValueTask ClearIfCurrentAsync()
    {
        if (this.HasEnded || !ReferenceEquals(this.Recipient.PendingPartyInvitation, this))
        {
            return;
        }

        await using var context = await this.Recipient.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        context.Allowed &= !this.HasEnded
            && ReferenceEquals(this.Recipient.PendingPartyInvitation, this)
            && this.Recipient.PlayerState.CurrentState == PlayerState.PartyRequest;
        if (context.Allowed)
        {
            this.Recipient.ClearPartyInvitation();
        }
    }
}
