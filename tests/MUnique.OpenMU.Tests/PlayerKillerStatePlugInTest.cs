// <copyright file="PlayerKillerStatePlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns;

/// <summary>
/// Tests the escalation of the player killer state by the <see cref="PlayerKillerStatePlugIn"/>.
/// </summary>
[TestFixture]
public class PlayerKillerStatePlugInTest
{
    private static readonly int StateDurationSeconds = (int)HeroStateRules.PlayerKillerStateDuration.TotalSeconds;

    private readonly PlayerKillerStatePlugIn _plugIn = new();

    /// <summary>
    /// Verifies that the first kill of a normal player starts with the kill warning.
    /// </summary>
    [Test]
    public async ValueTask FirstKillStartsWithTheKillWarningAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(killer.SelectedCharacter!.State, Is.EqualTo(HeroState.PlayerKillWarning));
            Assert.That(killer.SelectedCharacter.PlayerKillCount, Is.EqualTo(1));
            Assert.That(killer.SelectedCharacter.StateRemainingSeconds, Is.EqualTo(StateDurationSeconds));
        });
    }

    /// <summary>
    /// Verifies that each further kill escalates the state by one step, up to the second stage.
    /// </summary>
    [Test]
    public async ValueTask FurtherKillsEscalateTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);
        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);
        Assert.That(killer.SelectedCharacter!.State, Is.EqualTo(HeroState.PlayerKiller1stStage));

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(killer.SelectedCharacter.State, Is.EqualTo(HeroState.PlayerKiller2ndStage));
            Assert.That(killer.SelectedCharacter.PlayerKillCount, Is.EqualTo(3));
        });
    }

    /// <summary>
    /// Verifies that kills which can't escalate the state anymore stack their duration on top of the
    /// remaining time of a second stage outlaw.
    /// </summary>
    [Test]
    public async ValueTask KillsAsSecondStageOutlawStackTheRemainingTimeAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        var character = killer.SelectedCharacter!;
        character.State = HeroState.PlayerKiller2ndStage;
        character.PlayerKillCount = 3;
        character.StateRemainingSeconds = 60;

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(character.State, Is.EqualTo(HeroState.PlayerKiller2ndStage));
            Assert.That(character.PlayerKillCount, Is.EqualTo(4));
            Assert.That(character.StateRemainingSeconds, Is.EqualTo(60 + StateDurationSeconds));
        });
    }

    private static async ValueTask<(Player Killer, Player Victim)> CreatePlayersAsync()
    {
        var killer = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var victim = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        return (killer, victim);
    }
}
