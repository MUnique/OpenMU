// <copyright file="DialogSession.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Threading;
using MUnique.OpenMU.GameLogic.NPC;

/// <summary>
/// Identifies a single opened NPC dialog so that deferred UI output or completions
/// from an earlier dialog cannot affect a closed, dead, or reopened dialog.
/// </summary>
public sealed class DialogSession
{
    private int _ended;

    /// <summary>
    /// Initializes a new instance of the <see cref="DialogSession"/> class.
    /// </summary>
    /// <param name="player">The player who opened the dialog.</param>
    /// <param name="npc">The NPC whose dialog was opened.</param>
    /// <param name="advancesPlayerState">Whether opening this dialog advanced the player state.</param>
    internal DialogSession(Player player, NonPlayerCharacter npc, bool advancesPlayerState)
    {
        this.Player = player;
        this.Npc = npc;
        this.AdvancesPlayerState = advancesPlayerState;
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
    /// Gets a value indicating whether opening this dialog advanced the player state
    /// to <see cref="PlayerState.NpcDialogOpened"/>.
    /// </summary>
    public bool AdvancesPlayerState { get; }

    /// <summary>
    /// Gets a value indicating whether this dialog session has ended.
    /// </summary>
    public bool HasEnded => Volatile.Read(ref this._ended) != 0;

    /// <summary>
    /// Gets a value indicating whether this session is still the player's current dialog.
    /// </summary>
    public bool IsCurrent => !this.HasEnded
        && ReferenceEquals(this.Player.DialogSession, this)
        && ReferenceEquals(this.Player.OpenedNpc, this.Npc);

    /// <summary>
    /// Gets the player state expected while this dialog is active.
    /// </summary>
    public State ExpectedState => this.AdvancesPlayerState ? PlayerState.NpcDialogOpened : PlayerState.EnteredWorld;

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
    /// Marks this dialog session as ended.
    /// </summary>
    /// <returns><c>true</c> if this call ended the session; <c>false</c> if it had already ended.</returns>
    public bool TryEnd()
    {
        return Interlocked.Exchange(ref this._ended, 1) == 0;
    }

    /// <summary>
    /// Completes this dialog if it is still the current one, returning the player to
    /// <see cref="PlayerState.EnteredWorld"/> when appropriate.
    /// </summary>
    /// <param name="clearNpc">Whether to clear <see cref="Player.OpenedNpc"/>.</param>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    public async ValueTask CompleteAsync(bool clearNpc = true)
    {
        await using var context = await this.Player.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        var state = this.Player.PlayerState.CurrentState;
        var isCurrent = this.IsCurrent
            && (state == PlayerState.NpcDialogOpened || state == PlayerState.EnteredWorld);

        context.Allowed &= isCurrent && state == PlayerState.NpcDialogOpened;
        if (!isCurrent)
        {
            return;
        }

        this.TryEnd();
        if (ReferenceEquals(this.Player.DialogSession, this))
        {
            this.Player.DialogSession = null;
        }

        if (clearNpc)
        {
            this.Player.OpenedNpc = null;
        }
    }
}
