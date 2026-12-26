// <copyright file="PlayerCombat.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.ComponentModel;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The combat of a <see cref="Player"/>: attacking, taking hits and dying.
/// </summary>
/// <remarks>
/// The current health and shield are changed by <see cref="PlayerVitals"/>, which owns them. The
/// death and respawn flow is coordinated by <see cref="RespawnCoordinator"/>. This class decides what
/// a hit does and in which order, so that both stay free of combat rules.
/// </remarks>
internal sealed class PlayerCombat
{
    private readonly Player _player;
    private readonly PlayerSummon _summon;
    private readonly RespawnCoordinator _respawnCoordinator;
    private readonly PlayerMapTransitions _mapTransitions;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerCombat"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="summon">The summons of the player, which remember who attacked them.</param>
    /// <param name="respawnCoordinator">The coordinator of the death and respawn flow.</param>
    /// <param name="mapTransitions">The map transitions, which schedule the respawn after a death.</param>
    public PlayerCombat(Player player, PlayerSummon summon, RespawnCoordinator respawnCoordinator, PlayerMapTransitions mapTransitions)
    {
        this._player = player;
        this._summon = summon;
        this._respawnCoordinator = respawnCoordinator;
        this._mapTransitions = mapTransitions;
    }

    /// <summary>
    /// Kills the player instantly, e.g. when it loses a mini game.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask KillInstantlyAsync()
    {
        if (!this._player.TryGetInGame(out var vitals, out var attributes))
        {
            return;
        }

        var hitInfo = new HitInfo((uint)attributes[Stats.CurrentHealth], (uint)attributes[Stats.CurrentShield], DamageAttributes.Undefined);
        var (commit, changes) = vitals.Kill();
        await this._player.PublishStatChangesAsync(changes).ConfigureAwait(false);
        if (commit.IsRejected)
        {
            return;
        }

        await this.CompleteDeathAsync(vitals, null, hitInfo, null).ConfigureAwait(false);
    }

    /// <summary>
    /// Attacks the player with the specified skill.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="skill">The skill.</param>
    /// <param name="isCombo">If set to <c>true</c>, the attacker did a combination of skills.</param>
    /// <param name="damageFactor">The damage factor.</param>
    /// <param name="isFinalStreakHit">
    ///     Not <c>null</c> when it's a rage fighter multiple hit skill:
    ///     <c>true</c>, if it's the final hit;
    ///     <c>false</c>, for other hits.
    /// </param>
    /// <returns>Information about the damage inflicted; <c>null</c> when the attack was rejected.</returns>
    public async ValueTask<HitInfo?> AttackByAsync(IAttacker attacker, SkillEntry? skill, bool isCombo, double damageFactor = 1.0, bool? isFinalStreakHit = null)
    {
        if (!this._player.TryGetInGame(out _, out var attributes))
        {
            return null;
        }

        if (!this._player.IsAlive
            || this._player.IsAttackBlockedBySafezone(attacker)
            || this.IsAttackPreventedByPlugIns(attacker))
        {
            return null;
        }

        if (this.IsAttackPreventedByDisabledPvp(attacker))
        {
            return null;
        }

        var effectiveSkill = attacker.OverrideSkillWithCrystalSwordIce(skill, this._player.GameContext);

        var hitInfo = await attacker.CalculateDamageAsync(this._player, effectiveSkill, isCombo, damageFactor).ConfigureAwait(false);

        attacker.ApplyAmmunitionConsumptionForHit(effectiveSkill, hitInfo);

        if (hitInfo is { HealthDamage: 0, ShieldDamage: 0 })
        {
            await this._player.InvokeViewPlugInAsync<IShowHitPlugIn>(p => p.ShowHitAsync(this._player, hitInfo)).ConfigureAwait(false);
            if (attacker is IWorldObserver observer)
            {
                await observer.InvokeViewPlugInAsync<IShowHitPlugIn>(p => p.ShowHitAsync(this._player, hitInfo)).ConfigureAwait(false);
            }

            return hitInfo;
        }

        var healthToll = attributes[Stats.HealthLossAfterHit];
        var fullyRecoverHealthAfterHit = Rand.NextRandomBool(attributes[Stats.FullyRecoverHealthAfterHitChance]);

        var hit = new HitContext(hitInfo, attacker, effectiveSkill, isFinalStreakHit, healthToll, fullyRecoverHealthAfterHit);
        var commit = await this.HitAsync(hit).ConfigureAwait(false);
        if (commit.IsRejected)
        {
            // The life is already over: not even the effects of the hit apply.
            return null;
        }

        await this.ApplyAcceptedHitEffectsAsync(hit).ConfigureAwait(false);

        return hitInfo;
    }

    /// <summary>
    /// Applies the poison damage of a poison effect. While a monster is poisoned, it damages its health;
    /// a poisoned player is damaged on the shield when a player applied the poison.
    /// </summary>
    /// <param name="initialAttacker">The attacker which applied the poison.</param>
    /// <param name="damage">The damage.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask ApplyPoisonDamageAsync(IAttacker initialAttacker, uint damage)
    {
        var hitInfo = initialAttacker is Player
            ? new HitInfo(0, damage, DamageAttributes.Poison)
            : new HitInfo(damage, 0, DamageAttributes.Poison);

        await this.HitAsync(new HitContext(hitInfo, initialAttacker)).ConfigureAwait(false);
    }

    /// <summary>
    /// Applies damage to the player.
    /// </summary>
    /// <param name="attacker">The initial attacker.</param>
    /// <param name="damage">The damage.</param>
    /// <param name="damageAttributes">The damage attributes.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask ApplyDamageAsync(IAttacker attacker, uint damage, DamageAttributes damageAttributes = DamageAttributes.Undefined)
    {
        await this.HitAsync(new HitContext(this._player.GetHitInfo(damage, damageAttributes, attacker), attacker)).ConfigureAwait(false);
    }

    /// <summary>
    /// Is called after the player killed a <see cref="Monster"/>.
    /// Adds recovered mana and health to the player attributes.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask AfterKilledMonsterAsync()
    {
        if (!this._player.TryGetVitals(out _) || this._player.Attributes is not { } attributes)
        {
            return;
        }

        foreach (var recoverAfterMonsterKill in Stats.AfterMonsterKillRegenerationAttributes)
        {
            var additionalValue = (uint)((attributes[recoverAfterMonsterKill.RegenerationMultiplier] * attributes[recoverAfterMonsterKill.MaximumAttribute]) + attributes[recoverAfterMonsterKill.AbsoluteAttribute]);
            await this._player.RestoreWholePointsAsync(recoverAfterMonsterKill.CurrentAttribute, additionalValue).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Applies the health which the player pays for a hit it dealt, e.g. a skill's toll, and lets it
    /// die when the cost took the last health.
    /// </summary>
    /// <param name="amount">The health which the player pays.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask ApplyHealthTollAsync(float amount)
    {
        if (amount <= 0 || !this._player.TryGetVitals(out var vitals))
        {
            return;
        }

        var (commit, changes) = vitals.TakeHealthToll(amount);
        await this._player.PublishStatChangesAsync(changes).ConfigureAwait(false);
        if (!commit.IsLethal)
        {
            return;
        }

        var hitInfo = default(HitInfo);
        await this.CompleteDeathAsync(vitals, null, hitInfo, null).ConfigureAwait(false);
    }

    /// <summary>
    /// Completes a lethal hit which was deferred while changing map, including the rollback when the
    /// deferred death can't be announced either.
    /// </summary>
    /// <param name="killer">The killer, if any.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal async ValueTask CompletePendingDeathAsync(IAttacker? killer)
    {
        if (await this.AnnounceDeathAsync(killer).ConfigureAwait(false))
        {
            return;
        }

        // The deferred death could not be announced either. Without this rollback the vitals stay
        // death-owned without a life token, so no respawn is scheduled and potions and regeneration stay
        // blocked. A later hit can retry the death instead.
        if (this._player.TryGetVitals(out var vitals))
        {
            this.RollbackUnannouncedDeath(vitals);
        }
    }

    /// <summary>
    /// Announces a death which was already committed to the vitals.
    /// </summary>
    /// <param name="killer">The killer, if any.</param>
    /// <returns><c>true</c> if the death was announced; otherwise, <c>false</c>.</returns>
    internal async ValueTask<bool> AnnounceDeathAsync(IAttacker? killer)
    {
        // A trade keeps the player in a state of its own, and its backup must be returned before the
        // death is announced: the offer belongs back in the inventory of a corpse. It also has to
        // happen first, because the cancellation moves the participants back into the world, which
        // is the state this death advances from.
        if (this._player.TradeSession is { } tradeSession)
        {
            await tradeSession.CancelIfNotEndedAsync().ConfigureAwait(false);
        }

        if (!await this._respawnCoordinator.TryEnterDeadStateAsync(killer).ConfigureAwait(false))
        {
            // A death which happens during a map change is recorded and completed when the client
            // arrives. It keeps the ownership of the life, so the caller must not roll it back.
            return this._player.CurrentLifeState == LifeState.DeathPending;
        }

        // Claim the life before the first await: a logout in this window cancels the pending respawn and
        // keeps the safezone relocation, see HandleMoveToNextSafezoneAsync.
        if (await this._respawnCoordinator.BeginDeathAsync().ConfigureAwait(false) is not { } life)
        {
            await this._respawnCoordinator.RecoverFromUnrespawnableDeathAsync().ConfigureAwait(false);
            return false;
        }

        await this.PrepareCorpseAsync().ConfigureAwait(false);
        await this.NotifyDeathAsync(killer, life).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Clears the interactions and movement of a corpse.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask PrepareCorpseAsync()
    {
        // The corpse keeps neither a dialog nor a pending party request. The trade is closed above.
        // The lock keeps this in step with a session which is still being prepared.
        using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            this._player.ClearOpenedNpc();
            this._player.ClearPartyInvitation();
        }

        await this._player.StopWalkingAsync().ConfigureAwait(false);
        await this._player.ResetPetBehaviorAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Notifies the plugins and observers about a death and raises the <see cref="Player.Died"/> event.
    /// </summary>
    /// <param name="killer">The killer, if any.</param>
    /// <param name="life">The life token of the death.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask NotifyDeathAsync(IAttacker? killer, LifeToken life)
    {
        await this._player.ForEachWorldObserverAsync<IObjectGotKilledPlugIn>(p => p.ObjectGotKilledAsync(this._player, killer), true).ConfigureAwait(false);

        // The kill point is notified after the world observers, as before: the death animation reaches
        // the clients before the messages of plugins like PlayerKillerStatePlugIn.
        if (this._player.GameContext.PlugInManager.GetPlugInPoint<IAttackableGotKilledPlugIn>() is { } plugInPoint)
        {
            await plugInPoint.AttackableGotKilledAsync(this._player, killer).ConfigureAwait(false);
        }

        // TODO: Drop items
        if (life.Death is { } deathInformation)
        {
            this._player.RaiseDied(deathInformation);
        }
    }

    /// <summary>
    /// Applies a hit to the player and publishes the changes of its current values. A hit can only
    /// take the life it was applied to; a hit on a life which is already over is rejected.
    /// </summary>
    /// <param name="hit">The hit.</param>
    /// <returns>The commit which tells whether the hit took effect.</returns>
    private async ValueTask<HitCommit> HitAsync(HitContext hit)
    {
        if (!this._player.TryGetVitals(out var vitals))
        {
            // The character left the game while the hit was in flight.
            return HitCommit.Rejected;
        }

        var hitInfo = hit.HitInfo;
        var (commit, changes) = vitals.TakeHit(hitInfo, hit.HealthToll, hit.FullyRecoverHealthAfterHit);
        await this._player.PublishStatChangesAsync(changes).ConfigureAwait(false);
        if (commit.IsRejected)
        {
            return commit;
        }

        this._summon.RegisterHit(hit.Attacker);

        if (commit.Split.ShieldBroke
            && commit.Split.HealthDamage > this._player.Attributes![Stats.MaximumHealth] * this._player.Attributes[Stats.OverShieldBurstDamageRatio]
            && this._player.CurrentMiniGame?.Definition.Type != MiniGameType.ChaosCastle)
        {
            await this._player.ForEachWorldObserverAsync<IShowEffectPlugIn>(p => p.ShowEffectAsync(this._player, IShowEffectPlugIn.EffectType.ShieldBurst), true).ConfigureAwait(false);
        }

        if (hit.IsFinalStreakHit.HasValue)
        {
            hitInfo.Attributes |= DamageAttributes.RageFighterStreakHit;

            if (hit.IsFinalStreakHit.Value || commit.IsLethal)
            {
                hitInfo.Attributes |= DamageAttributes.RageFighterStreakFinalHit;
            }
        }

        await this._player.InvokeViewPlugInAsync<IShowHitPlugIn>(p => p.ShowHitAsync(this._player, hitInfo)).ConfigureAwait(false);
        if (hit.Attacker is IWorldObserver observer)
        {
            await observer.InvokeViewPlugInAsync<IShowHitPlugIn>(p => p.ShowHitAsync(this._player, hitInfo)).ConfigureAwait(false);
        }

        if (this._player.GameContext.PlugInManager.GetPlugInPoint<IAttackableGotHitPlugIn>() is { } hitPlugInPoint)
        {
            await hitPlugInPoint.AttackableGotHitAsync(this._player, hit.Attacker, hitInfo).ConfigureAwait(false);
        }

        if (commit.IsLethal)
        {
            await this.CompleteDeathAsync(vitals, hit.Attacker, hitInfo, hit.Skill?.Skill).ConfigureAwait(false);
        }

        return commit;
    }

    /// <summary>
    /// Records the death of this player, so that the death event names the killer and the final hit.
    /// </summary>
    /// <param name="killer">The killer, if any.</param>
    /// <param name="finalHit">The final hit.</param>
    /// <param name="skillNumber">The number of the skill which dealt the final hit.</param>
    private void RecordDeath(IAttacker? killer, HitInfo finalHit, short skillNumber)
    {
        this._player.RecordDeath(new DeathInformation(killer?.Id ?? 0, killer?.GetName() ?? string.Empty, finalHit, skillNumber));
    }

    /// <summary>
    /// Takes ownership of a death which was already committed to the vitals and announces it. When the
    /// announcement can't be made (e.g. the player can't reach <see cref="PlayerState.Dead"/>), the
    /// ownership is rolled back so that a later hit can retry it.
    /// </summary>
    /// <param name="vitals">The vitals which committed the death.</param>
    /// <param name="killer">The killer, if any.</param>
    /// <param name="hitInfo">The final hit.</param>
    /// <param name="skill">The skill which dealt the final hit.</param>
    private async ValueTask CompleteDeathAsync(PlayerVitals vitals, IAttacker? killer, HitInfo hitInfo, Skill? skill)
    {
        this.RecordDeath(killer, hitInfo, skill?.Number ?? 0);
        try
        {
            if (!await this.AnnounceDeathAsync(killer).ConfigureAwait(false))
            {
                // Only the state advance can fail here; roll back the committed death so that a
                // later hit can retry it.
                this.RollbackUnannouncedDeath(vitals);
            }
        }
        catch (Exception ex)
        {
            // A failure after the state already advanced to Dead must not undo the death: doing so
            // would leave a dead player with an un-owned death, so regeneration and potions could
            // heal it. LastDeath is left in place, because Died handlers may already have read it.
            this._player.Logger.LogError(ex, "Announcing the death of {Player} failed.", this._player);
            throw;
        }
    }

    /// <summary>
    /// Gives up a death which was already committed to the vitals but could not be announced, so that
    /// the vitals don't stay death-owned without a respawn. A later hit can then retry the death.
    /// </summary>
    /// <param name="vitals">The vitals which committed the death.</param>
    private void RollbackUnannouncedDeath(PlayerVitals vitals)
    {
        vitals.RollbackDeath();
        this._player.ForgetDeath();
        this._player.Logger.LogWarning("Rolled back the death of {Player}, because it could not be announced.", this._player);
    }

    /// <summary>
    /// Applies the effects which follow an accepted hit: frozen/asleep shortening, mana recovery/toll
    /// and the attacker's own after-hit handling.
    /// </summary>
    private async ValueTask ApplyAcceptedHitEffectsAsync(HitContext hit)
    {
        if (this._player.Attributes is not { } attributes)
        {
            return;
        }

        await this._player.ShortenFrozenAndClearAsleepAsync().ConfigureAwait(false);
        await this.ApplyManaAfterHitAsync(hit.HitInfo, attributes).ConfigureAwait(false);
        await this.ApplySurrogateAndAttackerEffectsAsync(hit).ConfigureAwait(false);
    }

    /// <summary>
    /// Applies the mana toll or recovery of an accepted hit.
    /// </summary>
    private async ValueTask ApplyManaAfterHitAsync(HitInfo hitInfo, IAttributeSystem attributes)
    {
        var manaFullyRecovered = Rand.NextRandomBool(attributes[Stats.FullyRecoverManaAfterHitChance]);
        if (hitInfo.ManaToll > 0 || manaFullyRecovered)
        {
            await this._player.ApplyVitalsAsync(vitals => vitals.ApplyManaAfterHit(hitInfo.ManaToll, manaFullyRecovered)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Applies the after-hit effects of a surrogate or a player attacker.
    /// </summary>
    private async ValueTask ApplySurrogateAndAttackerEffectsAsync(HitContext hit)
    {
        if (hit.Attacker as IPlayerSurrogate is { } playerSurrogate)
        {
            await playerSurrogate.AfterHitTargetAsync(hit.HitInfo.TotalDamage, this._player).ConfigureAwait(false);
        }

        if (hit.Attacker is Player attackerPlayer)
        {
            await attackerPlayer.ApplyAttackerHitTargetEffectsAsync(this._player, hit.HitInfo, hit.Skill).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Determines whether a plugin prevents the attacking player, or the owner of the attacking pet,
    /// from damaging this player.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <returns><c>true</c>, if the attack is prevented; otherwise, <c>false</c>.</returns>
    private bool IsAttackPreventedByPlugIns(IAttacker attacker)
    {
        if ((attacker as Player ?? (attacker as IPlayerSurrogate)?.Owner) is not { } attackerPlayer
            || attackerPlayer == this._player
            || this._player.GameContext.PlugInManager.GetPlugInPoint<IPlayerAttackRestrictionPlugIn>() is not { } plugInPoint)
        {
            return false;
        }

        var eventArgs = new CancelEventArgs();
        plugInPoint.CheckAttack(attackerPlayer, this._player, eventArgs);
        return eventArgs.Cancel;
    }

    /// <summary>
    /// Determines whether the attack is prevented, because PvP is disabled on this server.
    /// </summary>
    /// <remarks>
    /// Attacks of monsters are never prevented by this, unless they are summoned by a player.
    /// Fights which both sides joined on purpose remain possible: battle zones, mini games which allow
    /// player killing, duels, guild wars, and the fights which are exempted from the player killer
    /// penalty by plugins, e.g. the ones of the castle siege.
    /// </remarks>
    /// <param name="attacker">The attacker.</param>
    /// <returns><c>true</c>, if the attack is prevented; otherwise, <c>false</c>.</returns>
    private bool IsAttackPreventedByDisabledPvp(IAttacker attacker)
    {
        if (this._player.GameContext.PvpEnabled
            || attacker.GetResponsiblePlayer() is not { } attackerPlayer
            || attackerPlayer == this._player
            || this._player.CurrentMap?.Definition.BattleZone is not null)
        {
            return false;
        }

        if (this._player.CurrentMiniGame is { } miniGame)
        {
            return !miniGame.AllowPlayerKilling;
        }

        var isGuildWarEnemy = attackerPlayer.GuildWarContext is { State: GuildWarState.Started } attackerWar
                              && this._player.GuildWarContext is { } playerWar
                              && attackerWar.Score == playerWar.Score
                              && attackerWar.Team != playerWar.Team;

        return !isGuildWarEnemy
               && !attackerPlayer.IsDuelOpponent(this._player)
               && !attackerPlayer.IsExemptedFromPlayerKillPenalty(this._player);
    }

    /// <summary>
    /// The data of a hit which is applied to this player.
    /// </summary>
    /// <param name="HitInfo">The damage of the hit and the attributes which describe it.</param>
    /// <param name="Attacker">The attacker.</param>
    /// <param name="Skill">The skill entry which caused the hit, if any.</param>
    /// <param name="IsFinalStreakHit">
    /// <c>null</c> when the hit isn't part of a rage fighter multiple hit skill; otherwise, <c>true</c> for
    /// the final hit of the streak.
    /// </param>
    /// <param name="HealthToll">The health which the player pays before the damage is applied.</param>
    /// <param name="FullyRecoverHealthAfterHit">Whether the health is fully recovered before the damage is applied.</param>
    internal readonly record struct HitContext(
        HitInfo HitInfo,
        IAttacker Attacker,
        SkillEntry? Skill = null,
        bool? IsFinalStreakHit = null,
        float HealthToll = 0,
        bool FullyRecoverHealthAfterHit = false);
}
