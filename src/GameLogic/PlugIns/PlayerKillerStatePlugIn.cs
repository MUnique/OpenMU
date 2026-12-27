// <copyright file="PlayerKillerStatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Increases the player killer (outlaw) state of a player who killed another player.
/// </summary>
/// <remarks>
/// Kills which are allowed, e.g. of an outlaw, in self-defense, between rival guilds or during a
/// player-killing mini game, don't change the state. The state falls back over time.
/// The plugin runs before the others of its point, because they can rely on the killer's state being
/// current, as it was before the state change moved into this plugin.
/// </remarks>
[PlugIn]
[PlugInOrder(-100)]
[Display(Name = nameof(PlugInResources.PlayerKillerStatePlugIn_Name), Description = nameof(PlugInResources.PlayerKillerStatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("23022C35-3C30-4EF1-A8B8-2110857EA7FD")]
public class PlayerKillerStatePlugIn : IAttackableGotKilledPlugIn
{
    /// <inheritdoc />
    public async ValueTask AttackableGotKilledAsync(IAttackable killed, IAttacker? killer)
    {
        if (killed is not Player killedPlayer
            || killer is not Player killerPlayer
            || killerPlayer.SelectedCharacter is not { } killerCharacter
            || IsAllowedKill(killerPlayer, killedPlayer))
        {
            return;
        }

        IncreaseState(killerCharacter, killerPlayer.GameContext.Configuration.PlayerKillerStateDuration);

        await killerPlayer
            .ForEachWorldObserverAsync<IUpdateCharacterHeroStatePlugIn>(o => o.UpdateCharacterHeroStateAsync(killerPlayer), true)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether killing the player is allowed and therefore must not change the killer's state.
    /// </summary>
    /// <param name="killer">The killer.</param>
    /// <param name="killedPlayer">The killed player.</param>
    /// <returns><c>true</c>, if the kill is allowed; otherwise, <c>false</c>.</returns>
    private static bool IsAllowedKill(Player killer, Player killedPlayer)
    {
        if (killer == killedPlayer || killer.DuelRoom?.IsFightBetween(killer, killedPlayer) is true)
        {
            return true;
        }

        if (killedPlayer.SelectedCharacter is not { } killedCharacter)
        {
            // The character already left the game, so there is nothing to judge.
            return true;
        }

        if (killedCharacter.State >= HeroState.PlayerKiller1stStage)
        {
            // Killing outlaws is always allowed.
            return true;
        }

        if (killedCharacter.State <= HeroState.PlayerKillWarning && killer.IsSelfDefenseActive(killedPlayer))
        {
            return true;
        }

        if (killer.IsExemptedFromPlayerKillPenalty(killedPlayer))
        {
            // e.g. a kill between the members of different gens in a battle zone.
            return true;
        }

        if (killer.GuildStatus is { } killerGuild
            && killedPlayer.GuildStatus is { } killedGuild
            && killer.GameContext is IGameServerContext serverContext
            && serverContext.AreGuildsRival(killerGuild.GuildId, killedGuild.GuildId))
        {
            // Killing a rival guild member is allowed without a penalty.
            return true;
        }

        if (killedPlayer.CurrentMiniGame?.AllowPlayerKilling is true)
        {
            // Mini games like Chaos Castle handle kills with their own rules.
            return true;
        }

        if (killer.GuildWarContext?.Score is { } killerScore
            && killerScore == killedPlayer.GuildWarContext?.Score)
        {
            // Guild wars have their own scoring, see GuildWarKillScorePlugIn.
            return true;
        }

        return false;
    }

    /// <summary>
    /// Increases the hero state of the killer by one step, starting at the kill warning.
    /// </summary>
    /// <param name="killerCharacter">The character of the killer.</param>
    /// <param name="stateDuration">The duration of a player killer state.</param>
    private static void IncreaseState(Character killerCharacter, TimeSpan stateDuration)
    {
        if (killerCharacter.State == HeroState.PlayerKiller2ndStage)
        {
            // Further kills as a 2nd stage outlaw can't escalate the state anymore, so they stack on
            // top of the remaining time instead.
            killerCharacter.StateRemainingSeconds += (int)stateDuration.TotalSeconds;
        }
        else
        {
            killerCharacter.State = killerCharacter.State < HeroState.Normal
                ? HeroState.PlayerKillWarning
                : killerCharacter.State + 1;

            // Stepping up to the next outlaw state restarts the clock for that state. Math.Max, so that
            // a kill can never shorten an already longer remaining time.
            killerCharacter.StateRemainingSeconds = Math.Max(
                killerCharacter.StateRemainingSeconds,
                (int)stateDuration.TotalSeconds);
        }

        killerCharacter.PlayerKillCount += 1;
    }
}
