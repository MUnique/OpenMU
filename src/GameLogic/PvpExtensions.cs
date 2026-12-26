// <copyright file="PvpExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.GameLogic.GuildWar;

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

        var isGuildWarEnemy = attacker.GuildWarContext is { State: GuildWarState.Started } attackerWar
                              && defender.GuildWarContext is { } defenderWar
                              && attackerWar.Score == defenderWar.Score
                              && attackerWar.Team != defenderWar.Team;

        return isGuildWarEnemy
               || attacker.IsDuelOpponent(defender)
               || attacker.IsExemptedFromPlayerKillPenalty(defender);
    }
}
