// <copyright file="DialogSessionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.Interfaces;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for <see cref="DialogSession"/> and stale NPC dialog continuations.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DialogSessionTests
{
    /// <summary>
    /// Verifies that a merchant dialog whose window output is delayed does not send
    /// the store item list if the player dies before the output completes.
    /// </summary>
    [Test]
    public async ValueTask MerchantDialogDoesNotShowStoreItemsWhenPlayerDiesBeforeOutputAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreateMerchantNpc();

        var openEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseOpen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IOpenNpcWindowPlugIn>()!)
            .Setup(p => p.OpenNpcWindowAsync(It.IsAny<NpcWindow>()))
            .Returns(async () =>
            {
                openEntered.TrySetResult();
                await releaseOpen.Task.ConfigureAwait(false);
            });

        var talkTask = new TalkNpcAction().TalkToNpcAsync(player, npc).AsTask();
        await openEntered.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        player.IsAlive = false;
        releaseOpen.SetResult();
        await talkTask.ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMerchantStoreItemListPlugIn>()!)
            .Verify(p => p.ShowMerchantStoreItemListAsync(It.IsAny<ICollection<MUnique.OpenMU.DataModel.Entities.Item>>(), It.IsAny<StoreKind>()), Times.Never);
    }

    /// <summary>
    /// Verifies that closing and reopening the same merchant NPC while the first dialog's
    /// window output is delayed prevents the stale dialog from sending store items again.
    /// </summary>
    [Test]
    public async ValueTask MerchantDialogDoesNotShowStoreItemsWhenClosedAndReopenedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreateMerchantNpc();

        var firstOpenEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstOpen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var openCount = 0;

        Mock.Get(player.ViewPlugIns.GetPlugIn<IOpenNpcWindowPlugIn>()!)
            .Setup(p => p.OpenNpcWindowAsync(It.IsAny<NpcWindow>()))
            .Returns(async () =>
            {
                if (Interlocked.Increment(ref openCount) == 1)
                {
                    firstOpenEntered.TrySetResult();
                    await releaseFirstOpen.Task.ConfigureAwait(false);
                }
            });

        var firstTalk = new TalkNpcAction().TalkToNpcAsync(player, npc).AsTask();
        await firstOpenEntered.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        await new CloseNpcDialogAction().CloseNpcDialogAsync(player).ConfigureAwait(false);
        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);

        var reopenedSession = player.DialogSession;
        releaseFirstOpen.SetResult();
        await firstTalk.ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(reopenedSession, Is.Not.Null);
            Assert.That(reopenedSession!.HasEnded, Is.False);
            Assert.That(player.DialogSession, Is.SameAs(reopenedSession));
            Assert.That(player.OpenedNpc, Is.SameAs(npc));
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.NpcDialogOpened));
        });

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMerchantStoreItemListPlugIn>()!)
            .Verify(p => p.ShowMerchantStoreItemListAsync(It.IsAny<ICollection<MUnique.OpenMU.DataModel.Entities.Item>>(), It.IsAny<StoreKind>()), Times.Once);
    }

    /// <summary>
    /// Verifies that a delayed talk plugin continuation does not send its fallback message
    /// or reset the player state after the dialog was closed and the same NPC was reopened.
    /// </summary>
    [Test]
    public async ValueTask DelayedTalkPlugInDoesNotResetStateAfterCloseAndReopenAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callCount = 0;

        DelayedTalkPlugIn.Handler = async (_, _, args) =>
        {
            if (Interlocked.Increment(ref callCount) == 1)
            {
                firstEntered.TrySetResult();
                await releaseFirst.Task.ConfigureAwait(false);
                args.HasBeenHandled = false;
            }
            else
            {
                args.HasBeenHandled = true;
                args.LeavesDialogOpen = true;
            }
        };

        try
        {
            gameContext.PlugInManager.RegisterPlugIn<IPlayerTalkToNpcPlugIn, DelayedTalkPlugIn>();

            var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
            var npc = CreatePlainNpc();

            var firstTalk = new TalkNpcAction().TalkToNpcAsync(player, npc).AsTask();
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

            await new CloseNpcDialogAction().CloseNpcDialogAsync(player).ConfigureAwait(false);
            await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);

            var reopenedSession = player.DialogSession;
            releaseFirst.SetResult();
            await firstTalk.ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(player.DialogSession, Is.SameAs(reopenedSession));
                Assert.That(player.OpenedNpc, Is.SameAs(npc));
                Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.NpcDialogOpened));
            });

            Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
                .Verify(p => p.ShowMessageAsync(It.IsAny<string>(), It.IsAny<MessageType>()), Times.Never);
        }
        finally
        {
            DelayedTalkPlugIn.Handler = null;
        }
    }

    /// <summary>
    /// Verifies that a dead player cannot open an NPC dialog.
    /// </summary>
    [Test]
    public async ValueTask DeadPlayerCannotOpenNpcDialogAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.IsAlive = false;
        var npc = CreateMerchantNpc();

        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.DialogSession, Is.Null);
            Assert.That(player.OpenedNpc, Is.Null);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        });
    }

    /// <summary>
    /// Verifies that a real death (<see cref="Player.KillInstantlyAsync"/>) during a non-advancing
    /// merchant dialog stops deferred store-item output.
    /// </summary>
    [Test]
    public async ValueTask TalkNpc075MerchantDialogDoesNotShowStoreItemsAfterRealDeathAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreateMerchantNpc();

        var openEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseOpen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IOpenNpcWindowPlugIn>()!)
            .Setup(p => p.OpenNpcWindowAsync(It.IsAny<NpcWindow>()))
            .Returns(async () =>
            {
                openEntered.TrySetResult();
                await releaseOpen.Task.ConfigureAwait(false);
            });

        var talkTask = new TalkNpcAction075().TalkToNpcAsync(player, npc).AsTask();
        await openEntered.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        await player.KillInstantlyAsync().ConfigureAwait(false);
        releaseOpen.SetResult();
        await talkTask.ConfigureAwait(false);

        Assert.That(player.IsAlive, Is.False);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMerchantStoreItemListPlugIn>()!)
            .Verify(p => p.ShowMerchantStoreItemListAsync(It.IsAny<ICollection<MUnique.OpenMU.DataModel.Entities.Item>>(), It.IsAny<StoreKind>()), Times.Never);
    }

    /// <summary>
    /// Verifies that closing a merchant dialog while its window output is still in flight
    /// stops the store-item output and leaves the player in <see cref="PlayerState.EnteredWorld"/>.
    /// </summary>
    [Test]
    public async ValueTask MerchantDialogClosedWhileOpeningDoesNotShowStoreItemsAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreateMerchantNpc();

        var openEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseOpen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IOpenNpcWindowPlugIn>()!)
            .Setup(p => p.OpenNpcWindowAsync(It.IsAny<NpcWindow>()))
            .Returns(async () =>
            {
                openEntered.TrySetResult();
                await releaseOpen.Task.ConfigureAwait(false);
            });

        var talkTask = new TalkNpcAction().TalkToNpcAsync(player, npc).AsTask();
        await openEntered.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        await new CloseNpcDialogAction().CloseNpcDialogAsync(player).ConfigureAwait(false);
        releaseOpen.SetResult();
        await talkTask.ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.DialogSession, Is.Null);
            Assert.That(player.OpenedNpc, Is.Null);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        });

        Mock.Get(player.ViewPlugIns.GetPlugIn<INpcDialogClosedPlugIn>()!)
            .Verify(p => p.DialogClosedAsync(npc.Definition), Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMerchantStoreItemListPlugIn>()!)
            .Verify(p => p.ShowMerchantStoreItemListAsync(It.IsAny<ICollection<MUnique.OpenMU.DataModel.Entities.Item>>(), It.IsAny<StoreKind>()), Times.Never);
    }

    /// <summary>
    /// Verifies that a plain NPC which leaves nothing open ends the session, returns to
    /// <see cref="PlayerState.EnteredWorld"/> and clears <see cref="Player.OpenedNpc"/>.
    /// </summary>
    [Test]
    public async ValueTask UnhandledPlainNpcEndsSessionAndClearsOpenedNpcAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreatePlainNpc();

        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.DialogSession, Is.Null);
            Assert.That(player.OpenedNpc, Is.Null);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        });
    }

    /// <summary>
    /// Verifies that a player in a merchant dialog of the base action - not the 075 variant -
    /// can die and leaves the dialog state.
    /// </summary>
    [Test]
    public async ValueTask KilledPlayerInMerchantDialogDiesAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreateMerchantNpc();

        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);
        Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.NpcDialogOpened));

        await player.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.IsAlive, Is.False);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(player.DialogSession, Is.Null);
            Assert.That(player.OpenedNpc, Is.Null);
        });
    }

    /// <summary>
    /// Verifies that a player who dies while a dialog is open reaches <see cref="PlayerState.Dead"/>,
    /// and that the death ends the dialog.
    /// </summary>
    [Test]
    public async ValueTask KilledPlayerInNpcDialogDiesAndItsDialogEndsAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        DelayedTalkPlugIn.Handler = (_, _, args) =>
        {
            args.HasBeenHandled = true;
            args.LeavesDialogOpen = true;
            return ValueTask.CompletedTask;
        };

        try
        {
            gameContext.PlugInManager.RegisterPlugIn<IPlayerTalkToNpcPlugIn, DelayedTalkPlugIn>();
            var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
            var npc = CreatePlainNpc();

            await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.NpcDialogOpened));

            await player.KillInstantlyAsync().ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(player.IsAlive, Is.False);
                Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
                Assert.That(player.DialogSession, Is.Null);
                Assert.That(player.OpenedNpc, Is.Null);
            });
        }
        finally
        {
            DelayedTalkPlugIn.Handler = null;
        }
    }

    /// <summary>
    /// Verifies that a crafting dialog returns the leftovers of an earlier one, takes a backup,
    /// tells the client about the changed inventory, and clears the backup when it is closed.
    /// </summary>
    [Test]
    public async ValueTask CraftingDialogReturnsLeftoversAndKeepsBackupUntilClosedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreateCraftingNpc();
        var leftover = new BasicModel.Item
        {
            ItemSlot = 0,
            Definition = new BasicModel.ItemDefinition { Width = 1, Height = 1 },
        };
        Assert.That(await player.TemporaryStorage!.AddItemAsync(leftover).ConfigureAwait(false), Is.True);

        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.TemporaryStorage!.Items, Is.Empty);
            Assert.That(player.Inventory!.Items, Does.Contain(leftover));
            Assert.That(player.BackupInventory, Is.Not.Null);
        });

        Mock.Get(player.ViewPlugIns.GetPlugIn<IUpdateInventoryListPlugIn>()!)
            .Verify(p => p.UpdateInventoryListAsync(), Times.AtLeastOnce);

        await new CloseNpcDialogAction().CloseNpcDialogAsync(player).ConfigureAwait(false);

        Assert.That(player.BackupInventory, Is.Null);
    }

    /// <summary>
    /// Verifies that removing a player from the game ends and clears any active <see cref="DialogSession"/>.
    /// </summary>
    [Test]
    public async ValueTask RemoveFromGameEndsDialogSessionAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreateMerchantNpc();

        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);
        var session = player.DialogSession;
        Assert.That(session, Is.Not.Null);

        await player.RemoveFromGameAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(session!.HasEnded, Is.True);
            Assert.That(player.DialogSession, Is.Null);
            Assert.That(player.OpenedNpc, Is.Null);
        });
    }

    /// <summary>
    /// Verifies that a stale completion of an earlier dialog session cannot close a newer dialog.
    /// </summary>
    [Test]
    public async ValueTask StaleSessionCompletionDoesNotCloseNewerDialogAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var npc = CreateMerchantNpc();

        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);
        var firstSession = player.DialogSession!;
        await new CloseNpcDialogAction().CloseNpcDialogAsync(player).ConfigureAwait(false);

        await new TalkNpcAction().TalkToNpcAsync(player, npc).ConfigureAwait(false);
        var secondSession = player.DialogSession!;

        await firstSession.CompleteAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(secondSession.HasEnded, Is.False);
            Assert.That(player.DialogSession, Is.SameAs(secondSession));
            Assert.That(player.OpenedNpc, Is.SameAs(npc));
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.NpcDialogOpened));
        });
    }

    private static NonPlayerCharacter CreateMerchantNpc()
    {
        var store = new BasicModel.ItemStorage();
        store.Items.Add(new BasicModel.Item
        {
            ItemSlot = 0,
            Definition = new BasicModel.ItemDefinition { Width = 1, Height = 1 },
        });

        var definition = new BasicModel.MonsterDefinition
        {
            Number = 251,
            Designation = "Hanzo",
            NpcWindow = NpcWindow.Merchant,
            MerchantStore = store,
        };
        var map = new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8);
        return new NonPlayerCharacter(new MonsterSpawnArea(), definition, map);
    }

    private static NonPlayerCharacter CreatePlainNpc()
    {
        var definition = new BasicModel.MonsterDefinition
        {
            Number = 250,
            Designation = "PlainNpc",
            NpcWindow = NpcWindow.Undefined,
        };
        var map = new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8);
        return new NonPlayerCharacter(new MonsterSpawnArea(), definition, map);
    }

    private static NonPlayerCharacter CreateCraftingNpc()
    {
        var definition = new BasicModel.MonsterDefinition
        {
            Number = 253,
            Designation = "ChaosGoblin",
            NpcWindow = NpcWindow.ChaosMachine,
        };
        definition.ItemCraftings.Add(new BasicModel.ItemCrafting { Number = 1 });
        var map = new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8);
        return new NonPlayerCharacter(new MonsterSpawnArea(), definition, map);
    }

    [System.Runtime.InteropServices.Guid("7A91E4D2-3B8C-4F1E-9A2D-5C6B7E8F9012")]
    private sealed class DelayedTalkPlugIn : IPlayerTalkToNpcPlugIn
    {
        public static Func<Player, NonPlayerCharacter, NpcTalkEventArgs, ValueTask>? Handler { get; set; }

        public ValueTask PlayerTalksToNpcAsync(Player player, NonPlayerCharacter npc, NpcTalkEventArgs eventArgs)
        {
            return Handler?.Invoke(player, npc, eventArgs) ?? ValueTask.CompletedTask;
        }
    }
}
