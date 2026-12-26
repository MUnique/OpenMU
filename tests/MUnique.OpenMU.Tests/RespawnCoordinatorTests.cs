// <copyright file="RespawnCoordinatorTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Character;
using MUnique.OpenMU.GameLogic.PlayerActions.Party;
using MUnique.OpenMU.GameLogic.PlayerActions.Trade;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.GameLogic.Views.Trade;
using MUnique.OpenMU.GameLogic.Views.World;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for <see cref="RespawnCoordinator"/>, <see cref="LifeToken"/>,
/// <see cref="IInteractionParticipant"/>, and forced placement.
/// </summary>
[TestFixture]
public class RespawnCoordinatorTests
{
    /// <summary>
    /// Verifies that dying while a trade is open cancels the trade, restores items to both
    /// participants, and transitions the dying player to <see cref="PlayerState.Dead"/>.
    /// </summary>
    [Test]
    public async ValueTask DeathDuringTradeCancelsTradeRestoresItemsAndEntersDeadAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var dyingPlayer = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var partner = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);

        var item = CreateItem();
        await dyingPlayer.Inventory!.AddItemAsync(item).ConfigureAwait(false);

        Assert.That(await new TradeRequestAction().RequestTradeAsync(dyingPlayer, partner).ConfigureAwait(false), Is.True);
        await new TradeAcceptAction().HandleTradeAcceptAsync(partner, true).ConfigureAwait(false);
        Assert.That(dyingPlayer.TradeSession, Is.Not.Null);

        await dyingPlayer.Inventory.RemoveItemAsync(item).ConfigureAwait(false);
        await dyingPlayer.TemporaryStorage!.AddItemAsync(item).ConfigureAwait(false);
        Assert.That(dyingPlayer.PlayerState.CurrentState, Is.EqualTo(PlayerState.TradeOpened));

        await dyingPlayer.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(dyingPlayer.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(dyingPlayer.IsAlive, Is.False);
            Assert.That(dyingPlayer.TradeSession, Is.Null);
            Assert.That(partner.TradeSession, Is.Null);
            Assert.That(partner.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
            Assert.That(dyingPlayer.Inventory.Items, Does.Contain(item));
            Assert.That(dyingPlayer.TemporaryStorage.Items, Is.Empty);
        });

        Mock.Get(dyingPlayer.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(p => p.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
        Mock.Get(partner.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(p => p.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
    }

    /// <summary>
    /// Verifies that dying while a crafting NPC dialog is open closes the dialog, returns
    /// temporary storage items to the inventory, clears the backup, and enters <see cref="PlayerState.Dead"/>.
    /// </summary>
    [Test]
    public async ValueTask DeathDuringCraftingDialogReturnsItemsAndEntersDeadAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var ingredient = CreateItem();
        await player.Inventory!.AddItemAsync(ingredient).ConfigureAwait(false);

        var craftingNpc = CreateCraftingNpc();
        await new TalkNpcAction().TalkToNpcAsync(player, craftingNpc).ConfigureAwait(false);
        var session = player.DialogSession;
        Assert.That(session, Is.Not.Null);

        await player.Inventory.RemoveItemAsync(ingredient).ConfigureAwait(false);
        await player.TemporaryStorage!.AddItemAsync(ingredient).ConfigureAwait(false);

        await player.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(player.IsAlive, Is.False);
            Assert.That(session!.HasEnded, Is.True);
            Assert.That(player.DialogSession, Is.Null);
            Assert.That(player.OpenedNpc, Is.Null);
            Assert.That(player.BackupInventory, Is.Null);
            Assert.That(player.Inventory.Items, Does.Contain(ingredient));
            Assert.That(player.TemporaryStorage.Items, Is.Empty);
        });

        Mock.Get(player.ViewPlugIns.GetPlugIn<INpcDialogClosedPlugIn>()!)
            .Verify(p => p.DialogClosedAsync(craftingNpc.Definition), Times.Once);
    }

    /// <summary>
    /// Verifies that dying while a party invitation is pending clears the invitation
    /// and transitions the dying player to <see cref="PlayerState.Dead"/>.
    /// </summary>
    [Test]
    public async ValueTask DeathDuringPartyRequestClearsInvitationAndEntersDeadAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var requester = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var recipient = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        requester.Observers.Add(recipient);

        await new PartyRequestAction().HandlePartyRequestAsync(requester, recipient).ConfigureAwait(false);
        Assert.That(recipient.PlayerState.CurrentState, Is.EqualTo(PlayerState.PartyRequest));

        await recipient.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(recipient.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(recipient.IsAlive, Is.False);
            Assert.That(recipient.LastPartyRequester, Is.Null);
        });
    }

    /// <summary>
    /// Verifies that a trade cannot finish and exchange items when one trader's death is already owned.
    /// </summary>
    [Test]
    public async ValueTask ReservedDeathPreventsTradeFinishAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var playerA = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var playerB = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);

        var itemA = CreateItem();
        await playerA.Inventory!.AddItemAsync(itemA).ConfigureAwait(false);

        Assert.That(await new TradeRequestAction().RequestTradeAsync(playerA, playerB).ConfigureAwait(false), Is.True);
        await new TradeAcceptAction().HandleTradeAcceptAsync(playerB, true).ConfigureAwait(false);
        var session = playerA.TradeSession!;

        await playerA.Inventory.RemoveItemAsync(itemA).ConfigureAwait(false);
        await playerA.TemporaryStorage!.AddItemAsync(itemA).ConfigureAwait(false);

        await playerA.PlayerState.TryAdvanceToAsync(PlayerState.TradeButtonPressed).ConfigureAwait(false);
        await playerB.PlayerState.TryAdvanceToAsync(PlayerState.TradeButtonPressed).ConfigureAwait(false);

        // Reserve lethal ownership on playerA before finishing the trade.
        playerA.Vitals.Kill();
        var result = await session.TryFinishAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(TradeResult.Cancelled));
            Assert.That(playerA.Inventory.Items, Does.Contain(itemA));
            Assert.That(playerB.Inventory!.Items, Is.Empty);
            Assert.That(playerA.TradeSession, Is.Null);
            Assert.That(playerB.TradeSession, Is.Null);
        });
    }

    /// <summary>
    /// Verifies that logging out while a respawn timer is pending cancels the timer
    /// and relocates the character to the safezone.
    /// </summary>
    [Test]
    public async ValueTask LogoutDuringPendingRespawnCancelsRespawnAndRelocatesToSafezoneAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var map = player.CurrentMap!;
        var safeGate = new ExitGate
        {
            Map = map.Definition,
            IsSpawnGate = true,
            X1 = 10,
            X2 = 10,
            Y1 = 10,
            Y2 = 10,
        };
        map.Definition.ExitGates.Add(safeGate);
        player.SelectedCharacter!.PositionX = 200;
        player.SelectedCharacter.PositionY = 200;

        await player.KillInstantlyAsync().ConfigureAwait(false);
        Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));

        await player.RemoveFromGameAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.IsAlive, Is.False);
            Assert.That(player.SelectedCharacter, Is.Null);
            Assert.That(player.CurrentMap, Is.Null);
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.Alive));
        });
    }

    /// <summary>
    /// Verifies that a failing interaction participant is isolated: the remaining cleanup runs and
    /// the player still enters <see cref="PlayerState.Dead"/> instead of staying at zero health.
    /// </summary>
    [Test]
    public async ValueTask FailingParticipantDoesNotPreventDeathAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.PartyRequest).ConfigureAwait(false);
        player.RegisterInteractionParticipant(new ThrowingParticipant());

        await player.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(player.IsAlive, Is.False);
        });
    }

    /// <summary>
    /// Verifies that a participant which leaves its interaction state untouched does not keep the
    /// player from dying; the coordinator forces the state transition instead.
    /// </summary>
    [Test]
    public async ValueTask ParticipantWhichDoesNotClearItsStateStillAllowsDeathAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.PartyRequest).ConfigureAwait(false);
        var participant = new NoOpParticipant();
        player.RegisterInteractionParticipant(participant);

        await player.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(participant.ReceivedReason, Is.EqualTo(InteractionInterruption.Death), "The participant has to know why it was interrupted.");
        });
    }

    /// <summary>
    /// Verifies that the death of the requesting player cancels the invitation which is still pending
    /// on the recipient.
    /// </summary>
    [Test]
    public async ValueTask RequesterDeathCancelsPendingPartyInvitationAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var requester = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var recipient = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        requester.Observers.Add(recipient);

        await new PartyRequestAction().HandlePartyRequestAsync(requester, recipient).ConfigureAwait(false);
        Assert.That(recipient.PlayerState.CurrentState, Is.EqualTo(PlayerState.PartyRequest));

        await requester.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(recipient.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
            Assert.That(recipient.LastPartyRequester, Is.Null);
            Assert.That(recipient.PendingPartyInvitation, Is.Null);
        });
    }

    /// <summary>
    /// Verifies that the respawn timer actually brings a dead player back to life.
    /// </summary>
    [Test]
    public async ValueTask DeathRespawnsAfterDelayAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var map = player.CurrentMap!;
        map.Definition.ExitGates.Add(new ExitGate
        {
            Map = map.Definition,
            IsSpawnGate = true,
            X1 = 10,
            X2 = 10,
            Y1 = 10,
            Y2 = 10,
        });

        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IAttackableGotKilledPlugIn>(new RespawnAfterDeathPlugIn());
        await player.KillInstantlyAsync().ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.Dead));
        });

        await Task.Delay(TimeSpan.FromSeconds(4)).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.IsAlive, Is.True);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.Alive));
        });
    }

    /// <summary>
    /// Verifies that a forced respawn of a dead player starts its next life instead of clearing the
    /// pending death and leaving the character dead at the destination gate.
    /// </summary>
    [Test]
    public async ValueTask ForceRespawnOfDeadPlayerStartsNextLifeAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var map = player.CurrentMap!;
        var gate = new ExitGate
        {
            Map = map.Definition,
            X1 = 10,
            X2 = 10,
            Y1 = 10,
            Y2 = 10,
        };

        await player.KillInstantlyAsync().ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.Dead));
        });

        var placed = await player.RespawnAtAsync(gate).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(placed, Is.True);
            Assert.That(player.IsAlive, Is.True);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.Alive));
            Assert.That(player.SelectedCharacter!.PositionX, Is.EqualTo(10));
            Assert.That(player.SelectedCharacter.PositionY, Is.EqualTo(10));
        });
    }

    /// <summary>
    /// Verifies that the life which a respawn starts accepts a normal hit again: the death of the
    /// previous life does not block it.
    /// </summary>
    [Test]
    public async ValueTask HitAfterRespawnIsAcceptedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var map = player.CurrentMap!;
        map.Definition.BattleZone = new BattleZoneDefinition();
        var gate = new ExitGate
        {
            Map = map.Definition,
            X1 = 10,
            X2 = 10,
            Y1 = 10,
            Y2 = 10,
        };

        await player.KillInstantlyAsync().ConfigureAwait(false);
        Assert.That(await player.RespawnAtAsync(gate).ConfigureAwait(false), Is.True);

        // The respawn refills the shield; it's emptied here so that the hit reaches the health.
        player.Attributes![Stats.CurrentShield] = 0;
        var healthAfterRespawn = player.Attributes[Stats.CurrentHealth];

        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        attacker.Attributes!.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.AttackRatePvp);
        attacker.Attributes.AddElement(new SimpleElement(50, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
        attacker.Attributes.AddElement(new SimpleElement(50, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);

        try
        {
            var hit = await player.AttackByAsync(attacker, null, false).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(hit, Is.Not.Null, "The hit of the respawned player has to be applied.");
                Assert.That(hit!.Value.HealthDamage, Is.GreaterThan(0));
                Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(healthAfterRespawn - hit.Value.HealthDamage));
                Assert.That(player.Vitals.IsDeathOwned, Is.False);
                Assert.That(player.IsAlive, Is.True);
            });
        }
        finally
        {
            await attacker.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verifies that a placement whose context ended after its preparation still finishes the map change.
    /// That's the duel case: the duel ends while the surviving duelist is placed, so the placement which
    /// started the next life must not leave the player in <see cref="PlayerState.ChangingMap"/>.
    /// </summary>
    [Test]
    public async ValueTask PlacementWhichLostItsContextAfterPreparationFinishesTheMapChangeAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var map = player.CurrentMap!;
        var gate = new ExitGate
        {
            Map = map.Definition,
            X1 = 10,
            X2 = 10,
            Y1 = 10,
            Y2 = 10,
        };

        await player.KillInstantlyAsync().ConfigureAwait(false);

        var prepared = false;
        var plan = new ForcedPlacementPlan
        {
            // The context the placement belonged to is gone once the preparation ran.
            IsCurrent = () => !prepared,
            TryPrepare = () =>
            {
                player.Vitals.Revive();
                prepared = true;
                return true;
            },
            ClearsRespawnToken = false,
        };

        var placed = await player.RespawnWithPreparationAsync(gate, plan).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(placed, Is.True, "The map change has to finish even if the placement context ended.");
            Assert.That(player.SelectedCharacter!.PositionX, Is.EqualTo(10));
            Assert.That(player.SelectedCharacter.PositionY, Is.EqualTo(10));
        });
    }

    /// <summary>
    /// Verifies that a trade which no participant registered still tells both players that it was
    /// cancelled, e.g. when the notification was lost to a registration which ran during the death.
    /// </summary>
    [Test]
    public async ValueTask TradeWithoutRegisteredParticipantStillAnnouncesTheCancellationAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var dyingPlayer = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var partner = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);

        Assert.That(await new TradeRequestAction().RequestTradeAsync(dyingPlayer, partner).ConfigureAwait(false), Is.True);
        await new TradeAcceptAction().HandleTradeAcceptAsync(partner, true).ConfigureAwait(false);

        // The state is left to close the trade, so the participant must not be notified about the death.
        dyingPlayer.UnregisterInteractionParticipant(dyingPlayer.TradeSession!);

        await dyingPlayer.KillInstantlyAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(dyingPlayer.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(dyingPlayer.TradeSession, Is.Null);
            Assert.That(partner.TradeSession, Is.Null);
        });

        Mock.Get(dyingPlayer.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(p => p.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
        Mock.Get(partner.ViewPlugIns.GetPlugIn<ITradeFinishedPlugIn>()!)
            .Verify(p => p.TradeFinishedAsync(TradeResult.Cancelled), Times.Once);
    }

    /// <summary>
    /// Verifies that a respawn request which is deferred because the player is changing map reports
    /// that it did not place the player, and keeps the requested gate for the deferred respawn.
    /// </summary>
    [Test]
    public async ValueTask DeferredRespawnReportsFailureAndKeepsRequestedGateAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var map = player.CurrentMap!;
        var requestedGate = new ExitGate
        {
            Map = map.Definition,
            X1 = 20,
            X2 = 20,
            Y1 = 20,
            Y2 = 20,
        };

        await player.KillInstantlyAsync().ConfigureAwait(false);

        // Move the dead player into the map-change window in which the respawn is deferred.
        await map.RemoveAsync(player).ConfigureAwait(false);
        player.SetCurrentMapSilently(null);
        Assert.That(await player.PlayerState.TryAdvanceToAsync(PlayerState.ChangingMap).ConfigureAwait(false), Is.True);

        var placed = await player.RespawnAtAsync(requestedGate).ConfigureAwait(false);
        Assert.That(placed, Is.False);

        // Finishing the map change completes the deferred respawn, which must use the requested gate.
        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.IsAlive, Is.True);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.Alive));
            Assert.That(player.SelectedCharacter!.PositionX, Is.EqualTo(20));
            Assert.That(player.SelectedCharacter.PositionY, Is.EqualTo(20));
        });
    }

    /// <summary>
    /// Verifies that a lethal hit deferred while changing map completes once the player
    /// signals client readiness on arrival.
    /// </summary>
    [Test]
    public async ValueTask LethalHitDuringMapChangeCompletesOnArrivalAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var map = player.CurrentMap!;
        await map.RemoveAsync(player).ConfigureAwait(false);
        player.SetCurrentMapSilently(null);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.ChangingMap).ConfigureAwait(false);

        // KillInstantlyAsync reserves death and records pending map-change death while in ChangingMap.
        await player.KillInstantlyAsync().ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.ChangingMap));
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.DeathPending));
        });

        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(player.IsAlive, Is.False);
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.Dead));
        });
    }

    /// <summary>
    /// Verifies that a forced placement which is superseded by a logout and character reselection
    /// during the map removal leaves the new life on its map and alive.
    /// </summary>
    [Test]
    public async ValueTask ReselectionDuringMapRemovalKeepsNewLifeAliveAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var character = player.SelectedCharacter!;
        character.Name = "Placement";
        Mock.Get(player.Account!).Setup(a => a.Characters).Returns(new List<Character> { character });

        var source = player.CurrentMap!;
        var destinationDefinition = new Mock<GameMapDefinition>();
        destinationDefinition.SetupAllProperties();
        destinationDefinition.Setup(m => m.DropItemGroups).Returns(source.Definition.DropItemGroups);
        destinationDefinition.Setup(m => m.MonsterSpawns).Returns(source.Definition.MonsterSpawns);
        destinationDefinition.Setup(m => m.ExitGates).Returns(new List<ExitGate>());
        destinationDefinition.Object.Number = 1;
        destinationDefinition.Object.TerrainData = source.Definition.TerrainData;
        player.GameContext.Configuration.Maps.Add(destinationDefinition.Object);
        var gate = new ExitGate { Map = destinationDefinition.Object, X1 = 1, X2 = 1, Y1 = 1, Y2 = 1, IsSpawnGate = true };
        destinationDefinition.Object.ExitGates.Add(gate);

        var paused = 0;
        var removalStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var continueRemoval = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        source.ObjectRemoved += async args =>
        {
            if (ReferenceEquals(args.Object, player) && Interlocked.Exchange(ref paused, 1) == 0)
            {
                removalStarted.TrySetResult();
                await continueRemoval.Task.ConfigureAwait(false);
            }
        };

        var placement = Task.Run(async () => await player.RespawnAtAsync(gate).ConfigureAwait(false));
        await removalStarted.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        var previousAttributes = player.Attributes;
        await new LogoutAction().LogoutAsync(player, LogoutType.BackToCharacterSelection).ConfigureAwait(false);
        await new RequestCharacterListAction().RequestCharacterListAsync(player).ConfigureAwait(false);
        await new SelectCharacterAction().SelectCharacterAsync(player, character.Name).ConfigureAwait(false);
        Assert.That(player.Attributes, Is.Not.SameAs(previousAttributes), "The reselection has to start a new life.");

        continueRemoval.TrySetResult();
        var placed = await placement.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(placed, Is.False);
            Assert.That(player.IsAlive, Is.True);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
            Assert.That(player.SelectedCharacter, Is.SameAs(character));
            Assert.That(player.CurrentMap, Is.SameAs(source));
        });
    }

    private sealed class ThrowingParticipant : IInteractionParticipant
    {
        public ValueTask OnInteractionInterruptedAsync(InteractionInterruption reason)
        {
            throw new InvalidOperationException($"Expected failure in test. Interruption reason: {reason}.");
        }
    }

    private sealed class NoOpParticipant : IInteractionParticipant
    {
        public InteractionInterruption? ReceivedReason { get; private set; }

        public ValueTask OnInteractionInterruptedAsync(InteractionInterruption reason)
        {
            this.ReceivedReason = reason;
            return ValueTask.CompletedTask;
        }
    }

    private static Item CreateItem()
    {
        return new BasicModel.Item
        {
            Definition = new BasicModel.ItemDefinition
            {
                Number = 1,
                Group = 14,
                Width = 1,
                Height = 1,
                Durability = 1,
            },
            Durability = 1,
        };
    }

    private static NonPlayerCharacter CreateCraftingNpc()
    {
        var definition = new BasicModel.MonsterDefinition
        {
            Number = 238,
            Designation = "Chaos Goblin",
            NpcWindow = NpcWindow.ChaosMachine,
        };
        definition.ItemCraftings.Add(new BasicModel.ItemCrafting());
        var map = new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8);
        return new NonPlayerCharacter(new MonsterSpawnArea(), definition, map);
    }
}
