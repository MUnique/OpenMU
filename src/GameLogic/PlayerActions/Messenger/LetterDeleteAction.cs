// <copyright file="LetterDeleteAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Messenger;

using MUnique.OpenMU.GameLogic.Views.Messenger;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Action to delete a letter.
/// </summary>
public class LetterDeleteAction
{
    /// <summary>
    /// Deletes the letter.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="letter">The letter.</param>
    public async ValueTask DeleteLetterAsync(Player player, LetterHeader letter)
    {
        using var loggerScope = player.Logger.BeginScope(this.GetType());
        if (player.SelectedCharacter is not { } character)
        {
            player.Logger.LogWarning("no character selected, player {0}", player);
            return;
        }

        var letterIndex = await DeleteLetterAsync(player.PersistenceContext, character.Letters, letter).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<ILetterDeletedPlugIn>(p => p.LetterDeletedAsync((ushort)letterIndex)).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes the letter from the given letters and deletes it with its body from the persistence context.
    /// </summary>
    /// <remarks>
    /// The body is an aggregate root of its own, which just references the header. The database doesn't
    /// delete it together with the header, so deleting only the header would fail the next save on the
    /// foreign key of a body which was never loaded, and leave an orphaned body behind for one which was.
    /// </remarks>
    /// <param name="persistenceContext">The persistence context of the player.</param>
    /// <param name="letters">The letters of the character.</param>
    /// <param name="letter">The letter which should be deleted.</param>
    /// <returns>The index of the letter in <paramref name="letters"/> before it was removed.</returns>
    internal static async ValueTask<int> DeleteLetterAsync(IPlayerContext persistenceContext, IList<LetterHeader> letters, LetterHeader letter)
    {
        var letterIndex = letters.IndexOf(letter);

        // Before the header is removed from the letters: loading the body resolves its header reference,
        // which must not be a header which is already marked as deleted.
        if (await persistenceContext.GetLetterBodyByHeaderIdAsync(letter.Id).ConfigureAwait(false) is { } letterBody)
        {
            await persistenceContext.DeleteAsync(letterBody).ConfigureAwait(false);
        }

        letters.RemoveAt(letterIndex);
        return letterIndex;
    }
}
