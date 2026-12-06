// <copyright file="TalkNpcAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

using MUnique.OpenMU.GameLogic.Crywolf;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Quests;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Guild;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.GameLogic.Views.Quest;
using MUnique.OpenMU.GameLogic.Views.Vault;
using MUnique.OpenMU.GameLogic.WaitingItems;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Action to talk to a npc.
/// </summary>
public class TalkNpcAction
{
    /// <summary>
    /// Talks to the specified Monster.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="npc">The Monster.</param>
    public async ValueTask TalkToNpcAsync(Player player, NonPlayerCharacter npc)
    {
        var npcStats = npc.Definition;
        if (CrywolfPlugIn.GetContext(player.GameContext) is { } crywolf && crywolf.IsNpcHidden(npc))
        {
            // The NPCs of the crywolf fortress are hidden while it isn't in peace, so they can't be used.
            return;
        }

        var isMerchant = npcStats.MerchantStore != null && npcStats.MerchantStore.Items.Count > 0;
        var (session, returnedLeftovers) = await this.TryOpenDialogAsync(player, npc, isMerchant).ConfigureAwait(false);
        if (session is null)
        {
            return;
        }

        if (returnedLeftovers
            && !await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IUpdateInventoryListPlugIn>(p => p.UpdateInventoryListAsync())).ConfigureAwait(false))
        {
            return;
        }

        if (isMerchant)
        {
            await Task.Delay(500).ConfigureAwait(false);
            if (!await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IOpenNpcWindowPlugIn>(p => p.OpenNpcWindowAsync(npcStats.NpcWindow != NpcWindow.Undefined ? npcStats.NpcWindow : NpcWindow.Merchant))).ConfigureAwait(false))
            {
                return;
            }

            await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IShowMerchantStoreItemListPlugIn>(p => p.ShowMerchantStoreItemListAsync(npcStats.MerchantStore!.GetOfferedItems(), StoreKind.Normal))).ConfigureAwait(false);
        }
        else if (session.CanPresentOutput())
        {
            await this.ShowDialogOfOpenedNpcAsync(session).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gets a value indicating whether this action advances the player state to <see cref="PlayerState.NpcDialogOpened" />.
    /// </summary>
    /// <param name="npc">The NPC whose dialog is about to be opened.</param>
    /// <returns>A value indicating whether this action advances the player state to <see cref="PlayerState.NpcDialogOpened" />.</returns>
    /// <remarks>
    /// Not for the illusion temple entrance: its window is closed by the client without a close request (the original
    /// client did the same), so the player would stay in the dialog state and couldn't talk to any other npc.
    /// </remarks>
    protected virtual bool AdvancePlayerState(NonPlayerCharacter npc) => npc.Definition.NpcWindow != NpcWindow.IllusionTemple;

    private static async ValueTask<(DialogSession Session, bool ReturnedLeftovers)> BeginSessionAndPrepareCraftingAsync(
        Player player,
        NonPlayerCharacter npc,
        bool advancePlayerState,
        bool isMerchant)
    {
        var session = player.BeginDialog(npc, advancePlayerState);
        var returnedLeftovers = false;
        if (!isMerchant && npc.Definition.ItemCraftings?.Count > 0)
        {
            // Leftovers of a crafting dialog which was left without closing it properly.
            returnedLeftovers = await player.TryReturnTemporaryStorageItemsAsync().ConfigureAwait(false);

            // Taken together with the opening: a response which continues after this dialog was closed
            // (e.g. by a death) must not publish a backup which a later disconnect would restore.
            player.BackupInventory = new BackupItemStorage(player.Inventory!.ItemStorage);
        }

        return (session, returnedLeftovers);
    }

    private async ValueTask<(DialogSession? Session, bool ReturnedLeftovers)> TryOpenDialogAsync(Player player, NonPlayerCharacter npc, bool isMerchant)
    {
        var advancePlayerState = this.AdvancePlayerState(npc);
        if (advancePlayerState)
        {
            await using var context = await player.PlayerState.TryBeginAdvanceToAsync(PlayerState.NpcDialogOpened).ConfigureAwait(false);
            if (!context.Allowed || !player.IsAlive)
            {
                context.Allowed = false;
                return (null, false);
            }

            return await BeginSessionAndPrepareCraftingAsync(player, npc, advancePlayerState, isMerchant).ConfigureAwait(false);
        }

        // Older clients and Illusion Temple keep NPC responses in the entered world state.
        using (await player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            if (player.PlayerState.CurrentState != PlayerState.EnteredWorld || !player.IsAlive)
            {
                return (null, false);
            }

            return await BeginSessionAndPrepareCraftingAsync(player, npc, advancePlayerState, isMerchant).ConfigureAwait(false);
        }
    }

    private async ValueTask ShowDialogOfOpenedNpcAsync(DialogSession session)
    {
        var player = session.Player;
        var npc = session.Npc;
        var npcStats = npc.Definition;

        switch (npcStats.NpcWindow)
        {
            case NpcWindow.Undefined:
                var eventArgs = new NpcTalkEventArgs();
                if (player.GameContext.PlugInManager.GetPlugInPoint<IPlayerTalkToNpcPlugIn>() is { } talkToNpcPlugIn)
                {
                    await talkToNpcPlugIn.PlayerTalksToNpcAsync(player, npc, eventArgs).ConfigureAwait(false);
                }

                if (!eventArgs.HasBeenHandled)
                {
                    if (!await session.TryPresentAsync(() => player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TalkingNotImplementedFormat), npcStats.Number, npcStats.Designation)).ConfigureAwait(false))
                    {
                        return;
                    }

                    await session.CompleteAsync(clearNpc: false).ConfigureAwait(false);
                }
                else if (!eventArgs.LeavesDialogOpen)
                {
                    await session.CompleteAsync().ConfigureAwait(false);
                }
                else
                {
                    // Leaves dialog opened, so leave the state as it is.
                }

                break;
            case NpcWindow.VaultStorage:
                player.Account!.Vault ??= player.PersistenceContext.CreateNew<ItemStorage>();
                var warehouseSize = player.Account.IsVaultExtended ? InventoryConstants.WarehouseSize * 2 : InventoryConstants.WarehouseSize;
                var character = player.SelectedCharacter!;
                var waitingItemCount = character.WaitingItems?.Count ?? 0;
                player.Vault = new Storage(warehouseSize, 0, 0, player.Account.Vault, player.PutAsideWhenLoaded(character));
                await player.InvokeViewPlugInAsync<IShowVaultPlugIn>(p => p.ShowVaultAsync()).ConfigureAwait(false);
                if ((character.WaitingItems?.Count ?? 0) > waitingItemCount
                    && WaitingItemsDeliveryPlugIn.GetActive(player.GameContext) is { } delivery)
                {
                    await session.TryPresentAsync(() => delivery.DeliverAndShowAsync(player)).ConfigureAwait(false);
                }

                break;
            case NpcWindow.GuildMaster:
                if (await this.IsPlayedAllowedToCreateGuildAsync(session).ConfigureAwait(false))
                {
                    await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IShowGuildMasterDialogPlugIn>(p => p.ShowGuildMasterDialogAsync())).ConfigureAwait(false);
                }
                else
                {
                    await session.CompleteAsync().ConfigureAwait(false);
                }

                break;
            case NpcWindow.LegacyQuest:
                await this.ShowLegacyQuestDialogAsync(session).ConfigureAwait(false);
                break;
            case NpcWindow.DoorkeeperTitusDuelWatch:
                await player.InvokeViewPlugInAsync<IOpenNpcWindowPlugIn>(p => p.OpenNpcWindowAsync(npcStats.NpcWindow)).ConfigureAwait(false);
                _ = Task.Run(async () =>
                {
                    while (player.IsActive() && session.CanPresentOutput())
                    {
                        await player.GameContext.DuelRoomManager.ShowRoomsAsync(player).ConfigureAwait(false);
                        await Task.Delay(5000).ConfigureAwait(false);
                    }
                });

                break;
            case NpcWindow.ChaosMachine:
            case NpcWindow.RemoveJohOption:
                await player.InvokeViewPlugInAsync<IOpenNpcWindowPlugIn>(p => p.OpenNpcWindowAsync(npcStats.NpcWindow)).ConfigureAwait(false);
                break;
            default:
                await player.InvokeViewPlugInAsync<IOpenNpcWindowPlugIn>(p => p.OpenNpcWindowAsync(npcStats.NpcWindow)).ConfigureAwait(false);
                break;
        }
    }

    private async ValueTask ShowLegacyQuestDialogAsync(DialogSession session)
    {
        var player = session.Player;
        var npc = session.Npc;
        var quests = npc.Definition.Quests
            .Where(q => q.IsOfferedTo(player))
            .Where(q => q.QualifiedCharacter is null || Equals(q.QualifiedCharacter, player.SelectedCharacter!.CharacterClass))
            .Where(q => !q.IsOfAnEvolutionAlreadyHad(player));

        if (!quests.Any())
        {
            await player.InvokeViewPlugInAsync<IShowMessageOfObjectPlugIn>(p => p.ShowMessageOfObjectAsync("I have no quests for you.", npc)).ConfigureAwait(false);
            await session.CompleteAsync().ConfigureAwait(false);
            return;
        }

        if (quests.All(quest => quest.MinimumCharacterLevel > player.Level))
        {
            await player.InvokeViewPlugInAsync<IShowMessageOfObjectPlugIn>(p => p.ShowMessageOfObjectAsync(
                "I have nothing to do for you. Come back with more power.",
                npc)).ConfigureAwait(false);
            await session.CompleteAsync().ConfigureAwait(false);
            return;
        }

        var maxQuestNumber = quests.Max(q => q.Number);
        var questGroup = quests.FirstOrDefault(q => q.Number == maxQuestNumber)?.Group;
        var questState = player.GetQuestState(questGroup ?? 0);
        if (questState?.LastFinishedQuest?.Number >= maxQuestNumber)
        {
            await player.InvokeViewPlugInAsync<IShowMessageOfObjectPlugIn>(p => p.ShowMessageOfObjectAsync(
                "I have nothing to do for you. You solved all my quests already.",
                npc)).ConfigureAwait(false);
            await session.CompleteAsync().ConfigureAwait(false);
            return;
        }

        await player.InvokeViewPlugInAsync<ILegacyQuestStateDialogPlugIn>(p => p.ShowAsync()).ConfigureAwait(false);
    }

    private async ValueTask<bool> IsPlayedAllowedToCreateGuildAsync(DialogSession session)
    {
        var player = session.Player;
        var npc = session.Npc;
        if (player.Level < 100)
        {
            await player.InvokeViewPlugInAsync<IShowMessageOfObjectPlugIn>(p => p.ShowMessageOfObjectAsync("Your level should be at least level 100", npc)).ConfigureAwait(false);
            return false;
        }

        if (player.GuildStatus != null)
        {
            await player.InvokeViewPlugInAsync<IShowMessageOfObjectPlugIn>(p => p.ShowMessageOfObjectAsync("You already belong to a guild", npc)).ConfigureAwait(false);
            return false;
        }

        return true;
    }
}