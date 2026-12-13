// <copyright file="Season6RoadToFloatingCastleScenarioTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.QuestScenarios;

using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Quests;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;

/// <summary>
/// Plays the quest "Road to Floating Castle (3)" of the Shadow Phantom Soldier, which is offered from level 255 to 259.
/// </summary>
[TestFixture]
public class Season6RoadToFloatingCastleScenarioTests
{
    private const short ShadowPhantomSoldier = 257;
    private const short QueenRainier = 70;
    private const short Group = 18;
    private const short StartingNumber = 125;
    private const short Number = 126;

    /// <summary>
    /// The quest can be completed at a level inside its level range.
    /// </summary>
    [Test]
    public async ValueTask CompletesInTheLevelRangeAsync()
    {
        await using var scenario = await StartQuestAndKillAsync().ConfigureAwait(false);

        await CompleteAsync(scenario).ConfigureAwait(false);
    }

    /// <summary>
    /// The quest stays in the quest list of the NPC and can be completed, when the character
    /// got above the maximum level of the quest while doing it (issue #1353).
    /// </summary>
    [Test]
    public async ValueTask CompletesAboveTheLevelRangeAsync()
    {
        await using var scenario = await StartQuestAndKillAsync().ConfigureAwait(false);
        await LevelUpToAsync(scenario, 260).ConfigureAwait(false);

        await CompleteAsync(scenario).ConfigureAwait(false);
    }

    /// <summary>
    /// The quest isn't offered to a character above its maximum level, which didn't start it.
    /// </summary>
    [Test]
    public async ValueTask IsNotOfferedAboveTheLevelRangeAsync()
    {
        await using var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.BladeKnight, 260).ConfigureAwait(false);
        await scenario.TalkToNpcAsync(ShadowPhantomSoldier).ConfigureAwait(false);

        Assert.That(await RequestAvailableQuestsAsync(scenario).ConfigureAwait(false), Does.Not.Contain(StartingNumber));
    }

    private static async ValueTask<QuestScenario> StartQuestAndKillAsync()
    {
        var scenario = await QuestScenario.CreateAsync((byte)CharacterClassNumber.BladeKnight, 255, character =>
        {
            character.Attributes.First(a => a.Definition == Stats.BaseStrength).Value = 30000;
            character.Attributes.First(a => a.Definition == Stats.BaseAgility).Value = 10000;
        }).ConfigureAwait(false);

        await scenario.TalkToNpcAsync(ShadowPhantomSoldier).ConfigureAwait(false);
        Assert.That(await RequestAvailableQuestsAsync(scenario).ConfigureAwait(false), Does.Contain(StartingNumber));
        await SendAsync(scenario, QuestSelectRequest.Length, p => _ = new QuestSelectRequest(p) { QuestGroup = (ushort)Group, QuestNumber = (ushort)StartingNumber }).ConfigureAwait(false);
        await SendAsync(scenario, QuestProceedRequest.Length, p => _ = new QuestProceedRequest(p) { QuestGroup = (ushort)Group, QuestNumber = (ushort)StartingNumber, ProceedAction = QuestProceedRequest.QuestProceedAction.AcceptQuest }).ConfigureAwait(false);
        Assert.That(scenario.Player.GetQuestState(Group)?.ActiveQuest?.Number, Is.EqualTo(Number));
        await scenario.CloseNpcDialogAsync().ConfigureAwait(false);

        await scenario.KillAsync(QueenRainier, 80).ConfigureAwait(false);
        return scenario;
    }

    private static async ValueTask CompleteAsync(QuestScenario scenario)
    {
        // The client asks for the quest list of the NPC first, and selects the quest out of it.
        await scenario.TalkToNpcAsync(ShadowPhantomSoldier).ConfigureAwait(false);
        Assert.That(await RequestAvailableQuestsAsync(scenario).ConfigureAwait(false), Does.Contain(StartingNumber));
        await SendAsync(scenario, QuestSelectRequest.Length, p => _ = new QuestSelectRequest(p) { QuestGroup = (ushort)Group, QuestNumber = (ushort)StartingNumber }).ConfigureAwait(false);
        await SendAsync(scenario, QuestCompletionRequest.Length, p => _ = new QuestCompletionRequest(p) { QuestGroup = (ushort)Group, QuestNumber = (ushort)Number }).ConfigureAwait(false);

        Assert.That(scenario.Player.GetQuestState(Group)?.ActiveQuest, Is.Null);
        Assert.That(scenario.Player.GetQuestState(Group)?.LastFinishedQuest?.Number, Is.EqualTo(Number));
        Assert.That(scenario.HasItem(14, 13), Is.True);
        Assert.That(scenario.HasItem(14, 14), Is.True);
        Assert.That(scenario.HasItem(12, 15), Is.True);
    }

    private static async ValueTask LevelUpToAsync(QuestScenario scenario, int level)
    {
        while (scenario.Player.Level < level)
        {
            // The level up needs more than the missing experience.
            var missing = scenario.Player.GameContext.ExperienceTable[scenario.Player.Level + 1] - scenario.Character.Experience;
            await scenario.Player.AddExperienceAsync((int)Math.Min(missing + 1, int.MaxValue), null).ConfigureAwait(false);
        }

        Assert.That(scenario.Player.Level, Is.EqualTo(level));
    }

    private static async ValueTask<IReadOnlyList<short>> RequestAvailableQuestsAsync(QuestScenario scenario)
    {
        await SendAsync(scenario, AvailableQuestsRequest.Length, p => _ = new AvailableQuestsRequest(p)).ConfigureAwait(false);
        var packet = scenario.GetSentPackets(AvailableQuests.HeaderType, AvailableQuests.Code)
            .Single(p => p[3] == AvailableQuests.SubCode);
        var availableQuests = new AvailableQuests(packet);
        return Enumerable.Range(0, availableQuests.QuestCount)
            .Select(i => availableQuests[i])
            .Where(q => q.Group == Group)
            .Select(q => (short)q.Number)
            .ToList();
    }

    private static async ValueTask SendAsync(QuestScenario scenario, int length, Action<Memory<byte>> initialize)
    {
        var packet = new byte[length];
        initialize(packet);
        scenario.ClearSentPackets();
        await scenario.SendAsync(packet).ConfigureAwait(false);
    }
}
