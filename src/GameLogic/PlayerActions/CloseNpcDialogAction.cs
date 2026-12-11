// <copyright file="CloseNpcDialogAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// Action to close a npc dialog.
/// </summary>
public class CloseNpcDialogAction
{
    private const short ChaosGoblinNumber = 238;

    /// <summary>
    /// Closes the currently opened npc dialog.
    /// </summary>
    /// <param name="player">The player who wants to close the dialog.</param>
    public async ValueTask CloseNpcDialogAsync(Player player)
    {
        using var loggerScope = player.Logger.BeginScope(this.GetType());
        var closedNpc = await TryCloseDialogAsync(player).ConfigureAwait(false);
        if (closedNpc is null)
        {
            player.Logger.LogDebug($"Dialog of NPC {player.OpenedNpc} could not be closed by player {player.SelectedCharacter?.Name} because the player has the wrong state {player.PlayerState}");
            return;
        }

        await NotifyDialogClosedAsync(player, closedNpc).ConfigureAwait(false);
        if (closedNpc.Definition.Number == ChaosGoblinNumber)
        {
            await SaveAfterChaosGoblinAsync(player).ConfigureAwait(false);
        }
    }

    private static async ValueTask<NonPlayerCharacter?> TryCloseDialogAsync(Player player)
    {
        await using var context = await player.PlayerState.TryBeginAdvanceToAsync(
            PlayerState.EnteredWorld,
            () => player.OpenedNpc is not null && player.PlayerState.CurrentState == PlayerState.NpcDialogOpened).ConfigureAwait(false);
        if (!context.Allowed)
        {
            return null;
        }

        var closedNpc = player.OpenedNpc;
        player.ClearOpenedNpc();
        return closedNpc;
    }

    private static async ValueTask NotifyDialogClosedAsync(Player player, NonPlayerCharacter closedNpc)
    {
        player.Logger.LogDebug($"Player {player.SelectedCharacter?.Name} closes NPC {closedNpc}");
        if (closedNpc.Definition.ItemCraftings?.Count > 0)
        {
            // Items the player left in the machine would stay hidden in the server's tray, out of the
            // client's inventory and out of its (reset) tray, until the next login.
            await player.ReturnTemporaryStorageItemsAsync().ConfigureAwait(false);
        }

        // The player may have reopened the same NPC while the leftovers were returned.
        // Then this old close must not close the new window.
        if (player.PlayerState.CurrentState == PlayerState.EnteredWorld
            && player.DialogSession is null
            && player.OpenedNpc is null)
        {
            await player.InvokeViewPlugInAsync<INpcDialogClosedPlugIn>(p => p.DialogClosedAsync(closedNpc.Definition)).ConfigureAwait(false);
        }
    }

    private static async ValueTask SaveAfterChaosGoblinAsync(Player player)
    {
        try
        {
            await Task.Delay(1000).ConfigureAwait(false);
            player.Logger.LogInformation("Saving changes after closing the chaos goblin ...");
            await player.SaveProgressAsync().ConfigureAwait(false);
            player.Logger.LogInformation("Saved changes after closing the chaos goblin ...");
        }
        catch (Exception ex)
        {
            player.Logger.LogError(ex, "Couldn't save changes after closing the chaos goblin for player {player}", player);
        }
    }
}