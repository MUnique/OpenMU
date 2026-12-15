// <copyright file="DialogSession.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;

/// <summary>
/// Identifies a single opened NPC dialog so that deferred UI output or completions
/// from an earlier dialog cannot affect a closed, dead, or reopened dialog.
/// </summary>
public sealed class DialogSession : InteractionSession, IInteractionParticipant
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DialogSession"/> class.
    /// </summary>
    /// <param name="player">The player who opened the dialog.</param>
    /// <param name="npc">The NPC whose dialog was opened.</param>
    /// <param name="expectedState">The player state expected while the dialog is open.</param>
    internal DialogSession(Player player, NonPlayerCharacter npc, State expectedState)
    {
        this.Player = player;
        this.Npc = npc;
        this.ExpectedState = expectedState;
    }

    /// <summary>
    /// Gets the player who opened the dialog.
    /// </summary>
    public Player Player { get; }

    /// <summary>
    /// Gets the NPC whose dialog was opened.
    /// </summary>
    public NonPlayerCharacter Npc { get; }

    /// <summary>
    /// Gets the player state expected while this dialog is active.
    /// </summary>
    public State ExpectedState { get; }

    /// <summary>
    /// Gets a value indicating whether this session is still the player's current dialog.
    /// </summary>
    public override bool IsCurrent => !this.HasEnded
        && ReferenceEquals(this.Player.DialogSession, this)
        && ReferenceEquals(this.Player.OpenedNpc, this.Npc);

    /// <summary>
    /// Gets a value indicating whether this session is still the active dialog for a living player
    /// in the expected state.
    /// </summary>
    public override bool CanPresentOutput => this.IsCurrent
        && this.Player.IsAlive
        && this.Player.PlayerState.CurrentState == this.ExpectedState;

    /// <inheritdoc />
    public async ValueTask OnInteractionInterruptedAsync(InteractionInterruption reason)
    {
        if (this.Player.PlayerState.CurrentState == PlayerState.NpcDialogOpened)
        {
            await new CloseNpcDialogAction().CloseNpcDialogAsync(this.Player).ConfigureAwait(false);
        }
        else
        {
            await this.CompleteAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Completes this dialog if it is still the current one, returning the player to
    /// <see cref="PlayerState.EnteredWorld"/> when appropriate. The opened NPC is always cleared.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    public async ValueTask CompleteAsync()
    {
        await using var context = await this.Player.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        var state = this.Player.PlayerState.CurrentState;
        var isCurrent = this.IsCurrent
            && (state == PlayerState.NpcDialogOpened || state == PlayerState.EnteredWorld);
        if (!isCurrent)
        {
            // Never advance the state for a dialog which a newer one already replaced.
            context.Allowed = false;
            return;
        }

        // A non-advancing dialog keeps the player in EnteredWorld, so there is no state change to allow.
        context.Allowed &= state == PlayerState.NpcDialogOpened;
        this.End();
    }

    /// <summary>
    /// Marks this dialog session as ended and unregisters it from the player's interactions.
    /// </summary>
    /// <returns><c>true</c> if this call ended the session; <c>false</c> if it had already ended.</returns>
    internal override bool TryEnd()
    {
        if (!base.TryEnd())
        {
            return false;
        }

        this.Player.UnregisterInteractionParticipant(this);
        return true;
    }

    private void End()
    {
        this.TryEnd();
        if (ReferenceEquals(this.Player.DialogSession, this))
        {
            this.Player.DialogSession = null;
        }

        this.Player.OpenedNpc = null;
    }
}
