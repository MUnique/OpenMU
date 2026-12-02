// <copyright file="Season6ClassQuestScenarioTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.QuestScenarios;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Quests;
using MUnique.OpenMU.GameServer.MessageHandler.Quests;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using LegacyQuestState = MUnique.OpenMU.Network.Packets.LegacyQuestState;

/// <summary>
/// Plays the class quests of season 6 at Sebina the Priestess, from the start of a quest to its rewards.
/// </summary>
[TestFixture]
public class Season6ClassQuestScenarioTests
{
    private const short SebinaThePriestess = 235;
    private const short CursedWizard = 34;
    private const short DeathKnight = 40;
    private const byte QuestItemGroup = 14;
    private const short ScrollOfEmperor = 23;
    private const short BrokenSword = 24;
    private const byte FindTheScrollOfEmperor = 0;
    private const byte TreasuresOfMu = 1;
    private const int ScrollOfEmperorPrice = 1_000_000;
    private const int TreasuresOfMuPrice = 2_000_000;
    private const int InitialMoney = ScrollOfEmperorPrice + TreasuresOfMuPrice;

    /// <summary>
    /// The maximum kills until a quest item drops. The chance is 0.1 % per kill in the season 6 data; with the
    /// default seed and the data at the time of writing, the scroll dropped at the 1151st kill and the broken sword at the 283rd.
    /// </summary>
    private const int MaximumKills = 10_000;

    /// <summary>
    /// A dark knight finds the scroll of emperor and the broken sword, and becomes a blade knight.
    /// </summary>
    [Test]
    public async ValueTask DarkKnightBecomesBladeKnightAsync()
    {
        await using var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.DarkKnight, 150, PrepareHunter).ConfigureAwait(false);

        // Find the Scroll of Emperor
        var sebina = await scenario.TalkToNpcAsync(SebinaThePriestess).ConfigureAwait(false);
        Assert.That(scenario.Player.OpenedNpc, Is.SameAs(sebina));
        scenario.ClearSentPackets();
        await scenario.SetLegacyQuestStateAsync(FindTheScrollOfEmperor, LegacyQuestState.Active).ConfigureAwait(false);
        Assert.That(GetActiveLegacyQuest(scenario)?.Number, Is.EqualTo(FindTheScrollOfEmperor));
        Assert.That(scenario.Player.Money, Is.EqualTo(InitialMoney - ScrollOfEmperorPrice));
        Assert.That(GetQuestStateResponses(scenario).Select(p => p.QuestIndex), Is.EqualTo(new[] { FindTheScrollOfEmperor }));
        await scenario.CloseNpcDialogAsync().ConfigureAwait(false);

        var scroll = await scenario.KillUntilItemDropsAsync(CursedWizard, QuestItemGroup, ScrollOfEmperor, MaximumKills).ConfigureAwait(false);
        await scenario.PickUpAsync(scroll).ConfigureAwait(false);
        Assert.That(scenario.HasItem(QuestItemGroup, ScrollOfEmperor), Is.True);

        await scenario.TalkToNpcAsync(SebinaThePriestess).ConfigureAwait(false);
        var levelUpPoints = scenario.Character.LevelUpPoints;
        await scenario.SetLegacyQuestStateAsync(FindTheScrollOfEmperor, LegacyQuestState.Active).ConfigureAwait(false);
        Assert.That(GetActiveLegacyQuest(scenario), Is.Null);
        Assert.That(scenario.Player.GetQuestState(QuestConstants.LegacyQuestGroup)?.LastFinishedQuest?.Number, Is.EqualTo(FindTheScrollOfEmperor));
        Assert.That(scenario.HasItem(QuestItemGroup, ScrollOfEmperor), Is.False);
        Assert.That(scenario.Character.LevelUpPoints, Is.EqualTo(levelUpPoints + 10));

        // Treasures of MU
        scenario.ClearSentPackets();
        await scenario.SetLegacyQuestStateAsync(TreasuresOfMu, LegacyQuestState.Active).ConfigureAwait(false);
        Assert.That(GetActiveLegacyQuest(scenario)?.Number, Is.EqualTo(TreasuresOfMu));
        Assert.That(scenario.Player.Money, Is.EqualTo(InitialMoney - ScrollOfEmperorPrice - TreasuresOfMuPrice));
        Assert.That(GetQuestStateResponses(scenario).Select(p => p.QuestIndex), Is.EqualTo(new[] { TreasuresOfMu }));
        await scenario.CloseNpcDialogAsync().ConfigureAwait(false);

        var brokenSword = await scenario.KillUntilItemDropsAsync(DeathKnight, QuestItemGroup, BrokenSword, MaximumKills).ConfigureAwait(false);
        await scenario.PickUpAsync(brokenSword).ConfigureAwait(false);
        Assert.That(scenario.HasItem(QuestItemGroup, BrokenSword), Is.True);

        await scenario.TalkToNpcAsync(SebinaThePriestess).ConfigureAwait(false);
        scenario.ClearSentPackets();
        levelUpPoints = scenario.Character.LevelUpPoints;
        await scenario.SetLegacyQuestStateAsync(TreasuresOfMu, LegacyQuestState.Active).ConfigureAwait(false);
        Assert.That(scenario.Character.CharacterClass?.Number, Is.EqualTo((byte)CharacterClassNumber.BladeKnight));
        Assert.That(scenario.Character.LevelUpPoints, Is.EqualTo(levelUpPoints + 10));
        Assert.That(scenario.HasItem(QuestItemGroup, BrokenSword), Is.False);
        var rewards = GetQuestRewards(scenario).Select(p => p.Reward).ToList();
        Assert.That(rewards, Does.Contain(LegacyQuestReward.QuestRewardType.LevelUpPoints));
        Assert.That(rewards, Does.Contain(LegacyQuestReward.QuestRewardType.CharacterEvolutionFirstToSecond));
    }

    /// <summary>
    /// A dark knight below level 150 can't start the quests of Sebina, and pays nothing.
    /// </summary>
    [Test]
    public async ValueTask DarkKnightBelowTheLevelCantStartAsync()
    {
        await using var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.DarkKnight, 149, PrepareHunter).ConfigureAwait(false);

        await AssertQuestDoesNotStartAsync(scenario).ConfigureAwait(false);
    }

    /// <summary>
    /// A magic gladiator has no quests at Sebina, and pays nothing.
    /// </summary>
    [Test]
    public async ValueTask MagicGladiatorCantStartAsync()
    {
        await using var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.MagicGladiator, 220, PrepareHunter).ConfigureAwait(false);

        await AssertQuestDoesNotStartAsync(scenario).ConfigureAwait(false);
    }

    private static async ValueTask AssertQuestDoesNotStartAsync(QuestScenario scenario)
    {
        var sebina = await scenario.TalkToNpcAsync(SebinaThePriestess).ConfigureAwait(false);
        Assert.That(GetNpcMessages(scenario).Select(p => p.ObjectId), Is.EqualTo(new[] { sebina.Id }), "Sebina answers that she has no quest for the character.");
        Assert.That(scenario.Player.OpenedNpc, Is.Null, "Sebina closes her dialog.");
        scenario.ClearSentPackets();
        await scenario.SetLegacyQuestStateAsync(FindTheScrollOfEmperor, LegacyQuestState.Active).ConfigureAwait(false);

        Assert.That(GetActiveLegacyQuest(scenario), Is.Null);
        Assert.That(scenario.Player.Money, Is.EqualTo(InitialMoney));
        Assert.That(GetQuestStateResponses(scenario), Is.Empty);
    }

    /// <summary>
    /// Gives the character the money for both quests and the strength to kill the monsters with a few hits.
    /// </summary>
    private static void PrepareHunter(Character character)
    {
        character.Inventory!.Money = InitialMoney;
        character.Attributes.First(a => a.Definition == Stats.BaseStrength).Value = 2000;
    }

    private static DataModel.Configuration.Quests.QuestDefinition? GetActiveLegacyQuest(QuestScenario scenario)
    {
        return scenario.Player.GetQuestState(QuestConstants.LegacyQuestGroup)?.ActiveQuest;
    }

    private static List<LegacySetQuestStateResponse> GetQuestStateResponses(QuestScenario scenario)
    {
        return scenario.GetSentPackets(LegacySetQuestStateResponse.HeaderType, LegacySetQuestStateResponse.Code)
            .Select(p => (LegacySetQuestStateResponse)p.AsMemory())
            .ToList();
    }

    private static List<ObjectMessage> GetNpcMessages(QuestScenario scenario)
    {
        return scenario.GetSentPackets(ObjectMessage.HeaderType, ObjectMessage.Code)
            .Select(p => (ObjectMessage)p.AsMemory())
            .ToList();
    }

    private static List<LegacyQuestReward> GetQuestRewards(QuestScenario scenario)
    {
        return scenario.GetSentPackets(LegacyQuestReward.HeaderType, LegacyQuestReward.Code)
            .Select(p => (LegacyQuestReward)p.AsMemory())
            .ToList();
    }
}
