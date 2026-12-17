// <copyright file="PlayerCombat.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.ComponentModel;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The combat of a <see cref="Player"/>: attacking, taking hits, dying and the wear of its items.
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

    private readonly MoveItemAction _moveAction = new();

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

        await this.ClaimDeathAsync(vitals, null, hitInfo, null).ConfigureAwait(false);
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

        if (!this._player.GameContext.PvpEnabled && this._player.CurrentMap?.Definition.BattleZone == null &&
            this._player.CurrentMiniGame?.AllowPlayerKilling is false)
        {
            return null;
        }

        var effectiveSkill = skill;
        if (Rand.NextRandomBool(attacker.Attributes[Stats.CrystalSwordIceChance])
            && this._player.GameContext.Configuration.Skills.FirstOrDefault(s => s.Number == SkillConstants.Ice) is { } ice)
        {
            effectiveSkill = new SkillEntry { Skill = ice };
        }

        var hitInfo = await attacker.CalculateDamageAsync(this._player, effectiveSkill, isCombo, damageFactor).ConfigureAwait(false);

        if (effectiveSkill?.Skill is not { } attackSkill || attackSkill.DamageType != DamageType.Fenrir)
        {
            attacker.ApplyAmmunitionConsumption(hitInfo);
        }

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
    /// Is called after the player successfully hit a target.
    /// </summary>
    /// <param name="targetDefense">The target's defense.</param>
    /// <param name="skill">The attacking skill.</param>
    /// <param name="target">The target player.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask AfterHitTargetAsync(float targetDefense, SkillEntry? skill, Player? target = null)
    {
        var attributes = this._player.Attributes!;
        var healthToll = attributes[Stats.HealthLossAfterDealtHit] + (target?.Attributes?[Stats.HealthLossInflictedOnAttacker] ?? 0);
        if (skill?.EnsureSkillAttributes(attributes) is { } skillAttributes && skillAttributes[Stats.SkillHealthLossAfterDealtHit] > 0)
        {
            healthToll += skillAttributes[Stats.SkillHealthLossAfterDealtHit];
        }

        await this.ApplyHealthTollAsync(healthToll).ConfigureAwait(false);
        await this.DecreaseWeaponDurabilityAfterHitAsync(targetDefense, skill?.Skill?.DamageType ?? DamageType.Physical).ConfigureAwait(false);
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
        await this.ClaimDeathAsync(vitals, null, hitInfo, null).ConfigureAwait(false);
    }

    /// <summary>
    /// Decreases the dark raven durability after it has attacked.
    /// </summary>
    /// <remarks>
    /// A raven's durability only decreases after it attacks, or if it's the target of a fenrir skill effect.
    /// In other words, it's more like a weapon than a pet.
    /// </remarks>
    /// <param name="damage">The damage dealt.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask DecreaseRavenDurabilityAfterHitAsync(float damage)
    {
        var item = this._player.Inventory?.GetItem(InventoryConstants.RightHandSlot);
        if (item is null || !item.IsTrainablePet() || item.Durability == 0 || this._player.Attributes is not { } attributes)
        {
            return;
        }

        double hitsPerOneItemDurability = this._player.GameContext.Configuration.HitsPerOneItemDurability;

        // A raven survives more hits than a regular item: the original implementation used 800 hits per
        // point of durability while the configuration default is 564, so the same relative factor keeps
        // the configuration meaningful.
        hitsPerOneItemDurability *= 800f / 564;

        // The original implementation decreases a flat 2% per hit, regardless of the configured damage
        // per durability, and scales it with the trainable pet duration increase instead.
        var decrement = damage * 0.02 / (hitsPerOneItemDurability + attributes[Stats.TrainablePetDurationIncrease]);
        await this.DecreaseItemDurabilityAsync(item, decrement).ConfigureAwait(false);

        if (item.Durability == 0.0)
        {
            // A raven which ran out of durability loses a tenth of its experience, but never drops below
            // the experience of its current level.
            var minimumExp = item.Definition!.GetExperienceOfPetLevel(item.Level, item.Definition!.MaximumItemLevel);
            item.PetExperience = (int)Math.Max((int)(item.PetExperience * 0.9), minimumExp);
            await this._player.ResetPetBehaviorAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Decreases an item's durability and raises the <see cref="InventoryStorage.EquippedItemsChanged"/> event, if justified.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="decrement">The decrement.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask DecreaseItemDurabilityAsync(Item item, double decrement)
    {
        if (this._player.Attributes?[Stats.ItemDurabilityProtection] > 0
            && item.ItemSlot != InventoryConstants.PetSlot
            && !item.IsTrainablePet())
        {
            // E.g. the Talisman of Item Protection keeps the durability of all equipped items, except pets.
            return;
        }

        var previousFactor = item.GetCurrentDurabilityFactor();
        if (item.DecreaseDurability(decrement))
        {
            await this._player.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(item, false)).ConfigureAwait(false);
        }

        if (previousFactor != item.GetCurrentDurabilityFactor())
        {
            await this._player.Inventory!.AsInventoryStorage!.RaiseEquippedItemsChangedAsync(item, true, true).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Determines the defense which a defensive item contributes to the durability loss of a hit.
    /// </summary>
    /// <param name="item">The defensive item.</param>
    /// <param name="attributes">The attributes of the player who wears it.</param>
    /// <returns>The relevant defense, or <c>null</c> when the item takes no wear from a hit.</returns>
    internal static DefenseItemWear? DetermineDefenseItemWear(Item item, ItemAwareAttributeSystem attributes)
    {
        if (item.IsShield())
        {
            // A shield absorbs the damage with its own attribute, and it wears slower than its value
            // suggests: the original implementation multiplies its defense by 5.
            return new DefenseItemWear(attributes[Stats.DefenseShield], 5);
        }

        if (!attributes.ItemPowerUps.TryGetValue(item, out var itemPowerUps))
        {
            return null;
        }

        var defense = attributes.GetComposableAttribute(Stats.DefenseBase)?.Elements
            .Where(e => e.AggregateType == AggregateType.AddRaw && itemPowerUps.Contains(e))
            .Sum(e => e.Value) ?? 0;

        return defense > 0
            ? new DefenseItemWear(defense, GetArmorWearFactor(attributes))
            : null;
    }

    /// <summary>
    /// Determines how a weapon wears when its owner attacks with it.
    /// </summary>
    /// <param name="weapon">The weapon which was used.</param>
    /// <param name="attributes">The attributes of the player who used it.</param>
    /// <returns>How the weapon's damage and the target's defense count for the wear.</returns>
    internal static WeaponWear DetermineWeaponWear(Item weapon, ItemAwareAttributeSystem attributes)
    {
        if (weapon.IsWizardryWeapon(out _) && !weapon.CanHaveSkill())
        {
            return MagicWeaponWear(Stats.StaffRise);
        }

        if (weapon.IsBook(out _))
        {
            return MagicWeaponWear(Stats.BookRise);
        }

        // The right weapon of a double wielder is compared with its own damage contribution, because
        // the left weapon has its own wear.
        var damageAttribute = attributes[Stats.HasDoubleWield] > 0 && weapon.ItemSlot == InventoryConstants.RightHandSlot
            ? Stats.MinPhysBaseDmgByRightWeapon
            : Stats.MinimumPhysBaseDmgByWeapon;

        // A physical weapon's wear counts the target's defense twice, and bows and crossbows survive
        // more hits per point of durability: 780 instead of the configured 564 (original values).
        var hitsFactor = attributes[Stats.ArcheryAttackMode] > 0 ? 780f / 564 : 1;
        return new WeaponWear(damageAttribute, DefenseFactor: 2, DamageFactor: 1.5, HitsFactor: hitsFactor);
    }

    /// <summary>
    /// Completes a lethal hit which was deferred while changing map, including the rollback when the
    /// deferred death can't be announced either.
    /// </summary>
    /// <param name="killer">The killer, if any.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal async ValueTask CompletePendingDeathAsync(IAttacker? killer)
    {
        if (await this.OnDeathAsync(killer).ConfigureAwait(false))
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
    internal async ValueTask<bool> OnDeathAsync(IAttacker? killer)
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

        // The corpse keeps neither a dialog nor a pending party request. The trade is closed above.
        // The lock keeps this in step with a session which is still being prepared.
        using (await this._player.PlayerState.LockAsync().ConfigureAwait(false))
        {
            this._player.ClearOpenedNpc();
            this._player.ClearPartyInvitation();
        }

        await this._player.StopWalkingAsync().ConfigureAwait(false);
        await this._player.ResetPetBehaviorAsync().ConfigureAwait(false);

        // Schedule before the kill notifications: a throwing plug-in must not leave the player dead
        // without a respawn.
        _ = this._respawnCoordinator.ScheduleRespawnAfterDeathAsync(this._mapTransitions, life);

        await this._player.ForEachWorldObserverAsync<IObjectGotKilledPlugIn>(p => p.ObjectGotKilledAsync(this._player, killer), true).ConfigureAwait(false);

        // TODO: Drop items
        if (this._player.GameContext.PlugInManager.GetPlugInPoint<IAttackableGotKilledPlugIn>() is { } plugInPoint)
        {
            await plugInPoint.AttackableGotKilledAsync(this._player, killer).ConfigureAwait(false);
        }

        if (life.Death is { } deathInformation)
        {
            this._player.RaiseDied(deathInformation);
        }

        return true;
    }

    /// <summary>
    /// Reads the item duration increase attribute and falls back to <c>1</c> when it is not set.
    /// </summary>
    /// <param name="attributes">The attributes of the player.</param>
    /// <param name="stat">The duration increase attribute.</param>
    /// <returns>The configured increase, or <c>1</c> when the attribute is <c>0</c>.</returns>
    private static float GetItemDurationIncrease(IAttributeSystem attributes, AttributeDefinition stat)
    {
        var increase = attributes[stat];
        return increase > 0 ? increase : 1;
    }

    /// <summary>
    /// Determines how strongly the defense of an armor item counts against the wear of a hit.
    /// </summary>
    /// <param name="attributes">The attributes of the player who wears the item.</param>
    /// <returns>The factor of the character class; a higher factor makes the item wear slower.</returns>
    /// <remarks>
    /// The values are taken from the original implementation: archers wear their armor with factor 2,
    /// dark lords 6, magic gladiators 7 and every other class 3.
    /// </remarks>
    private static int GetArmorWearFactor(IAttributeSystem attributes)
    {
        if (attributes[Stats.ArcheryMinDmg] > 0)
        {
            return 2;
        }

        if (attributes[Stats.TotalLeadership] > 0)
        {
            return 6;
        }

        if (attributes[Stats.SkillMultiplier] > 1 && attributes[Stats.WizardryAttackDamageIncrease] > 0)
        {
            return 7;
        }

        return 3;
    }

    /// <summary>
    /// Determines how a magic weapon wears.
    /// </summary>
    /// <param name="damageAttribute">The attribute which holds the damage of the magic weapon.</param>
    /// <returns>How the weapon's damage and the target's defense count for the wear.</returns>
    /// <remarks>
    /// The values are those of the original implementation: the weapon's rise value counts 1.33 times,
    /// the weapon survives 1056 hits per point of durability instead of the configured 564, and the
    /// target's defense counts only once.
    /// </remarks>
    private static WeaponWear MagicWeaponWear(AttributeDefinition damageAttribute)
        => new(damageAttribute, DefenseFactor: 1, DamageFactor: 1.33, HitsFactor: 1056f / 564);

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

        this._player.GameContext.PlugInManager.GetPlugInPoint<IAttackableGotHitPlugIn>()?.AttackableGotHit(this._player, hit.Attacker, hitInfo);

        if (commit.IsLethal)
        {
            await this.ClaimDeathAsync(vitals, hit.Attacker, hitInfo, hit.Skill?.Skill).ConfigureAwait(false);
        }

        if (hitInfo.Attributes.HasFlag(DamageAttributes.Poison)
            || hitInfo.Attributes.HasFlag(DamageAttributes.Bleed))
        {
            // Neither Poison nor Bleed damage reflect to the attacker.
            return commit;
        }

        if (hit.Attacker is IAttackable or AttackerSurrogate)
        {
            this.ReflectDamage(hitInfo, hit.Attacker);
        }

        return commit;
    }

    /// <summary>
    /// Reflects the damage of the hit to the attacker, as the reflection attributes of this player define it.
    /// </summary>
    /// <param name="hitInfo">The hit.</param>
    /// <param name="attacker">The attacker which receives the reflected damage.</param>
    private void ReflectDamage(HitInfo hitInfo, IAttacker attacker)
    {
        var attackableAttacker = attacker is AttackerSurrogate surrogate ? surrogate.Owner : (IAttackable)attacker;

        var reflectPercentage = this._player.Attributes![Stats.DamageReflection];
        if (reflectPercentage > 0)
        {
            HitReflector.ReflectAfterDelay(this._player, attackableAttacker, hitInfo.TotalDamage * reflectPercentage);
        }

        if (attacker is not AttackerSurrogate)
        {
            // Raven does not cause full reflect.
            var fullReflectChance = this._player.Attributes[Stats.FullyReflectDamageAfterHitChance];
            if (fullReflectChance > 0 && Rand.NextRandomBool(fullReflectChance))
            {
                var reflectedDamage = attackableAttacker is Player
                    ? hitInfo.TotalDamage
                    : attackableAttacker.Attributes[Stats.MaximumPhysBaseDmg];
                HitReflector.ReflectAfterDelay(this._player, attackableAttacker, reflectedDamage);
            }
        }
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
    private async ValueTask ClaimDeathAsync(PlayerVitals vitals, IAttacker? killer, HitInfo hitInfo, Skill? skill)
    {
        this.RecordDeath(killer, hitInfo, skill?.Number ?? 0);
        try
        {
            if (!await this.OnDeathAsync(killer).ConfigureAwait(false))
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
    /// Applies the effects which follow an accepted hit: frozen/asleep shortening, mana recovery/toll,
    /// item durability loss and the attacker's own after-hit handling.
    /// </summary>
    private async ValueTask ApplyAcceptedHitEffectsAsync(HitContext hit)
    {
        if (this._player.Attributes is not { } attributes)
        {
            return;
        }

        await this.ShortenFrozenAndClearAsleepAsync(attributes).ConfigureAwait(false);
        await this.ApplyManaAfterHitAsync(hit.HitInfo, attributes).ConfigureAwait(false);
        await this.DecreaseItemDurabilityAfterHitAsync(hit).ConfigureAwait(false);
        await this.ApplySurrogateAndAttackerEffectsAsync(hit, attributes).ConfigureAwait(false);
    }

    /// <summary>
    /// Shortens the frozen effect and clears the asleep effect after an accepted hit.
    /// </summary>
    private async ValueTask ShortenFrozenAndClearAsleepAsync(IAttributeSystem attributes)
    {
        if (attributes[Stats.IsFrozen] > 0)
        {
            await this._player.MagicEffectList.ShortenEffectsProducingSpecificStatAsync(Stats.IsFrozen, 1).ConfigureAwait(false);
        }

        if (attributes[Stats.IsAsleep] > 0)
        {
            await this._player.MagicEffectList.ClearAllEffectsProducingSpecificStatAsync(Stats.IsAsleep).ConfigureAwait(false);
        }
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
    /// Decreases the durability of the player's equipped items after an accepted hit.
    /// </summary>
    /// <param name="hit">The accepted hit.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask DecreaseItemDurabilityAfterHitAsync(HitContext hit)
    {
        // A player's hit is measured by its damage, so that a strong hit wears the items more. The hit
        // of a monster is measured by its base damage instead, because its damage depends on the target.
        bool isPvpDamage = hit.Attacker is Player or IPlayerSurrogate;
        float damage = isPvpDamage ? hit.HitInfo.TotalDamage : hit.Attacker.Attributes[Stats.MinimumPhysBaseDmg];

        if (!isPvpDamage)
        {
            var randomDefensiveItem = this._player.Inventory?.EquippedItems.Where(ItemExtensions.IsDefensiveItem).SelectRandom();
            if (randomDefensiveItem is { Durability: > 0.0 })
            {
                await this.DecreaseDefenseItemDurabilityAsync(randomDefensiveItem, damage).ConfigureAwait(false);
            }
        }

        if (hit.Skill?.Skill?.DamageType == DamageType.Fenrir)
        {
            // A fenrir skill effect takes half of the durability of one of the items which can be hit.
            var randomItem = this._player.Inventory?.EquippedItems.Where(i => i.ItemSlot <= InventoryConstants.BootsSlot).SelectRandom();
            if (randomItem is { Durability: > 0.0 })
            {
                await this.DecreaseItemDurabilityAsync(randomItem, randomItem.Durability * 0.5).ConfigureAwait(false);
            }
        }

        if (Rand.NextRandomBool(hit.Skill?.Attributes?[Stats.RagefulBlowMasteryDurabilityDecChance] ?? 0))
        {
            var randomArmorItem = this._player.Inventory?.EquippedItems.Where(ItemExtensions.IsArmorItem).SelectRandom();
            if (randomArmorItem is { Durability: > 0.0 })
            {
                await this.DecreaseItemDurabilityAsync(
                    randomArmorItem,
                    randomArmorItem.GetMaximumDurabilityOfOnePiece() * this._player.Attributes![Stats.DurabilityReductionFactor])
                .ConfigureAwait(false);
            }
        }

        if (this._player.Inventory?.GetItem(InventoryConstants.PetSlot) is { Durability: > 0.0 } pet)
        {
            await this.DecreasePetDurabilityAsync(pet, hit.HitInfo.PetDamage).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Applies the after-hit effects of a surrogate or a player attacker.
    /// </summary>
    private async ValueTask ApplySurrogateAndAttackerEffectsAsync(HitContext hit, IAttributeSystem attributes)
    {
        if (hit.Attacker as IPlayerSurrogate is { } playerSurrogate)
        {
            await playerSurrogate.AfterHitTargetAsync(hit.HitInfo.TotalDamage, this._player).ConfigureAwait(false);
        }

        if (hit.Attacker is Player attackerPlayer)
        {
            await attackerPlayer.AfterHitTargetAsync(attributes[Stats.DefenseFinal], hit.Skill, this._player).ConfigureAwait(false);

            if (this._player.IsAlive && Rand.NextRandomBool(attackerPlayer.Attributes![Stats.MaceMasteryStunChance]))
            {
                await attackerPlayer.ApplyMaceMasteryStunEffectAsync(this._player).ConfigureAwait(false);
            }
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
    /// Decreases the durability of a defensive item which took a hit.
    /// </summary>
    /// <param name="targetItem">The item which took the hit.</param>
    /// <param name="damage">The damage of the hit.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask DecreaseDefenseItemDurabilityAsync(Item targetItem, float damage)
    {
        if (targetItem.Durability == 0 || this._player.Attributes is not { } attributes)
        {
            return;
        }

        if (DetermineDefenseItemWear(targetItem, attributes) is not { } wear)
        {
            return;
        }

        var itemDurationIncrease = GetItemDurationIncrease(attributes, Stats.WeaponAndArmorDurationIncrease);
        var damageToDefenseRatio = damage / (wear.Defense * wear.Factor);
        var decrement = damageToDefenseRatio / (this._player.GameContext.Configuration.DamagePerOneItemDurability * itemDurationIncrease);
        await this.DecreaseItemDurabilityAsync(targetItem, decrement).ConfigureAwait(false);
    }

    private async ValueTask DecreasePetDurabilityAsync(Item pet, float damage)
    {
        if (pet.Durability == 0 || pet.Definition is null || this._player.Attributes is not { } attributes)
        {
            return;
        }

        float itemDurationIncrease;
        var identifier = new ItemIdentifier(pet.Definition.Number, pet.Definition.Group);
        if (identifier == ItemConstants.DarkHorse)
        {
            itemDurationIncrease = attributes[Stats.TrainablePetDurationIncrease];
        }
        else if (identifier.Number >= ItemConstants.Demon.Number)
        {
            // Excludes cash shop pets: demon, spirit of guardian, rudolf, panda, unicorn, skeleton
            itemDurationIncrease = 1;
        }
        else
        {
            itemDurationIncrease = GetItemDurationIncrease(attributes, Stats.PetDurationIncrease);
        }

        // The damage factor of a pet is how strongly a hit wears it. The values are those of the original
        // implementation: an angel or rudolf wear three times as fast as an imp, dark horse or fenrir, a
        // dinorant ten times, a demon one and a half times.
        double damageFactor = identifier switch
        {
            var item when item == ItemConstants.Angel
                       || item == ItemConstants.Rudolf => 3,
            var item when item == ItemConstants.Imp
                       || item == ItemConstants.DarkHorse
                       || item == ItemConstants.Fenrir => 2,
            var item when item == ItemConstants.Dinorant => 10,
            var item when item == ItemConstants.Demon => 1.5,
            _ => 1,
        };

        double decrement;
        double damagePerOnePetDurability = this._player.GameContext.Configuration.DamagePerOnePetDurability;
        if (identifier == ItemConstants.DarkHorse)
        {
            // A dark horse wears continuously while it's used, so its base wear is spread over a much
            // longer distance: the original implementation used 1500 hits.
            decrement = 1 + (damage * damageFactor / damagePerOnePetDurability);
            decrement /= 1500 + itemDurationIncrease;
        }
        else if (identifier == ItemConstants.Fenrir)
        {
            // A fenrir is only worn by hits and wears slower for archers: the original implementation
            // divided by 200, or 160 for a character in archery attack mode.
            decrement = 1 + (damage * damageFactor / (damagePerOnePetDurability * itemDurationIncrease));
            decrement /= attributes[Stats.ArcheryMaxDmg] > 0 ? 160 : 200;
        }
        else
        {
            decrement = damage * damageFactor / (damagePerOnePetDurability * itemDurationIncrease);
        }

        await this.DecreaseItemDurabilityAsync(pet, decrement).ConfigureAwait(false);

        if (pet.Durability == 0.0)
        {
            if (identifier == ItemConstants.DarkHorse)
            {
                var minimumExp = pet.Definition!.GetExperienceOfPetLevel(pet.Level, pet.Definition.MaximumItemLevel);
                pet.PetExperience = (int)Math.Max((int)(pet.PetExperience * 0.9), minimumExp);
            }
            else
            {
                await this._player.DestroyInventoryItemAsync(pet).ConfigureAwait(false);
            }

            if ((identifier == ItemConstants.Dinorant || identifier == ItemConstants.DarkHorse || identifier == ItemConstants.Fenrir)
                && (this._player.CurrentMap?.Definition.MapRequirements.Any(req => req.Attribute == Stats.CanFly) ?? false)
                && attributes[Stats.CanFly] < 1)
            {
                if (this._player.Inventory?.GetItem(InventoryConstants.PetSlot) is null
                    && this._player.GameContext.Configuration.Items.FirstOrDefault(i =>
                        i.Group == ItemConstants.Dinorant.Group && i.Number == ItemConstants.Dinorant.Number) is { } dinorantDef
                    && this._player.Inventory?.FindItemsByDefinition(dinorantDef).FirstOrDefault() is { } dinorantItem)
                {
                    await this.MoveDinorantToPetSlotAsync(dinorantItem).ConfigureAwait(false);
                    if (this._player.Inventory.GetItem(InventoryConstants.PetSlot) == dinorantItem)
                    {
                        await this._player.InvokeViewPlugInAsync<IUpdateInventoryListPlugIn>(p => p.UpdateInventoryListAsync()).ConfigureAwait(false);
                        await this._player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.EquipmentHasChangedMessage)).ConfigureAwait(false);
                        return;
                    }
                }

                await this._player.StopWalkingAsync().ConfigureAwait(false);
                await this._player.WarpToSafezoneAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Moves the dinorant of an expired flying pet back into the pet slot, if there is one.
    /// </summary>
    /// <param name="dinorantItem">The dinorant.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask MoveDinorantToPetSlotAsync(Item dinorantItem)
    {
        await this._moveAction.MoveItemAsync(this._player, dinorantItem.ItemSlot, Storages.Inventory, InventoryConstants.PetSlot, Storages.Inventory).ConfigureAwait(false);
    }

    /// <summary>
    /// Decreases the durability of the weapon which the player attacked with.
    /// </summary>
    /// <param name="targetDefense">The defense of the target.</param>
    /// <param name="damageType">The damage type of the attack, which selects the weapon.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask DecreaseWeaponDurabilityAfterHitAsync(float targetDefense, DamageType damageType)
    {
        var weapon = this._player.Inventory?.GetRandomWeapon(damageType);
        if (weapon is null || weapon.Durability == 0 || this._player.Attributes is not { } attributes)
        {
            return;
        }

        var itemDurationIncrease = GetItemDurationIncrease(attributes, Stats.WeaponAndArmorDurationIncrease);

        if (!attributes.ItemPowerUps.TryGetValue(weapon, out var itemPowerUps))
        {
            return;
        }

        var wear = DetermineWeaponWear(weapon, attributes);
        var weaponAttributeValue = attributes.GetComposableAttribute(wear.DamageAttribute)?.Elements
            .Where(e => e.AggregateType == AggregateType.AddRaw && itemPowerUps.Contains(e))
            .Sum(e => e.Value) ?? 0;

        var weaponDamage = wear.DamageFactor * weaponAttributeValue;
        if (weaponDamage == 0)
        {
            return;
        }

        var defenseToDamageRatio = targetDefense * wear.DefenseFactor / weaponDamage;
        if (weapon.ItemOptions.FirstOrDefault(o => o.ItemOption?.PowerUpDefinition?.TargetAttribute == Stats.WeaponDurationIncrease) is { } opt
            && opt.ItemOption?.LevelDependentOptions.FirstOrDefault(o => o.Level == opt.Level)?.PowerUpDefinition is { } pu
            && pu.Boost?.ConstantValue is { } socketInc)
        {
            defenseToDamageRatio -= defenseToDamageRatio * socketInc.Value;
        }

        double hitsPerOneItemDurability = this._player.GameContext.Configuration.HitsPerOneItemDurability;
        hitsPerOneItemDurability *= wear.HitsFactor;
        var decrement = defenseToDamageRatio / (hitsPerOneItemDurability * itemDurationIncrease);
        await this.DecreaseItemDurabilityAsync(weapon, decrement).ConfigureAwait(false);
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

    /// <summary>
    /// The defense which a defensive item contributes to the durability loss of a hit.
    /// </summary>
    /// <param name="Defense">The defense of the item.</param>
    /// <param name="Factor">The factor by which the character class multiplies the defense; a higher
    /// factor makes the item wear slower.</param>
    internal readonly record struct DefenseItemWear(float Defense, int Factor);

    /// <summary>
    /// How a weapon wears when its owner attacks with it.
    /// </summary>
    /// <param name="DamageAttribute">The attribute which holds the part of the weapon's damage which the
    /// wear is compared to.</param>
    /// <param name="DefenseFactor">The factor by which the target's defense counts for the wear; a higher
    /// factor makes the weapon wear faster.</param>
    /// <param name="DamageFactor">The factor by which the weapon's damage counts against the wear.</param>
    /// <param name="HitsFactor">The factor which adapts the configured hits per one item durability to the
    /// weapon type.</param>
    internal readonly record struct WeaponWear(AttributeDefinition DamageAttribute, int DefenseFactor, double DamageFactor, float HitsFactor);
}
