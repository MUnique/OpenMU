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
/// Plays the class quests of season 6 at Sebina the Priestess, Marlon and Priest Devin, from the start of a quest to its rewards.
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

    private const short Marlon = 229;
    private const short DeathRider = 306;
    private const byte SecretOfTheDarkStone = 3;
    private const int SecretOfTheDarkStonePrice = 2_000_000;
    private const short PriestDevin = 406;
    private const short DeathBeamKnight = 63;
    private const short HellMaine = 309;
    private const short PhoenixOfDarkness = 77;
    private const short BalramTraineeSoldier = 409;
    private const short DeathSpiritTraineeSoldier = 410;
    private const short SoramTraineeSoldier = 411;
    private const short DarkElfTraineeSoldier = 412;
    private const short FlameOfDeathBeamKnight = 65;
    private const short HornOfHellMaine = 66;
    private const short FeatherOfDarkPhoenix = 67;
    private const byte EvidenceOfStrength = 4;
    private const byte InfiltrationOfBarracks = 5;
    private const byte IntoTheDarknessZone = 6;
    private const int ThirdClassQuestsPrice = 5_000_000 + 7_000_000 + 10_000_000;
    private const int BarracksKills = 20;

    /// <summary>
    /// The maximum kills until a quest item drops. The chance per kill in the season 6 data is 0.1 % for the items of Sebina
    /// and 3 to 5 % for the items of Priest Devin; with the default seed and the data at the time of writing, the scroll dropped
    /// at the 1151st kill and the broken sword at the 283rd.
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
    /// A blade knight of level 220 finds the broken sword +1 for Marlon, and can use combo skills. The sword drops from a death
    /// rider, whose level 78 is the lowest one of the drop. The dark knight gains experience from the kills.
    /// </summary>
    [Test]
    public async ValueTask BladeKnightLearnsTheComboAsync()
    {
        await using var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.BladeKnight, 220, PrepareDarkStoneHunter).ConfigureAwait(false);
        var experience = scenario.Character.Experience;

        await StartAtNpcAsync(scenario, Marlon, SecretOfTheDarkStone).ConfigureAwait(false);
        var brokenSword = await scenario.KillUntilItemDropsAsync(DeathRider, QuestItemGroup, BrokenSword, MaximumKills).ConfigureAwait(false);
        Assert.That(brokenSword.Item.Level, Is.EqualTo(1));
        Assert.That(scenario.Character.Experience, Is.GreaterThan(experience));
        await scenario.PickUpAsync(brokenSword).ConfigureAwait(false);

        await CompleteAtNpcAsync(scenario, Marlon, SecretOfTheDarkStone, 0).ConfigureAwait(false);
        Assert.That(scenario.HasItem(QuestItemGroup, BrokenSword), Is.False);
        Assert.That(scenario.Player.Attributes![Stats.IsSkillComboAvailable], Is.EqualTo(1));
        Assert.That(scenario.Player.Money, Is.Zero);
    }

    /// <summary>
    /// A blade knight brings the evidence of strength, infiltrates the barracks of Balgass and enters the darkness zone,
    /// and becomes a blade master. Without entering the game again, it gains its first master levels.
    /// </summary>
    [Test]
    public async ValueTask BladeKnightBecomesBladeMasterAsync()
    {
        await using var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.BladeKnight, 400, PrepareThirdClassHunter).ConfigureAwait(false);

        // Evidence of Strength
        await StartAtNpcAsync(scenario, PriestDevin, EvidenceOfStrength).ConfigureAwait(false);
        foreach (var (monster, item) in new[] { (DeathBeamKnight, FlameOfDeathBeamKnight), (HellMaine, HornOfHellMaine), (PhoenixOfDarkness, FeatherOfDarkPhoenix) })
        {
            var drop = await scenario.KillUntilItemDropsAsync(monster, QuestItemGroup, item, MaximumKills).ConfigureAwait(false);
            await scenario.PickUpAsync(drop).ConfigureAwait(false);
            Assert.That(scenario.HasItem(QuestItemGroup, item), Is.True);
        }

        await CompleteAtNpcAsync(scenario, PriestDevin, EvidenceOfStrength, 20).ConfigureAwait(false);
        Assert.That(scenario.HasItem(QuestItemGroup, FlameOfDeathBeamKnight), Is.False);
        Assert.That(scenario.HasItem(QuestItemGroup, HornOfHellMaine), Is.False);
        Assert.That(scenario.HasItem(QuestItemGroup, FeatherOfDarkPhoenix), Is.False);

        // Infiltration of the Barracks of Balgass
        await StartAtNpcAsync(scenario, PriestDevin, InfiltrationOfBarracks).ConfigureAwait(false);
        await scenario.KillAsync(BalramTraineeSoldier, BarracksKills).ConfigureAwait(false);
        await scenario.KillAsync(DeathSpiritTraineeSoldier, BarracksKills).ConfigureAwait(false);
        await scenario.KillAsync(SoramTraineeSoldier, BarracksKills).ConfigureAwait(false);
        await CompleteAtNpcAsync(scenario, PriestDevin, InfiltrationOfBarracks, 10).ConfigureAwait(false);

        // Into the Darkness Zone
        await StartAtNpcAsync(scenario, PriestDevin, IntoTheDarknessZone).ConfigureAwait(false);
        await scenario.KillAsync(DarkElfTraineeSoldier, 1).ConfigureAwait(false);
        await CompleteAtNpcAsync(scenario, PriestDevin, IntoTheDarknessZone, 30).ConfigureAwait(false);
        Assert.That(scenario.Character.CharacterClass?.Number, Is.EqualTo((byte)CharacterClassNumber.BladeMaster));
        Assert.That(GetQuestRewards(scenario).Select(p => p.Reward), Does.Contain(LegacyQuestReward.QuestRewardType.CharacterEvolutionSecondToThird));
        Assert.That(scenario.Player.Money, Is.Zero);

        // The new blade master stays in the game, and gains one point for each of its master levels.
        var masterExperienceTable = scenario.GameContext.MasterExperienceTable;
        for (var level = 1; level <= 3; level++)
        {
            await scenario.Player.AddMasterExperienceAsync(int.MaxValue, null).ConfigureAwait(false);
            Assert.That(scenario.Player.Attributes![Stats.MasterLevel], Is.EqualTo(level));
            Assert.That(scenario.Character.Attributes.Single(a => a.Definition == Stats.MasterLevel).Value, Is.EqualTo(level), "The master level is saved with the character.");
            Assert.That(scenario.Character.MasterExperience, Is.EqualTo(masterExperienceTable[level]));
            Assert.That(scenario.Character.MasterLevelUpPoints, Is.EqualTo(level));
        }

        Assert.That(scenario.Player.Attributes![Stats.TotalLevel], Is.EqualTo(400 + 3));
    }

    /// <summary>
    /// A blade knight with half of the kills of the soram trainee soldiers can't complete the infiltration.
    /// </summary>
    [Test]
    public async ValueTask InfiltrationNeedsAllKillsAsync()
    {
        await using var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.BladeKnight, 400, PrepareThirdClassHunter).ConfigureAwait(false);

        await StartAtNpcAsync(scenario, PriestDevin, InfiltrationOfBarracks).ConfigureAwait(false);
        await scenario.KillAsync(BalramTraineeSoldier, BarracksKills).ConfigureAwait(false);
        await scenario.KillAsync(DeathSpiritTraineeSoldier, BarracksKills).ConfigureAwait(false);
        await scenario.KillAsync(SoramTraineeSoldier, BarracksKills / 2).ConfigureAwait(false);

        await scenario.TalkToNpcAsync(PriestDevin).ConfigureAwait(false);
        var levelUpPoints = scenario.Character.LevelUpPoints;
        var money = scenario.Player.Money;
        await scenario.SetLegacyQuestStateAsync(InfiltrationOfBarracks, LegacyQuestState.Active).ConfigureAwait(false);
        Assert.That(GetActiveLegacyQuest(scenario)?.Number, Is.EqualTo(InfiltrationOfBarracks));
        Assert.That(scenario.Character.LevelUpPoints, Is.EqualTo(levelUpPoints));
        Assert.That(scenario.Player.Money, Is.EqualTo(money), "The quest isn't started and paid again.");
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

    /// <summary>
    /// Gives the character the money for the quest of Marlon and the strength to kill the monsters with a few hits.
    /// </summary>
    private static void PrepareDarkStoneHunter(Character character)
    {
        PrepareHunter(character);
        character.Inventory!.Money = SecretOfTheDarkStonePrice;
    }

    /// <summary>
    /// Gives the character the money for the quests of Priest Devin, and the strength and agility to hit and kill their
    /// monsters with a few hits.
    /// </summary>
    private static void PrepareThirdClassHunter(Character character)
    {
        character.Inventory!.Money = ThirdClassQuestsPrice;
        character.Attributes.First(a => a.Definition == Stats.BaseStrength).Value = 30000;
        character.Attributes.First(a => a.Definition == Stats.BaseAgility).Value = 10000;
    }

    /// <summary>
    /// Talks to the NPC, starts the quest, checks that it's active and paid, and closes the dialog.
    /// </summary>
    private static async ValueTask StartAtNpcAsync(QuestScenario scenario, short npcNumber, byte questNumber)
    {
        var npc = await scenario.TalkToNpcAsync(npcNumber).ConfigureAwait(false);
        Assert.That(scenario.Player.OpenedNpc, Is.SameAs(npc));
        var money = scenario.Player.Money;
        scenario.ClearSentPackets();
        await scenario.SetLegacyQuestStateAsync(questNumber, LegacyQuestState.Active).ConfigureAwait(false);
        var quest = GetActiveLegacyQuest(scenario);
        Assert.That(quest?.Number, Is.EqualTo(questNumber));
        Assert.That(scenario.Player.Money, Is.EqualTo(money - quest!.RequiredStartMoney));
        Assert.That(GetQuestStateResponses(scenario).Select(p => p.QuestIndex), Is.EqualTo(new[] { questNumber }));
        await scenario.CloseNpcDialogAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Talks to the NPC, completes the active quest, and checks that it's finished and gave the level up points.
    /// </summary>
    private static async ValueTask CompleteAtNpcAsync(QuestScenario scenario, short npcNumber, byte questNumber, int levelUpPoints)
    {
        await scenario.TalkToNpcAsync(npcNumber).ConfigureAwait(false);
        scenario.ClearSentPackets();
        var pointsBefore = scenario.Character.LevelUpPoints;
        await scenario.SetLegacyQuestStateAsync(questNumber, LegacyQuestState.Active).ConfigureAwait(false);
        Assert.That(GetActiveLegacyQuest(scenario), Is.Null);
        Assert.That(scenario.Player.GetQuestState(QuestConstants.LegacyQuestGroup)?.LastFinishedQuest?.Number, Is.EqualTo(questNumber));
        Assert.That(scenario.Character.LevelUpPoints, Is.EqualTo(pointsBefore + levelUpPoints));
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
