// <copyright file="PartyInvitation.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Identifies a single pending party invitation so that delayed auto-accept checks or
/// continuations from an earlier invitation cannot act on a newer invitation from the same requester.
/// </summary>
internal sealed class PartyInvitation : InteractionSession, IInteractionParticipant
{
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
    /// Gets a value indicating whether this invitation is still the active pending invitation
    /// between living players in <see cref="PlayerState.PartyRequest"/>.
    /// </summary>
    public override bool IsCurrent => !this.HasEnded
        && ReferenceEquals(this.Recipient.PendingPartyInvitation, this)
        && ReferenceEquals(this.Recipient.LastPartyRequester, this.Requester)
        && this.Recipient.IsAlive
        && this.Requester.IsAlive
        && this.Recipient.PlayerState.CurrentState == PlayerState.PartyRequest;

    /// <inheritdoc />
    public override bool CanPresentOutput => this.IsCurrent;

    /// <inheritdoc />
    public ValueTask OnInteractionInterruptedAsync(InteractionInterruption reason)
    {
        return this.ClearIfCurrentAsync();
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

        await using var context = await this.Recipient.PlayerState.TryBeginAdvanceToAsync(
            PlayerState.EnteredWorld,
            () => !this.HasEnded
                && ReferenceEquals(this.Recipient.PendingPartyInvitation, this)
                && this.Recipient.PlayerState.CurrentState == PlayerState.PartyRequest).ConfigureAwait(false);
        if (context.Allowed)
        {
            this.Recipient.ClearPartyInvitation();
        }
    }

    /// <summary>
    /// Marks this invitation as ended and unregisters it from both players' interactions.
    /// </summary>
    /// <returns><c>true</c> if this call ended the invitation; <c>false</c> if it had already ended.</returns>
    internal override bool TryEnd()
    {
        if (!base.TryEnd())
        {
            return false;
        }

        this.Recipient.UnregisterInteractionParticipant(this);
        this.Requester.UnregisterInteractionParticipant(this);
        return true;
    }
}
