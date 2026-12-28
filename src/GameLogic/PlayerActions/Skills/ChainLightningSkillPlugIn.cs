// <copyright file="ChainLightningSkillPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using System.Runtime.InteropServices;

using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Handles the chain lightning skill of the summoner class. Additionally to the attacked target, it will hit up to two additional targets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ChainLightningSkillPlugIn_Name), Description = nameof(PlugInResources.ChainLightningSkillPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("298C5FF8-03A2-476B-B064-A59E73DFCEB9")]
public class ChainLightningSkillPlugIn : IAreaSkillPlugIn, ISupportCustomConfiguration<ChainLightningSkillConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public short Key => 215;

    /// <inheritdoc />
    public ChainLightningSkillConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new ChainLightningSkillConfiguration();

    /// <inheritdoc />
    public async ValueTask AfterTargetGotAttackedAsync(IAttacker attacker, IAttackable target, SkillEntry skillEntry, Point targetAreaCenter, HitInfo? hitInfo)
    {
        bool FilterTarget(IAttackable attackable)
        {
            if (!attackable.IsAlive)
            {
                return false;
            }

            if (attackable is Monster { SummonedBy: null } or Destructible)
            {
                return true;
            }

            if (attackable is Monster { SummonedBy: not null } summoned)
            {
                return FilterTarget(summoned.SummonedBy);
            }

            if (attackable is Player { DuelRoom.State: DuelState.DuelStarted } targetPlayer
                && attacker is Player { DuelRoom.State: DuelState.DuelStarted } duelPlayer
                && targetPlayer.DuelRoom == duelPlayer.DuelRoom
                && targetPlayer.DuelRoom.IsDuelist(targetPlayer) && targetPlayer.DuelRoom.IsDuelist(duelPlayer))
            {
                return true;
            }

            if (attackable is Player guildWarTarget
                && attacker is Player guildWarAttacker
                && guildWarAttacker.IsGuildWarEnemy(guildWarTarget))
            {
                return true;
            }

            return false;
        }

        var configuration = this.Configuration ??= new ChainLightningSkillConfiguration();
        var secondTarget = target.CurrentMap?.GetAttackablesInRange(target.Position, configuration.JumpRange).FirstOrDefault(FilterTarget) ?? target;
        var thirdTarget = secondTarget.CurrentMap?.GetAttackablesInRange(secondTarget.Position, configuration.JumpRange).Where(FilterTarget).FirstOrDefault(t => t != secondTarget && t != target) ?? secondTarget;

        var observable = attacker as IObservable;
        if (observable is null)
        {
            return;
        }

        await observable.ForEachWorldObserverAsync<IShowChainLightningPlugIn>(o => o.ShowLightningChainAnimationAsync(attacker, skillEntry.Skill!, [target, secondTarget, thirdTarget]), true).ConfigureAwait(false);

        _ = Task.Run(async () =>
        {
            await SkillDelay.WaitAsync(configuration.JumpDelay).ConfigureAwait(false);

            var hit2Info = await secondTarget.AttackByAsync(attacker, skillEntry, false, configuration.SecondTargetDamagePercent / 100.0).ConfigureAwait(false);
            await secondTarget.TryApplyElementalEffectsAsync(attacker, skillEntry, hit2Info).ConfigureAwait(false);

            await SkillDelay.WaitAsync(configuration.JumpDelay).ConfigureAwait(false);

            var hit3Info = await thirdTarget.AttackByAsync(attacker, skillEntry, false, configuration.ThirdTargetDamagePercent / 100.0).ConfigureAwait(false);
            await thirdTarget.TryApplyElementalEffectsAsync(attacker, skillEntry, hit3Info).ConfigureAwait(false);
        });
    }
}