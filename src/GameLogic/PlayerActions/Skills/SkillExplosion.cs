// <copyright file="SkillExplosion.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The explosion around a hit target, as the <see cref="SkillExplosionSettings"/> of the skill (or the nearest skill it replaces) define it.
/// </summary>
internal static class SkillExplosion
{
    /// <summary>
    /// Lets the hit target explode, if the skill's settings say so.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="target">The hit target.</param>
    /// <param name="skillEntry">The skill entry of the hit.</param>
    /// <param name="hitInfo">The hit, if it got through.</param>
    public static async ValueTask ApplyAsync(IAttacker attacker, IAttackable target, SkillEntry skillEntry, HitInfo? hitInfo)
    {
        var settings = skillEntry.Skill?.OwnOrBase(s => s.ExplosionSettings);
        if (settings is not { Chance: > 0 } || hitInfo is not { } hit)
        {
            return;
        }

        if (settings.Chance < 1 && !Rand.NextRandomBool(settings.Chance))
        {
            return;
        }

        var damage = (uint)(hit.TotalDamage * settings.DamageShare);
        var radius = settings.Radius;
        var inRange = target.CurrentMap?
            .GetAttackablesInRange(target.Position, radius)
            .Where(a => a.GetDistanceTo(target) <= radius)
            .Where(a => IsExplosionTarget(attacker, a)) ?? [];
        var targets = damage < 1 ? [] : inRange;
        if (settings.Delay > TimeSpan.Zero)
        {
            if (!targets.Any())
            {
                return;
            }

            // The targets are searched again after the delay.
            await Task.Delay(settings.Delay).ConfigureAwait(false);
        }

        foreach (var explosionTarget in targets)
        {
            if (explosionTarget.IsActive())
            {
                if (settings.Skill is { } explosionSkill && attacker is IObservable observable)
                {
                    await observable.ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(p => p.ShowSkillAnimationAsync(attacker, explosionTarget, explosionSkill, true), true).ConfigureAwait(false);
                }

                await explosionTarget.ApplyDamageAsync(attacker, damage).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Determines whether an explosion around a hit target may damage the attackable.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="attackable">The attackable.</param>
    /// <returns><c>true</c> if the attackable may be damaged.</returns>
    internal static bool IsExplosionTarget(IAttacker attacker, IAttackable attackable)
    {
        if (attackable == attacker)
        {
            return false;
        }

        if (attackable is Monster { SummonedBy: null } or Destructible)
        {
            return true;
        }

        if (attackable is Monster { SummonedBy: not null } summoned)
        {
            return IsExplosionTarget(attacker, summoned.SummonedBy);
        }

        if (attackable is Player { DuelRoom.State: DuelState.DuelStarted } targetPlayer
            && attacker is Player { DuelRoom.State: DuelState.DuelStarted } duelPlayer
            && targetPlayer.DuelRoom == duelPlayer.DuelRoom
            && targetPlayer.DuelRoom.IsDuelist(targetPlayer) && targetPlayer.DuelRoom.IsDuelist(duelPlayer))
        {
            return true;
        }

        if (attackable is Player { GuildWarContext.State: GuildWarState.Started } guildWarTarget
            && attacker is Player { GuildWarContext.State: GuildWarState.Started } guildWarAttacker
            && guildWarTarget.GuildWarContext == guildWarAttacker.GuildWarContext)
        {
            return true;
        }

        return false;
    }
}
