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
        var advancePlayerState = this.AdvancePlayerState(npc);
        var session = await TryOpenDialogAsync(player, npc, advancePlayerState).ConfigureAwait(false);
        if (session is null)
        {
            return;
        }

        var returnedLeftovers = await PrepareCraftingAsync(player, session, npc, isMerchant).ConfigureAwait(false);
        if (returnedLeftovers)
        {
            // The inventory changed, so the client has to be told - even when the dialog already ended.
            await player.InvokeViewPlugInAsync<IUpdateInventoryListPlugIn>(p => p.UpdateInventoryListAsync()).ConfigureAwait(false);
        }

        if (isMerchant)
        {
            await ShowMerchantDialogAsync(session).ConfigureAwait(false);
            return;
        }

        if (session.CanPresentOutput)
        {
            await ShowDialogOfOpenedNpcAsync(session).ConfigureAwait(false);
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
    /// The same applies to the dialog of the werewolf quarrel, which the client opens itself.
    /// </remarks>
    protected virtual bool AdvancePlayerState(NonPlayerCharacter npc) => npc.Definition.NpcWindow != NpcWindow.IllusionTemple
        && npc.Definition.Number != WerewolfQuarrelTalkPlugIn.WerewolfQuarrelNumber;

    /// <summary>
    /// Returns the leftovers of an earlier crafting dialog and takes the backup for the new one.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="session">The newly opened dialog session.</param>
    /// <param name="npc">The NPC of the dialog.</param>
    /// <param name="isMerchant">Whether the dialog is a merchant dialog.</param>
    /// <returns><c>true</c>, if items were returned to the inventory; otherwise, <c>false</c>.</returns>
    private static async ValueTask<bool> PrepareCraftingAsync(Player player, DialogSession session, NonPlayerCharacter npc, bool isMerchant)
    {
        if (isMerchant || npc.Definition.ItemCraftings?.Count is not > 0)
        {
            return false;
        }

        // Leftovers of a crafting dialog which was left without closing it properly.
        var returnedLeftovers = await player.TryReturnTemporaryStorageItemsAsync().ConfigureAwait(false);

        // The item moves above may take long and the dialog can end meanwhile. Publish the backup only for a
        // live session, so that a close or a death cannot leave one behind which a later disconnect would restore.
        using (await player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            if (session.IsCurrent)
            {
                player.BackupInventory = new BackupItemStorage(player.Inventory!.ItemStorage);
            }
        }

        return returnedLeftovers;
    }

    private static async ValueTask<DialogSession?> TryOpenDialogAsync(Player player, NonPlayerCharacter npc, bool advancePlayerState)
    {
        var expectedState = advancePlayerState ? PlayerState.NpcDialogOpened : PlayerState.EnteredWorld;

        if (advancePlayerState)
        {
            await using var context = await player.PlayerState.TryBeginAdvanceToAsync(
                PlayerState.NpcDialogOpened,
                () => player.IsAlive && !player.IsInteractionBlocked).ConfigureAwait(false);
            return context.Allowed ? player.BeginDialog(npc, expectedState) : null;
        }

        // Older clients and Illusion Temple keep NPC responses in the entered world state.
        using (await player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            if (player.PlayerState.CurrentState != PlayerState.EnteredWorld || !player.IsAlive || player.IsInteractionBlocked)
            {
                return null;
            }

            return player.BeginDialog(npc, expectedState);
        }
    }

    private static async ValueTask ShowDialogOfOpenedNpcAsync(DialogSession session)
    {
        switch (session.Npc.Definition.NpcWindow)
        {
            case NpcWindow.Undefined:
                await ShowUndefinedDialogAsync(session).ConfigureAwait(false);
                break;
            case NpcWindow.VaultStorage:
                await ShowVaultAsync(session).ConfigureAwait(false);
                break;
            case NpcWindow.GuildMaster:
                await ShowGuildMasterDialogAsync(session).ConfigureAwait(false);
                break;
            case NpcWindow.LegacyQuest:
                await ShowLegacyQuestDialogAsync(session).ConfigureAwait(false);
                break;
            case NpcWindow.DoorkeeperTitusDuelWatch:
                await ShowDoorkeeperAsync(session).ConfigureAwait(false);
                break;
            case NpcWindow.ChaosMachine:
            case NpcWindow.RemoveJohOption:
            default:
                await TryShowNpcWindowAsync(session).ConfigureAwait(false);
                break;
        }
    }

    private static async ValueTask ShowMerchantDialogAsync(DialogSession session)
    {
        var player = session.Player;
        var npcStats = session.Npc.Definition;
        await Task.Delay(500).ConfigureAwait(false);

        var window = npcStats.NpcWindow != NpcWindow.Undefined ? npcStats.NpcWindow : NpcWindow.Merchant;
        if (!await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IOpenNpcWindowPlugIn>(p => p.OpenNpcWindowAsync(window))).ConfigureAwait(false))
        {
            return;
        }

        await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IShowMerchantStoreItemListPlugIn>(
            p => p.ShowMerchantStoreItemListAsync(npcStats.MerchantStore!.GetOfferedItems(), StoreKind.Normal))).ConfigureAwait(false);
    }

    private static async ValueTask<bool> TryShowNpcWindowAsync(DialogSession session)
    {
        var player = session.Player;
        var window = session.Npc.Definition.NpcWindow;
        return await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IOpenNpcWindowPlugIn>(p => p.OpenNpcWindowAsync(window))).ConfigureAwait(false);
    }

    private static async ValueTask ShowUndefinedDialogAsync(DialogSession session)
    {
        var player = session.Player;
        var npc = session.Npc;
        var npcStats = npc.Definition;
        var eventArgs = new NpcTalkEventArgs { Dialog = session };
        if (player.GameContext.PlugInManager.GetPlugInPoint<IPlayerTalkToNpcPlugIn>() is { } talkToNpcPlugIn)
        {
            await talkToNpcPlugIn.PlayerTalksToNpcAsync(player, npc, eventArgs).ConfigureAwait(false);
        }

        if (!eventArgs.HasBeenHandled)
        {
            if (await session.TryPresentAsync(() => player.ShowLocalizedBlueMessageAsync(
                nameof(PlayerMessage.TalkingNotImplementedFormat),
                npcStats.Number,
                npcStats.Designation)).ConfigureAwait(false))
            {
                await session.CompleteAsync().ConfigureAwait(false);
            }

            return;
        }

        if (!eventArgs.LeavesDialogOpen)
        {
            await session.CompleteAsync().ConfigureAwait(false);
        }
    }

    private static async ValueTask ShowVaultAsync(DialogSession session)
    {
        var player = session.Player;
        player.Account!.Vault ??= player.PersistenceContext.CreateNew<ItemStorage>();
        var warehouseSize = player.Account.IsVaultExtended ? InventoryConstants.WarehouseSize * 2 : InventoryConstants.WarehouseSize;
        var character = player.SelectedCharacter!;
        var waitingItemCount = character.WaitingItems?.Count ?? 0;
        player.Vault = new Storage(warehouseSize, 0, 0, player.Account.Vault, player.PutAsideWhenLoaded(character));
        if (!await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IShowVaultPlugIn>(p => p.ShowVaultAsync())).ConfigureAwait(false))
        {
            player.Vault = null;
            return;
        }

        if ((character.WaitingItems?.Count ?? 0) > waitingItemCount
            && WaitingItemsDeliveryPlugIn.GetActive(player.GameContext) is { } delivery)
        {
            await session.TryPresentAsync(() => delivery.DeliverAndShowAsync(player)).ConfigureAwait(false);
        }
    }

    private static async ValueTask ShowGuildMasterDialogAsync(DialogSession session)
    {
        if (!await IsPlayerAllowedToCreateGuildAsync(session).ConfigureAwait(false))
        {
            await session.CompleteAsync().ConfigureAwait(false);
            return;
        }

        var player = session.Player;
        await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IShowGuildMasterDialogPlugIn>(
            p => p.ShowGuildMasterDialogAsync())).ConfigureAwait(false);
    }

    private static async ValueTask ShowLegacyQuestDialogAsync(DialogSession session)
    {
        var player = session.Player;
        var quests = session.Npc.Definition.Quests
            .Where(q => q.IsOfferedTo(player))
            .Where(q => q.QualifiedCharacter is null || Equals(q.QualifiedCharacter, player.SelectedCharacter!.CharacterClass))
            .Where(q => !q.IsOfAnEvolutionAlreadyHad(player))
            .ToList();

        if (quests.Count == 0)
        {
            await ShowMessageAndCompleteAsync(session, nameof(PlayerMessage.NpcHasNoQuests)).ConfigureAwait(false);
            return;
        }

        // A started quest can still be completed when the level is too low for it, e.g. after a character reset.
        if (quests.All(quest => quest.MinimumCharacterLevel > player.Level && !quest.IsInProgressFor(player)))
        {
            await ShowMessageAndCompleteAsync(session, nameof(PlayerMessage.NpcQuestLevelTooLow)).ConfigureAwait(false);
            return;
        }

        var maxQuestNumber = quests.Max(q => q.Number);
        var questGroup = quests.FirstOrDefault(q => q.Number == maxQuestNumber)?.Group;
        var questState = player.GetQuestState(questGroup ?? 0);
        if (questState?.LastFinishedQuest?.Number >= maxQuestNumber)
        {
            await ShowMessageAndCompleteAsync(session, nameof(PlayerMessage.NpcQuestsAllSolved)).ConfigureAwait(false);
            return;
        }

        await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<ILegacyQuestStateDialogPlugIn>(
            p => p.ShowAsync())).ConfigureAwait(false);
    }

    private static async ValueTask ShowDoorkeeperAsync(DialogSession session)
    {
        if (!await TryShowNpcWindowAsync(session).ConfigureAwait(false))
        {
            return;
        }

        var player = session.Player;
        _ = Task.Run(async () =>
        {
            try
            {
                while (player.IsActive() && session.CanPresentOutput)
                {
                    await player.GameContext.DuelRoomManager.ShowRoomsAsync(player).ConfigureAwait(false);
                    await Task.Delay(5000).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                player.Logger.LogError(ex, "Showing the duel rooms of the doorkeeper failed.");
            }
        });
    }

    private static async ValueTask<bool> IsPlayerAllowedToCreateGuildAsync(DialogSession session)
    {
        var player = session.Player;
        if (player.Level < GuildRoleLimits.MinimumMasterLevel)
        {
            await ShowMessageAsync(session, nameof(PlayerMessage.GuildMasterLevelTooLow), GuildRoleLimits.MinimumMasterLevel).ConfigureAwait(false);
            return false;
        }

        if (player.GuildStatus != null)
        {
            await ShowMessageAsync(session, nameof(PlayerMessage.AlreadyInGuild)).ConfigureAwait(false);
            return false;
        }

        return true;
    }

    private static async ValueTask ShowMessageAndCompleteAsync(DialogSession session, string messageKey)
    {
        await ShowMessageAsync(session, messageKey).ConfigureAwait(false);
        await session.CompleteAsync().ConfigureAwait(false);
    }

    private static async ValueTask ShowMessageAsync(DialogSession session, string messageKey, params object?[] arguments)
    {
        var player = session.Player;
        var message = player.GetLocalizedMessage(messageKey, arguments);
        var npc = session.Npc;
        await session.TryPresentAsync(() => player.InvokeViewPlugInAsync<IShowMessageOfObjectPlugIn>(
            p => p.ShowMessageOfObjectAsync(message, npc))).ConfigureAwait(false);
    }
}
