// <copyright file="NovaSkillStartPlugin.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using System.Runtime.InteropServices;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The start nova skill action.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.NovaSkillStartPlugin_Name), Description = nameof(PlugInResources.NovaSkillStartPlugin_Description), ResourceType = typeof(PlugInResources))]
[Guid("e966e7eb-58b8-4356-8725-5da9f43c1fa4")]
public class NovaSkillStartPlugin : TargetedSkillPluginBase
{
    private const ushort NovaEndSkillId = 40;

    private static readonly TimeSpan NovaStepDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The nova damage per stage, which is still hardcoded. May be configurable later.
    /// </summary>
    private static readonly int[] NovaDamageTable = { 0, 20, 50, 99, 160, 225, 325, 425, 550, 700, 880, 1090, 1320 };

    /// <inheritdoc/>
    public override short Key => 58;

    /// <inheritdoc />
    public override async ValueTask PerformSkillAsync(Player player, IAttackable target, ushort skillId)
    {
        if (player.SkillCancelTokenSource is not null)
        {
            // A nova is already ongoing.
            return;
        }

        var skillEntry = player.SkillList?.GetSkill(NovaEndSkillId);
        if (skillEntry?.Skill is null)
        {
            return;
        }

        // Consume full ability points first...
        var novaStart = player.GameContext.Configuration.Skills.First(s => s.Number == skillId);
        if (novaStart.ConsumeRequirements.Any(r => player.GetRequiredValue(r) > player.Attributes![r.Attribute]))
        {
            return;
        }

        foreach (var requirement in novaStart.ConsumeRequirements)
        {
            player.Attributes![requirement.Attribute] -= player.GetRequiredValue(requirement);
        }

        await player.ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(p => p.ShowNovaStartAsync(player), true).ConfigureAwait(false);
        var cancellationTokenSource = new SkillCancellationTokenSource();
        player.SkillCancelTokenSource = cancellationTokenSource;

        _ = Task.Run(() => this.RunNovaAsync(player, skillEntry, cancellationTokenSource));
    }

    /// <summary>
    /// Releases the token source of a nova, so that the next one can be started.
    /// </summary>
    /// <param name="player">The player who cast the nova.</param>
    /// <param name="cancellationTokenSource">The token source of the nova.</param>
    private static void ReleaseTokenSource(Player player, SkillCancellationTokenSource cancellationTokenSource)
    {
        if (player.SkillCancelTokenSource == cancellationTokenSource)
        {
            // Otherwise, it's already the token source of the next skill.
            player.SkillCancelTokenSource = null;
        }

        cancellationTokenSource.Dispose();
    }

    private async ValueTask RunNovaAsync(Player player, SkillEntry skillEntry, SkillCancellationTokenSource cancellationTokenSource)
    {
        var cancellationToken = cancellationTokenSource.Token;
        if (player.Attributes is not { } playerAttributes
            || skillEntry.Skill is null)
        {
            ReleaseTokenSource(player, cancellationTokenSource);
            return;
        }

        byte completedSteps = 0;

        var stepDamageElement = new SimpleElement(0, AggregateType.AddRaw);
        playerAttributes.AddElement(stepDamageElement, Stats.NovaStageDamage);
        try
        {
            try
            {
                while (completedSteps < NovaDamageTable.Length - 1)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!await player.TryConsumeForSkillAsync(skillEntry).ConfigureAwait(false))
                    {
                        break;
                    }

                    completedSteps++;
                    stepDamageElement.Value = NovaDamageTable[completedSteps];
                    var steps = completedSteps;
                    await player.ForEachWorldObserverAsync<IShowSkillStageUpdatePlugIn>(p => p.UpdateSkillStageAsync(player, this.Key, steps), true).ConfigureAwait(false);
                    await Task.Delay(NovaStepDelay, cancellationToken).ConfigureAwait(false); // Hint: Player could cancel the nova 500 ms before end without damage loss - if he is good
                }
            }
            catch (OperationCanceledException)
            {
                // This is expected when the player stopped nova before.
            }

            await this.AttackTargetsAsync(player, skillEntry, cancellationTokenSource).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            player.Logger.LogError(ex, "Unexpected error during performing nova skill");
        }
        finally
        {
            // Usually, it's already released before the targets are hit. But if the nova ended without an attack,
            // e.g. because the player died, a token source which is kept would block the skill.
            ReleaseTokenSource(player, cancellationTokenSource);
            player.Attributes?.RemoveElement(stepDamageElement, Stats.NovaStageDamage);
        }
    }

    private async ValueTask AttackTargetsAsync(Player player, SkillEntry skillEntry, SkillCancellationTokenSource cancellationTokenSource)
    {
        if (!player.IsAlive || player.IsAtSafezone() || skillEntry.Skill is not { } skill)
        {
            return;
        }

        await player.ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(p => p.ShowSkillAnimationAsync(player, player, skill.Number, true), true).ConfigureAwait(false);
        var explicitTargetId = cancellationTokenSource.ExplicitTargetId;
        var targets = this.DetermineTargets(player, skill, explicitTargetId);

        // The next nova can already be started while the targets of this one get hit.
        ReleaseTokenSource(player, cancellationTokenSource);

        await Task.Delay(500, CancellationToken.None).ConfigureAwait(false);

        foreach (var target in targets)
        {
            var hitInfo = await target.AttackByAsync(player, skillEntry, false).ConfigureAwait(false);
            if (hitInfo is { SkillEntry.Skill: not null } && skillEntry != hitInfo.Value.SkillEntry)
            {
                // The hit generated a different skill (e.g. ice) than the one originally casted.
                var success = await target.TryApplyElementalEffectsAsync(player, skillEntry, hitInfo).ConfigureAwait(false);
                await player.ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(p => p.ShowSkillAnimationAsync(player, target, hitInfo.Value.SkillEntry.Skill, success), true).ConfigureAwait(false);
            }
        }
    }

    private IEnumerable<IAttackable> DetermineTargets(Player player, Skill skill, ushort? explicitTargetId)
    {
        bool FilterPlayer(Player attackable)
        {
            if (attackable == player)
            {
                // Don't attack yourself
                return false;
            }

            if (attackable.Id == explicitTargetId)
            {
                return true;
            }

            if (player.GuildWarContext is { } attackerContext
                && attackable.GuildWarContext is { } defenderContext
                && attackerContext.Team != defenderContext.Team
                && attackerContext.Score == defenderContext.Score)
            {
                return true;
            }

            // todo: during castle siege, nova attacks everyone
            // todo: during duel, it always attacks the opponent
            return false;
        }

        bool FilterMonster(Monster monster)
        {
            if (monster.Id == explicitTargetId)
            {
                return true;
            }

            if (monster.SummonedBy is not { } summonedBy)
            {
                // attack all monsters which are not summoned by a player.
                return true;
            }

            return FilterPlayer(summonedBy);
        }

        var targets = player.CurrentMap!
            .GetAttackablesInRange(player.Position, skill.Range)
            .Where(a => a.IsAlive)
            .Where(a => a is not Monster || FilterMonster((Monster)a))
            .Where(a => a is not Player || FilterPlayer((Player)a));

        return targets;
    }
}