// <copyright file="PvpExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlugIns;

/// <summary>
/// Extensions regarding fights between players.
/// </summary>
public static class PvpExtensions
{
    /// <summary>
    /// Determines whether the server allows the attacker to fight against the defender.
    /// </summary>
    /// <remarks>
    /// If <see cref="IGameContext.PvpEnabled"/> is <c>false</c>, only fights which both sides joined on
    /// purpose are allowed: battle zones, mini games which allow player killing, duels, guild wars, and
    /// the fights which are exempted from the player killer penalty by plugins, e.g. the ones of the
    /// castle siege.
    /// </remarks>
    /// <param name="attacker">The attacking player.</param>
    /// <param name="defender">The attacked player.</param>
    /// <returns><c>true</c>, if the fight is allowed; otherwise, <c>false</c>.</returns>
    public static bool IsPvpAllowedAgainst(this Player attacker, Player defender)
    {
        if (defender.GameContext.PvpEnabled
            || attacker == defender
            || defender.CurrentMap?.Definition.BattleZone is not null)
        {
            return true;
        }

        if (defender.CurrentMiniGame is { } miniGame)
        {
            return miniGame.AllowPlayerKilling;
        }

        return attacker.IsGuildWarEnemy(defender)
               || attacker.IsDuelOpponent(defender)
               || attacker.IsExemptedFromPlayerKillPenalty(defender);
    }

    /// <summary>
    /// Determines whether a kill between the two players is exempt from the player killer penalty
    /// because of the context of the fight.
    /// </summary>
    /// <remarks>
    /// An exempted kill does not increase the killer's player killer state, and the killed player does
    /// not drop an item because of the player killer penalty. Examples are duels, mini games which allow
    /// player killing, guild wars, rival guilds, self-defense and the exemptions provided by
    /// <see cref="IPlayerKillPenaltyExemptionPlugIn"/> plugins, e.g. in the gens battle zone or the
    /// castle siege.
    /// Killing an outlaw is not covered by this method: such a kill is allowed for the killer, but the
    /// outlaw still loses an item.
    /// </remarks>
    /// <param name="killer">The killer.</param>
    /// <param name="killedPlayer">The killed player.</param>
    /// <returns><c>true</c>, if the kill is exempt from the player killer penalty; otherwise, <c>false</c>.</returns>
    public static bool IsKillContextExemptFromPlayerKillPenalty(this Player killer, Player killedPlayer)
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

        if (killer.IsGuildWarEnemy(killedPlayer))
        {
            // Guild wars have their own scoring, see GuildWarKillScorePlugIn.
            return true;
        }

        return false;
    }
}
