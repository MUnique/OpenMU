// <copyright file="Season6LegacyQuestDialogScenarioTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.QuestScenarios;

using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlayerActions.Quests;
using MUnique.OpenMU.GameServer.MessageHandler.Quests;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using LegacyQuestState = MUnique.OpenMU.Network.Packets.LegacyQuestState;

/// <summary>
/// Tests which quest dialog a player gets at Priest Devin, whose quests require the levels 380 (Evidence of Strength)
/// and 400 (Infiltration of Barracks, Into the Darkness Zone). The game client shows the dialog of the NPC to which the
/// quest index of the <see cref="LegacyQuestStateDialog"/> belongs.
/// </summary>
[TestFixture]
public class Season6LegacyQuestDialogScenarioTests
{
    private const short PriestDevin = 406;
    private const short Marlon = 229;
    private const byte GainHeroStatus = 2;
    private const byte SecretOfTheDarkStone = 3;
    private const byte EvidenceOfStrength = 4;
    private const byte InfiltrationOfBarracks = 5;
    private const byte IntoTheDarknessZone = 6;

    /// <summary>
    /// Tests that the dialog shows the next quest of the NPC when the level of the player is too low for it. It must not be the
    /// quest 0, which belongs to Sevina the Priestess.
    /// </summary>
    /// <param name="lastFinishedQuest">The number of the last finished quest.</param>
    /// <param name="expectedQuest">The number of the expected quest.</param>
    [TestCase(EvidenceOfStrength, InfiltrationOfBarracks)]
    [TestCase(InfiltrationOfBarracks, IntoTheDarknessZone)]
    public async ValueTask NextQuestIsShownBelowItsLevelAsync(byte lastFinishedQuest, byte expectedQuest)
    {
        await using var scenario = await CreateScenarioAsync(385, lastFinishedQuest, null).ConfigureAwait(false);
        await using var scenarioWithRequiredLevel = await CreateScenarioAsync(400, lastFinishedQuest, null).ConfigureAwait(false);

        var dialog = await TalkToDevinAsync(scenario).ConfigureAwait(false);
        var dialogWithRequiredLevel = await TalkToDevinAsync(scenarioWithRequiredLevel).ConfigureAwait(false);

        Assert.That(dialog, Has.Length.EqualTo(LegacyQuestStateDialog.Length));
        Assert.That(new LegacyQuestStateDialog(dialog).QuestIndex, Is.EqualTo(expectedQuest));
        Assert.That(dialog, Is.EqualTo(dialogWithRequiredLevel));
    }

    /// <summary>
    /// Tests that a quest which is shown below its level can't be started.
    /// </summary>
    [Test]
    public async ValueTask ShownQuestIsNotStartedBelowItsLevelAsync()
    {
        await using var scenario = await CreateScenarioAsync(385, EvidenceOfStrength, null).ConfigureAwait(false);
        await TalkToDevinAsync(scenario).ConfigureAwait(false);

        await scenario.SetLegacyQuestStateAsync(InfiltrationOfBarracks, LegacyQuestState.Active).ConfigureAwait(false);

        Assert.That(scenario.Player.GetQuestState(QuestConstants.LegacyQuestGroup)?.ActiveQuest, Is.Null);
    }

    /// <summary>
    /// Tests that the dialog shows the available or the active quest of the NPC, when the player has the level for it.
    /// </summary>
    /// <param name="level">The level of the character.</param>
    /// <param name="lastFinishedQuest">The number of the last finished quest.</param>
    /// <param name="activeQuest">The number of the active quest, if any.</param>
    /// <param name="expectedQuest">The number of the expected quest.</param>
    [TestCase(385, GainHeroStatus, null, EvidenceOfStrength)]
    [TestCase(385, SecretOfTheDarkStone, null, EvidenceOfStrength)]
    [TestCase(385, SecretOfTheDarkStone, EvidenceOfStrength, EvidenceOfStrength)]
    [TestCase(400, EvidenceOfStrength, null, InfiltrationOfBarracks)]
    [TestCase(400, InfiltrationOfBarracks, IntoTheDarknessZone, IntoTheDarknessZone)]
    public async ValueTask AvailableOrActiveQuestIsShownAsync(short level, byte lastFinishedQuest, byte? activeQuest, byte expectedQuest)
    {
        await using var scenario = await CreateScenarioAsync(level, lastFinishedQuest, activeQuest).ConfigureAwait(false);

        var dialog = await TalkToDevinAsync(scenario).ConfigureAwait(false);

        Assert.That(new LegacyQuestStateDialog(dialog).QuestIndex, Is.EqualTo(expectedQuest));
    }

    /// <summary>
    /// Tests that a started quest can be completed at the NPC after the level fell below the one which the quest requires,
    /// e.g. by a character reset.
    /// </summary>
    [Test]
    public async ValueTask StartedQuestIsCompletedBelowItsLevelAsync()
    {
        await using var scenario = await CreateScenarioAsync(365, SecretOfTheDarkStone, EvidenceOfStrength).ConfigureAwait(false);
        await AddRequiredItemsAsync(scenario, EvidenceOfStrength).ConfigureAwait(false);

        var dialog = await TalkToDevinAsync(scenario).ConfigureAwait(false);
        Assert.That(new LegacyQuestStateDialog(dialog).QuestIndex, Is.EqualTo(EvidenceOfStrength));

        await scenario.SetLegacyQuestStateAsync(EvidenceOfStrength, LegacyQuestState.Active).ConfigureAwait(false);

        var questState = scenario.Player.GetQuestState(QuestConstants.LegacyQuestGroup);
        Assert.That(questState?.ActiveQuest, Is.Null);
        Assert.That(questState?.LastFinishedQuest?.Number, Is.EqualTo(EvidenceOfStrength));
    }

    /// <summary>
    /// Tests that completing "Gain Hero Status" below its level doesn't take level-up points: the reward of one more point per
    /// level is only compensated for the levels which were gained above the level of the quest.
    /// </summary>
    [Test]
    public async ValueTask NoLevelUpPointsAreTakenBelowTheLevelOfTheQuestAsync()
    {
        await using var scenario = await CreateScenarioAsync(100, null, GainHeroStatus).ConfigureAwait(false);
        await AddRequiredItemsAsync(scenario, GainHeroStatus).ConfigureAwait(false);
        var levelUpPoints = scenario.Character.LevelUpPoints;
        var marlon = await scenario.TalkToNpcAsync(Marlon).ConfigureAwait(false);
        Assert.That(scenario.Player.OpenedNpc, Is.SameAs(marlon));

        await scenario.SetLegacyQuestStateAsync(GainHeroStatus, LegacyQuestState.Active).ConfigureAwait(false);

        Assert.That(scenario.Player.GetQuestState(QuestConstants.LegacyQuestGroup)?.LastFinishedQuest?.Number, Is.EqualTo(GainHeroStatus));
        Assert.That(scenario.Character.LevelUpPoints, Is.EqualTo(levelUpPoints));
    }

    /// <summary>
    /// Tests that the NPC still refuses to talk about its quests, when the level of the player is too low for all of them and
    /// none of them was started.
    /// </summary>
    [Test]
    public async ValueTask DialogIsRefusedBelowAllLevelsAsync()
    {
        await using var scenario = await CreateScenarioAsync(365, SecretOfTheDarkStone, null).ConfigureAwait(false);
        scenario.ClearSentPackets();

        await scenario.TalkToNpcAsync(PriestDevin).ConfigureAwait(false);

        Assert.That(scenario.Player.OpenedNpc, Is.Null);
        Assert.That(scenario.GetSentPackets(LegacyQuestStateDialog.HeaderType, LegacyQuestStateDialog.Code), Is.Empty);
    }

    private static async ValueTask<byte[]> TalkToDevinAsync(QuestScenario scenario)
    {
        scenario.ClearSentPackets();
        var devin = await scenario.TalkToNpcAsync(PriestDevin).ConfigureAwait(false);
        Assert.That(scenario.Player.OpenedNpc, Is.SameAs(devin));
        return scenario.GetSentPackets(LegacyQuestStateDialog.HeaderType, LegacyQuestStateDialog.Code).Single();
    }

    private static async ValueTask AddRequiredItemsAsync(QuestScenario scenario, byte questNumber)
    {
        foreach (var requiredItem in FindQuest(scenario, questNumber).RequiredItems)
        {
            var item = scenario.Player.PersistenceContext.CreateNew<Item>();
            item.Definition = requiredItem.Item;
            item.Durability = 1;
            item.Level = requiredItem.DropItemGroup?.ItemLevel ?? 0;
            Assert.That(await scenario.Player.Inventory!.AddItemAsync(item).ConfigureAwait(false), Is.True);
        }
    }

    private static async ValueTask<QuestScenario> CreateScenarioAsync(short level, byte? lastFinishedQuest, byte? activeQuest)
    {
        var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.BladeKnight, level).ConfigureAwait(false);
        var questState = scenario.Player.PersistenceContext.CreateNew<CharacterQuestState>();
        questState.Group = QuestConstants.LegacyQuestGroup;
        questState.LastFinishedQuest = lastFinishedQuest is { } lastNumber ? FindQuest(scenario, lastNumber) : null;
        questState.ActiveQuest = activeQuest is { } number ? FindQuest(scenario, number) : null;
        scenario.Character.QuestStates.Add(questState);
        return scenario;
    }

    private static QuestDefinition FindQuest(QuestScenario scenario, byte number)
    {
        return scenario.Configuration.Monsters
            .SelectMany(monster => monster.Quests)
            .First(quest => quest.Group == QuestConstants.LegacyQuestGroup
                            && quest.Number == number
                            && (quest.QualifiedCharacter is null || Equals(quest.QualifiedCharacter, scenario.Character.CharacterClass)));
    }
}
