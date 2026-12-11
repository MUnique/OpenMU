// <copyright file="DialogSession.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.GameLogic.NPC;

/// <summary>
/// Identifies a single opened NPC dialog so that deferred UI output or completions
/// from an earlier dialog cannot affect a closed, dead, or reopened dialog.
/// </summary>
public sealed class DialogSession : InteractionSession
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
    public bool IsCurrent => !this.HasEnded
        && ReferenceEquals(this.Player.DialogSession, this)
        && ReferenceEquals(this.Player.OpenedNpc, this.Npc);

    /// <summary>
    /// Returns whether this session is still the active dialog for a living player in the expected state.
    /// </summary>
    /// <returns><c>true</c> if deferred dialog UI output may still be presented; otherwise, <c>false</c>.</returns>
    public bool CanPresentOutput()
    {
        return this.IsCurrent
            && this.Player.IsAlive
            && this.Player.PlayerState.CurrentState == this.ExpectedState;
    }

    /// <summary>
    /// Presents deferred UI output only if this session is still active for a living player
    /// in the expected state.
    /// </summary>
    /// <param name="output">The UI output action to invoke.</param>
    /// <returns><c>true</c> if the output was invoked; <c>false</c> if the session is no longer active.</returns>
    public async ValueTask<bool> TryPresentAsync(Func<ValueTask> output)
    {
        if (!this.CanPresentOutput())
        {
            return false;
        }

        await output().ConfigureAwait(false);
        return true;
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
        var canComplete = this.IsCurrent
            && (state == PlayerState.NpcDialogOpened || state == PlayerState.EnteredWorld);

        // A non-advancing dialog keeps the player in EnteredWorld, so there is no state change to allow.
        context.Allowed &= canComplete && state == PlayerState.NpcDialogOpened;
        if (!canComplete)
        {
            return;
        }

        this.TryEnd();
        if (ReferenceEquals(this.Player.DialogSession, this))
        {
            this.Player.DialogSession = null;
        }

        this.Player.OpenedNpc = null;
    }
}
