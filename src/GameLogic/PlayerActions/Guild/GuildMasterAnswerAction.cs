// <copyright file="GuildMasterAnswerAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Guild;

using MUnique.OpenMU.GameLogic.Views.Guild;

/// <summary>
/// Action to answer the dialog of the guild master npc.
/// </summary>
public class GuildMasterAnswerAction
{
    /// <summary>
    /// Type of the answer.
    /// </summary>
    public enum Answer
    {
        /// <summary>
        /// Cancels the guild master npc dialog.
        /// </summary>
        Cancel = 0,

        /// <summary>
        /// The guild master npc dialog should be shown.
        /// </summary>
        ShowDialog = 1,
    }

    /// <summary>
    /// Processes the answer.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="answer">The answer.</param>
    public async ValueTask ProcessAnswerAsync(Player player, Answer answer)
    {
        if (player.PlayerState.CurrentState == PlayerState.EnteredWorld && answer == Answer.ShowDialog)
        {
            await player.InvokeViewPlugInAsync<IShowGuildCreationDialogPlugIn>(p => p.ShowGuildCreationDialogAsync()).ConfigureAwait(false);
            return;
        }

        if (player.OpenedNpc?.Definition.NpcWindow != NpcWindow.GuildMaster)
        {
            return;
        }

        if (player.DialogSession is { IsCurrent: true } session)
        {
            await session.CompleteAsync().ConfigureAwait(false);
            return;
        }

        // Another state change may already own the dialog; then there is nothing left to clear.
        if (await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false))
        {
            player.ClearOpenedNpc();
        }
    }
}