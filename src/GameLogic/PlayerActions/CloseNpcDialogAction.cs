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
        NonPlayerCharacter? closedNpc = null;

        await using (var context = await player.PlayerState.TryBeginAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false))
        {
            var currentNpc = player.OpenedNpc;
            context.Allowed &= currentNpc is not null
                && player.PlayerState.CurrentState == PlayerState.NpcDialogOpened;
            if (context.Allowed)
            {
                closedNpc = currentNpc;
                player.ClearOpenedNpc();
                player.Vault = null;
                if (closedNpc!.Definition.ItemCraftings?.Count > 0)
                {
                    // The backup which was taken when the crafting dialog opened only guards a disconnect while
                    // it's open. Kept beyond, a disconnect would roll the inventory back to that moment, losing or
                    // duplicating everything since. Items left in the machine are returned through the temporary
                    // storage instead.
                    player.BackupInventory = null;
                }
            }
        }

        if (closedNpc is not null)
        {
            player.Logger.LogDebug($"Player {player.SelectedCharacter?.Name} closes NPC {closedNpc}");
            if (closedNpc.Definition.ItemCraftings?.Count > 0)
            {
                // Items the player left in the machine would stay hidden in the server's tray, out of the
                // client's inventory and out of its (reset) tray, until the next login.
                await player.ReturnTemporaryStorageItemsAsync().ConfigureAwait(false);
            }

            await player.InvokeViewPlugInAsync<INpcDialogClosedPlugIn>(p => p.DialogClosedAsync(closedNpc.Definition)).ConfigureAwait(false);
            if (closedNpc.Definition.Number == ChaosGoblinNumber)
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
        else
        {
            player.Logger.LogDebug($"Dialog of NPC {player.OpenedNpc} could not be closed by player {player.SelectedCharacter?.Name} because the player has the wrong state {player.PlayerState}");
        }
    }
}