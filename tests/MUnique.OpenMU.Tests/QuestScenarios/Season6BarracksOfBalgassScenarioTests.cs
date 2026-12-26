// <copyright file="Season6BarracksOfBalgassScenarioTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.QuestScenarios;

using System.Globalization;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameServer.MessageHandler.Quests;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;

/// <summary>
/// Enters the Barracks of Balgass through the Werewolf Quarrel in Crywolf, as required by the quests to the third class.
/// </summary>
[TestFixture]
public class Season6BarracksOfBalgassScenarioTests
{
    private const short WerewolfQuarrel = 407;
    private const short PotionGirlAmy = 253;
    private const short BarracksOfBalgass = 41;
    private const byte InfiltrationOfBarracks = 5;
    private const byte IntoTheDarknessZone = 6;
    private const int EntrancePrice = 3_000_000;
    private const int InitialMoney = 10_000_000;

    /// <summary>
    /// A player with an active quest talks to the werewolf, pays the price and enters the barracks.
    /// </summary>
    /// <param name="questNumber">The number of the active quest.</param>
    [TestCase(InfiltrationOfBarracks)]
    [TestCase(IntoTheDarknessZone)]
    public async ValueTask EntersWithActiveQuestAsync(byte questNumber)
    {
        await using var scenario = await CreateScenarioAsync(questNumber, InitialMoney).ConfigureAwait(false);
        scenario.ClearSentPackets();

        var werewolf = await scenario.TalkToNpcAsync(WerewolfQuarrel).ConfigureAwait(false);
        Assert.That(scenario.Player.OpenedNpc, Is.SameAs(werewolf));
        Assert.That(GetServerMessages(scenario), Has.None.Contains(WerewolfQuarrel.ToString(CultureInfo.InvariantCulture)), "The client opens the dialog, so there is nothing to report.");

        await RequestEntranceAsync(scenario).ConfigureAwait(false);

        Assert.That(scenario.Player.CurrentMap?.Definition.Number, Is.EqualTo(BarracksOfBalgass));
        Assert.That(scenario.Player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        Assert.That(scenario.Player.Money, Is.EqualTo(InitialMoney - EntrancePrice));
    }

    /// <summary>
    /// A player without an active quest or without enough money can't enter, and doesn't pay.
    /// </summary>
    /// <param name="questNumber">The number of the active quest, if any.</param>
    /// <param name="money">The money of the player.</param>
    [TestCase(null, InitialMoney)]
    [TestCase(InfiltrationOfBarracks, EntrancePrice - 1)]
    public async ValueTask DoesNotEnterWithoutQuestOrMoneyAsync(byte? questNumber, int money)
    {
        await using var scenario = await CreateScenarioAsync(questNumber, money).ConfigureAwait(false);
        await scenario.TalkToNpcAsync(WerewolfQuarrel).ConfigureAwait(false);
        var map = scenario.Player.CurrentMap;

        await RequestEntranceAsync(scenario).ConfigureAwait(false);

        Assert.That(scenario.Player.CurrentMap, Is.SameAs(map));
        Assert.That(scenario.Player.Money, Is.EqualTo(money));
    }

    /// <summary>
    /// The client doesn't send a close request when the player cancels the dialog of the werewolf.
    /// The player can talk to another NPC anyway, without changing the map in between.
    /// </summary>
    [Test]
    public async ValueTask CanTalkToOtherNpcAfterCancellingAsync()
    {
        await using var scenario = await CreateScenarioAsync(InfiltrationOfBarracks, InitialMoney).ConfigureAwait(false);
        var player = scenario.Player;
        await scenario.TalkToNpcAsync(WerewolfQuarrel).ConfigureAwait(false);

        var amy = new NonPlayerCharacter(new MonsterSpawnArea(), scenario.Configuration.Monsters.Single(m => m.Number == PotionGirlAmy), player.CurrentMap!);
        await new TalkNpcAction().TalkToNpcAsync(player, amy).ConfigureAwait(false);
        Assert.That(player.OpenedNpc, Is.SameAs(amy));
        Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.NpcDialogOpened));

        await scenario.CloseNpcDialogAsync().ConfigureAwait(false);
        Assert.That(player.OpenedNpc, Is.Null);
        Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
    }

    private static async ValueTask<QuestScenario> CreateScenarioAsync(byte? questNumber, int money)
    {
        var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.BladeKnight, 400, character => character.Inventory!.Money = money).ConfigureAwait(false);

        // The scenario doesn't load the custom configurations of the plugins, so the NPC is configured here, like in a new database.
        var plugIn = new WerewolfQuarrelTalkPlugIn();
        plugIn.Configuration = plugIn.CreateDefaultConfig(scenario.Configuration);
        scenario.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IPlayerTalkToNpcPlugIn>(plugIn);

        // Start at a walkable point. The random one after entering the game may not be walkable.
        await scenario.WarpToAsync(scenario.Configuration.Maps.Single(m => m.Number == 0 && m.Discriminator == 0), 140, 125).ConfigureAwait(false);

        if (questNumber is not null)
        {
            var questState = scenario.Player.PersistenceContext.CreateNew<CharacterQuestState>();
            questState.Group = QuestConstants.LegacyQuestGroup;
            questState.ActiveQuest = scenario.Configuration.Monsters.SelectMany(m => m.Quests)
                .First(q => q.Group == QuestConstants.LegacyQuestGroup && q.Number == questNumber);
            scenario.Character.QuestStates.Add(questState);
        }

        return scenario;
    }

    private static async ValueTask RequestEntranceAsync(QuestScenario scenario)
    {
        var request = new byte[EnterOnWerewolfRequest.Length];
        _ = new EnterOnWerewolfRequest(request);
        await scenario.SendAsync(request).ConfigureAwait(false);

        if (scenario.Player.PlayerState.CurrentState == PlayerState.ChangingMap)
        {
            var ready = new byte[ClientReadyAfterMapChange.Length];
            _ = new ClientReadyAfterMapChange(ready);
            await scenario.SendAsync(ready).ConfigureAwait(false);
        }
    }

    private static List<string> GetServerMessages(QuestScenario scenario)
    {
        return scenario.GetSentPackets(ServerMessage.HeaderType, ServerMessage.Code)
            .Select(p => ((ServerMessage)p.AsMemory()).Message)
            .ToList();
    }
}
