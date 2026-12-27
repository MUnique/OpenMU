// <copyright file="AttackableExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Diagnostics.CodeAnalysis;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Extensions for <see cref="IAttackable"/>s. Contains the damage calculation.
/// </summary>
public static class AttackableExtensions
{
    private const short ExplosionMagicEffectNumber = 75;   // 0x4B

    private static readonly IDictionary<AttributeDefinition, AttributeDefinition> ReductionModifiers =
        new Dictionary<AttributeDefinition, AttributeDefinition>
        {
            { Stats.CurrentMana, Stats.ManaUsageReduction },
            { Stats.CurrentAbility, Stats.AbilityUsageReduction },
        };

    extension(IAttackable attackable)
    {
        /// <summary>
        /// Gets a value indicating whether this instance is a summoned monster.
        /// </summary>
        [SuppressMessage("StyleCop.CSharp.MaintainabilityRules", "SA1101:PrefixLocalCallsWithThis", Justification = "The receiver of an extension block can't be prefixed with 'this'.")]
        public bool IsSummonedMonster => attackable is Monster { SummonedBy: not null };
    }

    /// <summary>
    /// Gets the player who is responsible for an attack or a kill: the attacking player itself,
    /// the owner of an attacking pet like the Dark Raven, or the player who summoned an attacking monster.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <returns>The responsible player, or <c>null</c> when no player is behind the attacker.</returns>
    public static Player? GetResponsiblePlayer(this IAttacker? attacker)
    {
        return attacker switch
        {
            Player player => player,
            IPlayerSurrogate surrogate => surrogate.Owner,
            Monster { SummonedBy: { } summoner } => summoner,
            _ => null,
        };
    }

    /// <summary>
    /// Determines whether an attack is blocked because the target or the player attacker is in a safezone.
    /// </summary>
    /// <param name="target">The attack target.</param>
    /// <param name="attacker">The attacker.</param>
    /// <returns><c>true</c>, if the attack is blocked; otherwise, <c>false</c>.</returns>
    public static bool IsAttackBlockedBySafezone(this IAttackable target, IAttacker attacker)
    {
        if (target.IsAtSafezone())
        {
            return true;
        }

        var attackerPlayer = attacker as Player ?? (attacker as IPlayerSurrogate)?.Owner;
        return attackerPlayer?.IsAtSafezone() is true;
    }

    /// <summary>
    /// Calculates the damage using a skill.
    /// </summary>
    /// <param name="attacker">The object that is attacking.</param>
    /// <param name="defender">The object that is defending.</param>
    /// <param name="skill">The skill that is used.</param>
    /// <param name="isCombo">If set to <c>true</c>, the damage gets increased by a combo bonus.</param>
    /// <param name="damageFactor">The damage factor.</param>
    /// <returns>
    /// The hit information.
    /// </returns>
    public static async ValueTask<HitInfo> CalculateDamageAsync(this IAttacker attacker, IAttackable defender, SkillEntry? skill, bool isCombo, double damageFactor = 1.0)
    {
        var gameConfiguration = GetGameConfiguration(attacker, defender);
        if (!attacker.IsAttackSuccessfulTo(defender, gameConfiguration))
        {
            return new HitInfo(0, 0, DamageAttributes.Undefined, 0, 0, skill);
        }

        Player? attackerPlayer = attacker is AttackerSurrogate surrogate ? surrogate.Owner : (attacker is Player player ? player : null);
        bool isPvp = attackerPlayer is not null && defender is Player;
        bool isClassicPvp = isPvp && defender.Attributes[Stats.MaximumShield] == 0;
        bool isClassicPvpDuel = isClassicPvp && attackerPlayer!.IsDuelOpponent((Player)defender);
        var duelDmgDec = isClassicPvpDuel ? attackerPlayer!.DuelRoom?.ClassicPvpDamageMultiplier ?? 1 : 1;

        DamageAttributes attributes = DamageAttributes.Undefined;
        bool isCriticalHit = Rand.NextRandomBool(attacker.Attributes[Stats.CriticalDamageChance]);
        bool isExcellentHit = Rand.NextRandomBool(attacker.Attributes[Stats.ExcellentDamageChance]);
        bool isIgnoringDefense = Rand.NextRandomBool(attacker.Attributes[Stats.DefenseIgnoreChance]);

        var defense = 0;
        if (isIgnoringDefense)
        {
            attributes |= DamageAttributes.IgnoreDefense;
        }
        else
        {
            var defenseAttribute = defender.GetDefenseAttribute(attacker);
            defense = (int)((defender.Attributes[defenseAttribute] + defender.Attributes[Stats.GreaterDefenseBonus]) * defender.Attributes[Stats.DefenseDecrement]);
            if (defense < 0)
            {
                defense = 0;
            }
        }

        attacker.GetBaseDmg(skill, out int baseMinDamage, out int baseMaxDamage, out DamageType damageType);
        int dmg;
        if (damageType == DamageType.Physical)
        {
            if (isExcellentHit)
            {
                dmg = (int)((baseMaxDamage * gameConfiguration.ExcellentDamageMultiplier) + attacker.Attributes[Stats.ExcellentDamageBonus]);
                dmg += (int)(attacker.Attributes[Stats.CriticalDamageBonus] + attacker.Attributes[Stats.BerserkerMaxPhysDmgBonus]);
                attributes |= DamageAttributes.Excellent;
            }
            else if (isCriticalHit)
            {
                dmg = baseMaxDamage + (int)(attacker.Attributes[Stats.CriticalDamageBonus] + attacker.Attributes[Stats.BerserkerMaxPhysDmgBonus]);
                attributes |= DamageAttributes.Critical;
            }
            else
            {
                baseMinDamage += (int)attacker.Attributes[Stats.BerserkerMinPhysDmgBonus];
                baseMaxDamage += (int)attacker.Attributes[Stats.BerserkerMaxPhysDmgBonus];

                if (baseMaxDamage <= baseMinDamage)
                {
                    dmg = baseMinDamage;
                }
                else
                {
                    dmg = Rand.NextInt(baseMinDamage, baseMaxDamage);
                }
            }

            if (attacker.Attributes[Stats.HasDoubleWield] > 0)
            {
                // Double wield => 110% dmg (55% + 55%).
                dmg += dmg;
            }

            dmg = (int)((dmg * duelDmgDec) - defense);
            dmg += GetMasterSkillTreePhysicalPassiveDamageBonus(attacker, true);

            if (attacker.Attributes[Stats.IsTwoHandedWeaponEquipped] > 0)
            {
                dmg += (int)(dmg * attacker.Attributes[Stats.TwoHandedWeaponDamageIncrease]);
            }

            if (attacker is AttackerSurrogate)
            {
                dmg += (int)attacker.Attributes[Stats.RavenBonusDamage];

                if ((attributes & (DamageAttributes.Excellent | DamageAttributes.Critical)) == DamageAttributes.Undefined)
                {
                    dmg = (int)(dmg / 1.5);
                }
            }
        }
        else
        {
            // Wizardry, Curse, and Fenrir.
            if (isExcellentHit)
            {
                dmg = (int)((baseMaxDamage * duelDmgDec) - defense);
                dmg = (int)((dmg * gameConfiguration.ExcellentDamageMultiplier) + attacker.Attributes[Stats.ExcellentDamageBonus]);
                attributes |= DamageAttributes.Excellent;
            }
            else if (isCriticalHit)
            {
                dmg = (int)((baseMaxDamage * duelDmgDec) - defense);
                dmg += (int)attacker.Attributes[Stats.CriticalDamageBonus];
                attributes |= DamageAttributes.Critical;
            }
            else
            {
                if (baseMaxDamage <= baseMinDamage)
                {
                    dmg = baseMinDamage;
                }
                else
                {
                    dmg = Rand.NextInt(baseMinDamage, baseMaxDamage);
                }

                dmg = (int)((dmg * duelDmgDec) - defense);
            }
        }

        dmg += (int)attacker.Attributes[Stats.GreaterDamageBonus];

        /*Scroll of Wrath/Wizardry and Remedy of Love go here (but for now they don't exist)*/

        if (damageType == DamageType.Wizardry || damageType == DamageType.Curse)
        {
            dmg += (int)(dmg * attacker.Attributes[Stats.BerserkerProficiencyMultiplier]);
        }
        else if (damageType == DamageType.Physical)
        {
            dmg -= (int)(dmg * attacker.Attributes[Stats.WeaknessPhysDmgDecrement]);
            dmg += GetMasterSkillTreePhysicalPassiveDamageBonus(attacker, false);
        }
        else
        {
            // nothing to do
        }

        /*Scroll of Battle (crit dmg)/Strengthener (exc dmg) go here (but for now they don't exist)*/

        if (!isPvp && defender.Overrates(attacker))
        {
            dmg = (int)(dmg * gameConfiguration.OverrateDamageMultiplier);
        }

        dmg -= (int)(dmg * defender.Attributes[Stats.ArmorDamageDecrease]);

        var attackerLevel = attacker switch
        {
            Player => attacker.Attributes[Stats.TotalLevel],
            AttackerSurrogate => attackerPlayer!.Attributes![Stats.Level],
            _ => attacker.Attributes[Stats.Level],
        };
        var minLevelDmg = gameConfiguration.MinimumDamageLevelDivisor > 0 ? Math.Max(1, (int)attackerLevel / gameConfiguration.MinimumDamageLevelDivisor) : 1;
        if (dmg < minLevelDmg)
        {
            dmg = minLevelDmg;
        }

        var petDamage = dmg;

        dmg = (int)(dmg * attacker.Attributes[Stats.AttackDamageIncrease]);
        if (dmg > 1)
        {
            dmg = (int)(dmg * defender.Attributes[Stats.DamageReceiveDecrement]);
        }

        if (skill != null)
        {
            var multiplier = attacker.Attributes[Stats.SkillMultiplier];

            if (skill.EnsureSkillAttributes(attacker.Attributes) is { } skillAttributes)
            {
                dmg += (int)skillAttributes[Stats.SkillFinalDamageBonus];

                var skillMultiplier = skillAttributes[Stats.SkillFinalMultiplier];
                var pvmSkillMultiplier = skillAttributes[Stats.SkillFinalMultiplierPvm];
                if (!isPvp && pvmSkillMultiplier > 0)
                {
                    multiplier = pvmSkillMultiplier;
                }
                else if (skillMultiplier > 0)
                {
                    multiplier = skillMultiplier;
                }
                else
                {
                    // The skill doesn't define a final multiplier, so the general skill multiplier applies.
                }
            }

            dmg = (int)(dmg * multiplier * damageFactor);
        }
        else if (attacker.Attributes[Stats.IsDinorantEquipped] > 0)
        {
            dmg = (int)(dmg * 1.3);
        }
        else
        {
            // Nothing to do
        }

        float manaToll = 0;
        var soulBarrierManaToll = defender.Attributes[Stats.SoulBarrierManaTollPerHit];
        if (soulBarrierManaToll > 0 && defender.Attributes[Stats.CurrentMana] > soulBarrierManaToll)
        {
            manaToll = soulBarrierManaToll;
            float soulBarrierReduction = defender.Attributes[Stats.SoulBarrierReceiveDecrement];
            soulBarrierReduction = Math.Clamp(soulBarrierReduction, 0f, 0.9f);
            dmg -= (int)(dmg * soulBarrierReduction);
        }

        dmg += (int)attacker.Attributes[Stats.FinalDamageBonus];

        if (isPvp && attacker is not AttackerSurrogate)
        {
            dmg += (int)attacker.Attributes[Stats.FinalDamageIncreasePvp];
            dmg += GetMasterSkillTreeMasteryPvpDamageBonus(attacker);

            if (attackerPlayer!.CurrentMiniGame?.Definition.Type == MiniGameType.ChaosCastle)
            {
                // In Chaos Castle PvP damage is halved (except for raven)
                dmg /= 2;
            }
        }

        if (dmg > 0)
        {
            if (isCombo)
            {
                dmg += (int)attacker.Attributes[Stats.ComboBonus];
                attributes |= DamageAttributes.Combo;
            }

            bool isDoubleDamage = Rand.NextRandomBool(attacker.Attributes[Stats.DoubleDamageChance]);
            if (isDoubleDamage)
            {
                dmg *= 2;
                attributes |= DamageAttributes.Double;
            }

            if (isClassicPvp && attackerPlayer!.CurrentMiniGame?.Definition.Type == MiniGameType.ChaosCastle)
            {
                // Further halve damage in Chaos Castle for classic PvP
                dmg /= 2;
            }
        }

        return defender.GetHitInfo((uint)dmg, attributes, attacker, (uint)manaToll, skill, (uint)petDamage);
    }

    /// <summary>
    /// Gets the hit information, calculates which part of the damage damages the shield and which the health.
    /// </summary>
    /// <param name="defender">The defender.</param>
    /// <param name="damage">The damage.</param>
    /// <param name="attributes">The attributes.</param>
    /// <param name="attacker">The attacker.</param>
    /// <param name="manaToll">The mana reduction amount that is traded for damage (e.g. from Soul Barrier).</param>
    /// <param name="skill">The <paramref name="attacker"/>'s skill.</param>
    /// <param name="petDamage">The pet damage.</param>
    /// <returns>The calculated hit info.</returns>
    public static HitInfo GetHitInfo(this IAttackable defender, uint damage, DamageAttributes attributes, IAttacker attacker, uint manaToll = 0, SkillEntry? skill = null, uint petDamage = 0)
    {
        var triggersHitShock = !attributes.HasFlag(DamageAttributes.Bleed) && defender.GetsHitShocked(damage);

        if (skill?.EnsureSkillAttributes(attacker.Attributes) is { } skillAttributes
            && Rand.NextRandomBool(skillAttributes[Stats.DragonSlasherShieldDamageChance]))
        {
            var slasherShieldDamage = defender.Attributes[Stats.CurrentShield] * skillAttributes[Stats.DragonSlasherShieldDamageRate];
            return new HitInfo(damage, (uint)slasherShieldDamage, attributes, manaToll, petDamage, skill, triggersHitShock);
        }

        var shieldBypass = Rand.NextRandomBool(attacker.Attributes[Stats.ShieldBypassChance]);
        if (shieldBypass || defender.Attributes[Stats.CurrentShield] < 1)
        {
            return new HitInfo(damage, 0, attributes, manaToll, petDamage, skill, triggersHitShock);
        }

        var shieldRatio = defender.Attributes[Stats.ShieldRatio] - attacker.Attributes[Stats.ShieldDecreaseRateIncrease];
        shieldRatio = Math.Max(0, shieldRatio);
        var shieldDamage = (uint)(damage * shieldRatio);
        return new HitInfo(damage - shieldDamage, shieldDamage, attributes, manaToll, petDamage, skill, triggersHitShock);
    }

    /// <summary>
    /// Applies the magic effect of the player's skill to the target.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="attacker">The attacker.</param>
    /// <param name="skillEntry">The skill entry.</param>
    /// <param name="hitInfo">The hit information.</param>
    public static async ValueTask ApplyMagicEffectAsync(this IAttackable target, IAttacker attacker, SkillEntry skillEntry, HitInfo? hitInfo = null)
    {
        if (skillEntry.PowerUps is null && attacker is Player player)
        {
            player.CreateMagicEffectPowerUp(skillEntry);
        }

        float chance = target is Player ? skillEntry.PowerUpChancePvp!.Value : skillEntry.PowerUpChance!.Value;
        if (!Rand.NextRandomBool(chance))
        {
            return;
        }

        var duration = target is Player ? skillEntry.PowerUpDurationPvp! : skillEntry.PowerUpDuration!;
        var powerUps = target is Player ? skillEntry.PowerUpsPvp! : skillEntry.PowerUps!;
        await target.ApplyMagicEffectAsync(attacker, skillEntry.Skill!.MagicEffectDef!, duration, hitInfo, powerUps).ConfigureAwait(false);
    }

    /// <summary>
    /// Applies the regeneration of the player's skill to the target.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="player">The player.</param>
    /// <param name="skillEntry">The skill entry.</param>
    public static async ValueTask ApplyRegenerationAsync(this IAttackable target, Player player, SkillEntry skillEntry)
    {
        if (player.Attributes is null)
        {
            return;
        }

        skillEntry.ThrowNotInitializedProperty(skillEntry.Skill is null, nameof(skillEntry.Skill));

        var skill = skillEntry.Skill;
        foreach (var powerUpDefinition in skill.MagicEffectDef?.PowerUpDefinitions ?? Enumerable.Empty<PowerUpDefinition>())
        {
            var regeneration = Stats.IntervalRegenerationAttributes.FirstOrDefault(r => r.CurrentAttribute == powerUpDefinition.TargetAttribute);
            if (regeneration is null)
            {
                player.Logger.LogWarning(
                    $"Regeneration skill {skill.Name} is configured to regenerate a non-regeneration-able target attribute {powerUpDefinition.TargetAttribute}.");
                continue;
            }

            var regenerationValue = player.Attributes.CreateElement(powerUpDefinition);
            var value = regenerationValue.Value + (skillEntry.Level == 0 ? 0 : regenerationValue.Value * skillEntry.CalculateValue() / 100);
            await target.RestoreAsync(regeneration.CurrentAttribute, value).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Applies the elemental effects of a player's skill to the target.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="attacker">The attacker.</param>
    /// <param name="skillEntry">The skill entry.</param>
    /// <param name="hitInfo">The hit information.</param>
    /// <returns>The success of the appliance.</returns>
    public static async ValueTask<bool> TryApplyElementalEffectsAsync(this IAttackable target, IAttacker attacker, SkillEntry skillEntry, HitInfo? hitInfo)
    {
        if (!target.IsAlive)
        {
            return false;
        }

        if (hitInfo is null)
        {
            // The attack was blocked (e.g. guard NPC, safezone, or another attack restriction),
            // so no elemental effect may be applied.
            return false;
        }

        if (hitInfo.Value.SkillEntry is { } hitSkillEntry)
        {
            skillEntry = hitSkillEntry;
        }

        skillEntry.ThrowNotInitializedProperty(skillEntry.Skill is null, nameof(skillEntry.Skill));
        var modifier = skillEntry.Skill.ElementalModifierTarget;
        var skipModifier = skillEntry.Skill.SkipElementalModifier;

        if (modifier is not null && !skipModifier)
        {
            var resistance = target.Attributes[modifier];
            if (resistance >= 255 || !Rand.NextRandomBool(1 / (resistance + 1)))
            {
                return false;
            }
        }

        var applied = false;

        if (skillEntry.Skill.MagicEffectDef is { } effectDefinition
            && !target.MagicEffectList.ContainsEffect(effectDefinition.Number))
        {
            // power-up is the wrong term here... it's more like a power-down ;-)
            await target.ApplyMagicEffectAsync(attacker, skillEntry, hitInfo).ConfigureAwait(false);
            applied = true;
        }

        if (modifier == Stats.LightningResistance && !skipModifier)
        {
            await target.MoveRandomlyAsync().ConfigureAwait(false);
            applied = true;
        }

        return applied;
    }

    /// <summary>
    /// Applies the elemental effects of a monster's skill to the target.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="attacker">The attacker.</param>
    /// <param name="skill">The skill.</param>
    /// <param name="powerUps">The power ups.</param>
    /// <param name="duration">The duration.</param>
    /// <param name="hitInfo">The hit information.</param>
    /// <returns>The success of the appliance.</returns>
    public static async ValueTask<bool> TryApplyElementalEffectsAsync(this IAttackable target, IAttacker attacker, Skill skill, IReadOnlyCollection<(AttributeDefinition Target, IElement Boost)> powerUps, IElement? duration, HitInfo? hitInfo)
    {
        if (!target.IsAlive)
        {
            return false;
        }

        if (hitInfo is null)
        {
            // The attack was blocked (e.g. safezone or another attack restriction),
            // so no elemental effect may be applied.
            return false;
        }

        var modifier = skill.ElementalModifierTarget;
        if (modifier is null)
        {
            return false;
        }

        var resistance = target.Attributes[modifier];
        if (resistance >= 255 || !Rand.NextRandomBool(1 / (resistance + 1)))
        {
            return false;
        }

        var applied = false;

        if (skill.MagicEffectDef is { } effectDefinition
            && !target.MagicEffectList.ContainsEffect(effectDefinition.Number)
            && duration is not null
            && powerUps.Count > 0)
        {
            // power-up is the wrong term here... it's more like a power-down ;-)
            await target.ApplyMagicEffectAsync(attacker, effectDefinition, duration, hitInfo, [.. powerUps]).ConfigureAwait(false);
            applied = true;
        }

        if (modifier == Stats.LightningResistance)
        {
            await target.MoveRandomlyAsync().ConfigureAwait(false);
            applied = true;
        }

        return applied;
    }

    /// <summary>
    /// Replaces the used skill with the ice skill when the crystal sword ice effect triggers.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="skill">The skill which the attacker used.</param>
    /// <param name="gameContext">The game context, or <c>null</c> when the attacker can't trigger the effect.</param>
    /// <returns>The skill which is effectively used.</returns>
    public static SkillEntry? OverrideSkillWithCrystalSwordIce(this IAttacker attacker, SkillEntry? skill, IGameContext? gameContext)
    {
        if (gameContext is null || !Rand.NextRandomBool(attacker.Attributes[Stats.CrystalSwordIceChance]))
        {
            return skill;
        }

        return gameContext.Configuration.Skills.FirstOrDefault(s => s.Number == SkillConstants.Ice) is { } ice
            ? new SkillEntry { Skill = ice }
            : skill;
    }

    /// <summary>
    /// Applies the ammunition consumption of a hit, except for the fenrir skill.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="skill">The skill which was used.</param>
    /// <param name="hitInfo">The hit information.</param>
    public static void ApplyAmmunitionConsumptionForHit(this IAttacker attacker, SkillEntry? skill, HitInfo hitInfo)
    {
        if (skill?.Skill is not { } attackSkill || attackSkill.DamageType != DamageType.Fenrir)
        {
            attacker.ApplyAmmunitionConsumption(hitInfo);
        }
    }

    /// <summary>
    /// Shortens the frozen effect and clears the asleep effect of an accepted hit.
    /// </summary>
    /// <param name="attackable">The hit target.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async ValueTask ShortenFrozenAndClearAsleepAsync(this IAttackable attackable)
    {
        if (attackable.Attributes[Stats.IsFrozen] > 0)
        {
            await attackable.MagicEffectList.ShortenEffectsProducingSpecificStatAsync(Stats.IsFrozen, 1).ConfigureAwait(false);
        }

        if (attackable.Attributes[Stats.IsAsleep] > 0)
        {
            await attackable.MagicEffectList.ClearAllEffectsProducingSpecificStatAsync(Stats.IsAsleep).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Notifies the plugins which run when a player successfully hit a target.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="target">The target which was hit.</param>
    /// <param name="hitInfo">The hit information.</param>
    /// <param name="skill">The skill which was used.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async ValueTask ApplyAttackerHitTargetEffectsAsync(this IAttacker attacker, IAttackable target, HitInfo hitInfo, SkillEntry? skill)
    {
        if (attacker is not Player player)
        {
            return;
        }

        if (player.GameContext.PlugInManager.GetPlugInPoint<IAttackerHitTargetPlugIn>() is { } plugInPoint)
        {
            await plugInPoint.AttackerHitTargetAsync(player, target, hitInfo, skill).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Applies the ammunition consumption.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="hitInfo">The hit information.</param>
    public static void ApplyAmmunitionConsumption(this IAttacker attacker, HitInfo hitInfo)
    {
        if (!hitInfo.Attributes.HasFlag(DamageAttributes.Reflected) && attacker.Attributes[Stats.AmmunitionConsumptionRate] > 0.0)
        {
            // Every hit needs ammo, missed or not
            if (attacker.Attributes[Stats.AmmunitionAmount] < attacker.Attributes[Stats.AmmunitionConsumptionRate])
            {
                return;
            }

            attacker.Attributes[Stats.AmmunitionAmount] -= attacker.Attributes[Stats.AmmunitionConsumptionRate];
        }
    }

    /// <summary>
    /// Checks if the target can be attacked by the player, based on the target restrictions of the skill.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="player">The player.</param>
    /// <param name="skill">The skill.</param>
    /// <returns><c>True</c>, if the target can be attacked; Otherwise, <c>false</c>.</returns>
    public static bool CheckSkillTargetRestrictions(this IAttackable target, Player player, Skill skill)
    {
        var result = true;
        if (skill.TargetRestriction == SkillTargetRestriction.Self && target != player)
        {
            player.Logger.LogWarning($"Player '{player.Name}' tried to perform Skill '{skill.Name}' on target '{target}', but the skill is restricted to himself.");
            result = false;
        }
        else if (skill.TargetRestriction == SkillTargetRestriction.Party && target != player && target is IPartyMember partyMember && (player.Party is null || !player.Party.PartyList.Contains(partyMember)))
        {
            player.Logger.LogWarning($"Player '{player.Name}' tried to perform Skill '{skill.Name}' on target '{target}', but the skill is restricted to his party.");
            result = false;
        }
        else if (skill.TargetRestriction == SkillTargetRestriction.Player && target is not Player && target is Monster { SummonedBy: null })
        {
            player.Logger.LogWarning($"Player '{player.Name}' tried to perform Skill '{skill.Name}' on target '{target}', but the skill is restricted to players.");
            result = false;
        }
        else
        {
            // everything fine
        }

        return result;
    }

    /// <summary>
    /// Determines whether the target can be hit by an area skill cast by <paramref name="attacker"/>.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="attacker">The attacking player.</param>
    /// <returns><c>true</c>, if the target can be hit by an area skill; otherwise, <c>false</c>.</returns>
    public static bool CanBeHitByAreaSkill(this IAttackable target, Player attacker)
    {
        if (target is not Player targetPlayer)
        {
            return true;
        }

        // Configuration switch: area skills may hit any player.
        if (attacker.GameContext.Configuration.AreaSkillHitsPlayer)
        {
            return true;
        }

        // Duel opponents can always be hit (existing behavior).
        if (attacker.IsDuelOpponent(targetPlayer))
        {
            return true;
        }

        // Guild-war opponents can be hit, mirroring the handling of skills
        // like Fire Scream / Chain Lightning / Dragon Roar.
        if (attacker.IsGuildWarEnemy(targetPlayer))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether <paramref name="other"/> is the active duel opponent of <paramref name="player"/>.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="other">The other player.</param>
    /// <returns><c>true</c>, if both players are duelists in the same started duel; otherwise, <c>false</c>.</returns>
    public static bool IsDuelOpponent(this Player player, Player other)
    {
        return player != other
               && player.DuelRoom is { State: DuelState.DuelStarted } duelRoom
               && other.DuelRoom == duelRoom
               && duelRoom.IsDuelist(player)
               && duelRoom.IsDuelist(other);
    }

    /// <summary>
    /// Determines whether <paramref name="other"/> is an enemy of <paramref name="player"/> in a started guild war.
    /// </summary>
    /// <remarks>
    /// Each team has its own <see cref="GuildWarContext"/>. Only the score is shared by both teams of a war.
    /// </remarks>
    /// <param name="player">The player.</param>
    /// <param name="other">The other player.</param>
    /// <returns><c>true</c>, if both players are in opposing teams of the same started guild war; otherwise, <c>false</c>.</returns>
    public static bool IsGuildWarEnemy(this Player player, Player other)
    {
        return player.GuildWarContext is { State: GuildWarState.Started } playerWar
               && other.GuildWarContext is { State: GuildWarState.Started } otherWar
               && playerWar.Score == otherWar.Score
               && playerWar.Team != otherWar.Team;
    }

    /// <summary>Moves the target randomly.</summary>
    /// <param name="target">The target.</param>
    public static async ValueTask MoveRandomlyAsync(this IAttackable target)
    {
        if (target is IMovable movable && target.CurrentMap is { } map)
        {
            var terrain = map.Terrain;
            var newX = target.Position.X + Rand.NextInt(-1, 2);
            var newY = target.Position.Y + Rand.NextInt(-1, 2);
            var isNewXAllowed = newX is >= byte.MinValue and <= byte.MaxValue;
            var isNewYAllowed = newY is >= byte.MinValue and <= byte.MaxValue;
            if (isNewXAllowed && isNewYAllowed && terrain.AIgrid[newX, newY] == 1)
            {
                await movable.MoveAsync(new Point((byte)newX, (byte)newY)).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Gets the required value of the <see cref="AttributeRequirement"/>.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="attributeRequirement">The attribute requirement, e.g. of a skill.</param>
    /// <param name="skillEntry">The skill entry, if there is one.</param>
    /// <returns>The required value.</returns>
    public static int GetRequiredValue(this IAttacker attacker, AttributeRequirement attributeRequirement, SkillEntry? skillEntry = null)
    {
        var modifier = 1.0f;
        if (ReductionModifiers.TryGetValue(
                attributeRequirement.Attribute ?? throw Error.NotInitializedProperty(attributeRequirement, nameof(attributeRequirement.Attribute)),
                out var reductionAttribute))
        {
            modifier -= attacker.Attributes[reductionAttribute];
        }

        var extraCost = 0;
        if (attributeRequirement.Attribute == Stats.CurrentMana)
        {
            if (skillEntry?.Level > 0)
            {
                extraCost += (int)(attributeRequirement.MinimumValue * MasterSkillExtensions.CalculateManaRateValue(skillEntry.Level));
            }

            if (skillEntry?.EnsureSkillAttributes(attacker.Attributes) is { } skillAttributes)
            {
                extraCost += (int)skillAttributes[Stats.SkillExtraManaCost];
            }
        }

        return (int)((attributeRequirement.MinimumValue + extraCost) * modifier);
    }

    /// <summary>
    /// Calculates the base experience for a killed target object.
    /// </summary>
    /// <param name="killedObject">The killed target object.</param>
    /// <param name="killerLevel">The level of the killer.</param>
    /// <returns>The calculated base experience.</returns>
    public static double CalculateBaseExperience(this IAttackable killedObject, float killerLevel)
    {
        if (killedObject.IsSummonedMonster)
        {
            // Summoned monsters should not yield experience.
            return 0;
        }

        var targetLevel = killedObject.Attributes[Stats.Level];
        var tempExperience = (targetLevel + 25) * targetLevel / 3.0;

        if (killerLevel > targetLevel + 10)
        {
            tempExperience *= (targetLevel + 10) / killerLevel;
        }

        if (killedObject.Attributes[Stats.Level] >= 65)
        {
            tempExperience += (targetLevel - 64) * (targetLevel / 4);
        }

        return Math.Max(tempExperience, 0) * 1.25;
    }

    /// <summary>
    /// Gets the magic effect which stuns its target, or <c>null</c> if the configuration has none.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <returns>The effect with the lowest number which increases <see cref="Stats.IsStunned"/>.</returns>
    public static MagicEffectDefinition? GetStunEffect(this GameConfiguration gameConfiguration)
    {
        return gameConfiguration.MagicEffects
            .Where(effect => effect.PowerUpDefinitions.Any(powerUp => powerUp.TargetAttribute == Stats.IsStunned))
            .MinBy(effect => effect.Number);
    }

    /// <summary>
    /// Applies the stun effect to the target for the specified duration.
    /// If the configuration has no stun effect, or the duration isn't positive, nothing happens.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="duration">The duration of the stun.</param>
    /// <returns><c>True</c>, if the target got stunned; otherwise, <c>false</c>.</returns>
    public static async ValueTask<bool> ApplyStunEffectAsync(this IAttackable target, GameConfiguration gameConfiguration, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero
            || target.Attributes is not { } attributes
            || gameConfiguration.GetStunEffect() is not { } effectDefinition)
        {
            return false;
        }

        var powerUp = attributes.CreateElement(effectDefinition.PowerUpDefinitions.First(pu => pu.TargetAttribute == Stats.IsStunned));
        var magicEffect = new MagicEffect(duration, effectDefinition, [new MagicEffect.ElementWithTarget(powerUp, Stats.IsStunned)]);
        await target.MagicEffectList.AddEffectAsync(magicEffect).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Ensures the skill attributes of the specified skill entry are set up.
    /// </summary>
    /// <param name="skillEntry">The skill entry.</param>
    /// <param name="attackerSystem">The attacker's attribute system.</param>
    /// <returns>The skill attributes.</returns>
    public static IAttributeSystem? EnsureSkillAttributes(this SkillEntry skillEntry, IAttributeSystem attackerSystem)
    {
        var skillAttributes = skillEntry.Attributes;
        if (skillAttributes is not null)
        {
            return skillAttributes;
        }

        if (skillEntry.Skill is not { } skill)
        {
            return skillAttributes;
        }

        var baseSkills = new List<Skill> { skill };
        baseSkills.AddRange(skillEntry.Skill.GetBaseSkills());

        if (baseSkills.All(s => s.AttributeRelationships.Count == 0))
        {
            return skillAttributes;
        }

        return skillEntry.Attributes = new SkillAttributeSystem(skillEntry, baseSkills.SelectMany(s => s.AttributeRelationships), attackerSystem);
    }

    /// <summary>
    /// Gets the total effective defense rate for PvM (Player versus Monster) encounters.
    /// </summary>
    /// <param name="defender">The defender.</param>
    /// <returns>The defense rate.</returns>
    public static float GetDefenseRatePvm(this IAttackable defender)
    {
        return defender.Attributes[Stats.DefenseRatePvm] + defender.Attributes[Stats.IncreaseBlockBonus];
    }

    /// <summary>
    /// Restores the specified current value on the target, publishing the change for players and
    /// writing directly for other attackables. Removes the player/NPC type switch at call sites.
    /// </summary>
    /// <param name="target">The attackable whose value is restored.</param>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <param name="amount">The amount to add.</param>
    public static async ValueTask RestoreAsync(this IAttackable target, AttributeDefinition currentAttribute, double amount)
    {
        if (target is Player player)
        {
            await player.RestoreAsync(currentAttribute, amount).ConfigureAwait(false);
            return;
        }

        if (target is AttackableNpcBase npc)
        {
            npc.RestoreAttribute(currentAttribute, amount);
            return;
        }

        if (target.Attributes is { } attributes)
        {
            var maximumAttribute = Stats.IntervalRegenerationAttributes
                .FirstOrDefault(regeneration => regeneration.CurrentAttribute == currentAttribute)?.MaximumAttribute;
            if (maximumAttribute is { })
            {
                attributes[currentAttribute] = Math.Min(attributes[currentAttribute] + (float)amount, attributes[maximumAttribute]);
            }
            else
            {
                attributes[currentAttribute] += (float)amount;
            }
        }
    }

    /// <summary>
    /// Scales the specified current value on the target, publishing the change for players and
    /// writing directly for other attackables.
    /// </summary>
    /// <param name="target">The attackable whose value is scaled.</param>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <param name="factor">The factor to apply.</param>
    public static async ValueTask ScaleAsync(this IAttackable target, AttributeDefinition currentAttribute, float factor)
    {
        if (target is Player player)
        {
            await player.ScaleAsync(currentAttribute, factor).ConfigureAwait(false);
            return;
        }

        if (target is AttackableNpcBase npc)
        {
            npc.ScaleAttribute(currentAttribute, factor);
            return;
        }

        if (target.Attributes is { } attributes)
        {
            attributes[currentAttribute] *= factor;
        }
    }

    /// <summary>
    /// Gets the game configuration for a hit. When no player is involved, the map knows it.
    /// </summary>
    private static GameConfiguration GetGameConfiguration(IAttacker attacker, IAttackable defender)
        => (attacker.GetResponsiblePlayer() ?? defender as Player)?.GameContext.Configuration ?? defender.CurrentMap!.GameConfiguration;

    private static bool IsAttackSuccessfulTo(this IAttacker attacker, IAttackable defender, GameConfiguration gameConfiguration)
    {
        var hitChance = attacker.GetHitChanceTo(defender, gameConfiguration);
        return Rand.NextRandomBool(hitChance);
    }

    private static float GetHitChanceTo(this IAttacker attacker, IAttackable defender, GameConfiguration gameConfiguration)
    {
        float defenseRate;
        float attackRate;
        if (defender is Player && attacker is Player)
        {
            defenseRate = defender.Attributes[Stats.DefenseRatePvp];
            attackRate = attacker.Attributes[Stats.AttackRatePvp];
        }
        else
        {
            defenseRate = defender.GetDefenseRatePvm();
            attackRate = attacker.Attributes[Stats.AttackRatePvm];
        }

        var hitChance = (float)gameConfiguration.MinimumHitChance;
        if (defenseRate < attackRate)
        {
            hitChance = 1.0f - (defenseRate / attackRate);
        }

        return hitChance;
    }

    private static AttributeDefinition GetDefenseAttribute(this IAttackable defender, IAttacker attacker)
    {
        if (attacker is Player or AttackerSurrogate && defender is Player)
        {
            return Stats.DefensePvp;
        }

        return Stats.DefensePvm;
    }

    private static bool Overrates(this IAttackable defender, IAttacker attacker)
    {
        return defender.GetDefenseRatePvm() > attacker.Attributes[Stats.AttackRatePvm];
    }

    private static int GetDamage(this SkillEntry skillEntry, IAttacker attacker)
    {
        skillEntry.ThrowNotInitializedProperty(skillEntry.Skill is null, nameof(skillEntry.Skill));
        var skill = skillEntry.Skill;

        var result = skill.AttackDamage;
        if (attacker is Player { } player && skill.MasterDefinition is { } masterDefinition)
        {
            if (masterDefinition.TargetAttribute is null)
            {
                result += (int)skillEntry.CalculateValue();
            }

            foreach (var masterSkill in skill.GetBaseSkills(true))
            {
                if (masterSkill.MasterDefinition!.TargetAttribute is null
                    && player.SkillList!.GetSkill((ushort)masterSkill.Number) is { } masterSkillEntry)
                {
                    result += (int)masterSkillEntry.CalculateValue();
                }
            }
        }

        return result;
    }

    private static void GetSkillDmg(this IAttacker attacker, SkillEntry? skillEntry, out int skillMinimumDamage, out int skillMaximumDamage, out DamageType damageType, out bool isSummonerSkill)
    {
        skillMinimumDamage = 0;
        skillMaximumDamage = 0;
        var attackerStats = attacker.Attributes;
        damageType = DamageType.Physical;
        isSummonerSkill = false;

        if (skillEntry?.Skill is not { } skill)
        {
            return;
        }

        damageType = skill.DamageType;
        isSummonerSkill = attackerStats[Stats.MinimumCurseBaseDmg] > 0 && damageType != DamageType.Fenrir;
        var skillDamage = skillEntry.GetDamage(attacker);
        skillMinimumDamage += skillDamage;
        skillMaximumDamage += skillDamage + (skillDamage / 2);

        if (skill.ElementalModifierTarget is { } resistance
            && Stats.ElementResistanceToDamageBonus.TryGetValue(resistance, out var dmgBonus))
        {
            skillMinimumDamage += (int)attackerStats[dmgBonus];
            skillMaximumDamage += (int)attackerStats[dmgBonus];
        }

        if (!isSummonerSkill && damageType != DamageType.Fenrir)
        {
            // For Summoner, the skill bonus gets added last
            skillMinimumDamage += (int)attackerStats[Stats.SkillDamageBonus];
            skillMaximumDamage += (int)attackerStats[Stats.SkillDamageBonus];
        }

        if (skillEntry.EnsureSkillAttributes(attackerStats) is { } skillAttributes)
        {
            skillMinimumDamage += (int)skillAttributes[Stats.SkillBaseDamageBonus];
            skillMaximumDamage += (int)skillAttributes[Stats.SkillBaseDamageBonus];

            var multiplier = skillAttributes[Stats.SkillBaseMultiplier];
            if (multiplier > 0)
            {
                skillMinimumDamage = (int)(skillMinimumDamage * multiplier);
                skillMaximumDamage = (int)(skillMaximumDamage * multiplier);
            }
        }

        if (damageType == DamageType.Physical && attackerStats[Stats.HasDoubleWield] > 0)
        {
            // Because double wield dmg will be doubled later, we only take half of the skill dmg here (the skill is from a single weapon)
            skillMinimumDamage /= 2;
            skillMaximumDamage /= 2;
        }

        if (isSummonerSkill)
        {
            skillMinimumDamage += (int)(attackerStats[Stats.WizardryAndCurseBaseDmgBonus] + attackerStats[Stats.MinWizardryAndCurseDmgBonus]);
            skillMaximumDamage += (int)attackerStats[Stats.WizardryAndCurseBaseDmgBonus];

            if (damageType == DamageType.Wizardry)
            {
                skillMinimumDamage += (int)attackerStats[Stats.BerserkerMinWizDmgBonus];
                skillMaximumDamage += (int)attackerStats[Stats.BerserkerMaxWizDmgBonus];
            }
            else
            {
                skillMinimumDamage += (int)attackerStats[Stats.BerserkerMinCurseDmgBonus];
                skillMaximumDamage += (int)attackerStats[Stats.BerserkerMaxCurseDmgBonus];
            }
        }
    }

    /// <summary>
    /// Returns the base damage of the attacker, using a specific skill.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="skill">Skill which is used.</param>
    /// <param name="minimumBaseDamage">Minimum base damage.</param>
    /// <param name="maximumBaseDamage">Maximum base damage.</param>
    /// <param name="damageType">The damage type.</param>
    private static void GetBaseDmg(this IAttacker attacker, SkillEntry? skill, out int minimumBaseDamage, out int maximumBaseDamage, out DamageType damageType)
    {
        minimumBaseDamage = 0;
        maximumBaseDamage = 0;
        var attackerStats = attacker.Attributes;
        GetSkillDmg(attacker, skill, out var skillMinimumDamage, out var skillMaximumDamage, out damageType, out var isSummonerSkill);

        switch (damageType)
        {
            // Common damage types
            case DamageType.Wizardry:
                minimumBaseDamage = (int)((attackerStats[Stats.MinimumWizBaseDmg] + skillMinimumDamage) * attackerStats[Stats.WizardryAttackDamageIncrease]);
                maximumBaseDamage = (int)((attackerStats[Stats.MaximumWizBaseDmg] + skillMaximumDamage) * attackerStats[Stats.WizardryAttackDamageIncrease]);
                break;
            case DamageType.Curse:
                minimumBaseDamage = (int)((attackerStats[Stats.MinimumCurseBaseDmg] + skillMinimumDamage) * attackerStats[Stats.CurseAttackDamageIncrease]);
                maximumBaseDamage = (int)((attackerStats[Stats.MaximumCurseBaseDmg] + skillMaximumDamage) * attackerStats[Stats.CurseAttackDamageIncrease]);
                break;
            case DamageType.Physical:
                minimumBaseDamage = (int)attackerStats[Stats.MinimumPhysBaseDmg] + skillMinimumDamage;
                maximumBaseDamage = (int)attackerStats[Stats.MaximumPhysBaseDmg] + skillMaximumDamage;
                break;
            case DamageType.Fenrir:
                minimumBaseDamage = (int)attackerStats[Stats.FenrirBaseDmg] + skillMinimumDamage;
                maximumBaseDamage = (int)attackerStats[Stats.FenrirBaseDmg] + skillMaximumDamage;
                break;
            default:
                // The skill has some other damage type defined that is not applicable to this calculation.
                break;
        }

        if (isSummonerSkill)
        {
            minimumBaseDamage += (int)attackerStats[Stats.SkillDamageBonus];
            maximumBaseDamage += (int)attackerStats[Stats.SkillDamageBonus];
        }
    }

    /// <summary>
    /// Applies the magic effect of the attacker's skill to the target.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="attacker">The attacker.</param>
    /// <param name="magicEffectDefinition">The magic effect definition.</param>
    /// <param name="duration">The duration.</param>
    /// <param name="hitInfo">The hit information.</param>
    /// <param name="powerUps">The power ups of the effect.</param>
    private static async ValueTask ApplyMagicEffectAsync(this IAttackable target, IAttacker attacker, MagicEffectDefinition magicEffectDefinition, IElement duration, HitInfo? hitInfo, params (AttributeDefinition Target, IElement Boost)[] powerUps)
    {
        float finalDuration = duration.Value;

        // The power-ups of the caster are bound to its attributes. The effect keeps the values of the cast instead,
        // like its duration, so that it doesn't change with the caster's stats until it ends or is cast again.
        // A recast updates these values (see MagicEffectsList).
        powerUps = [.. powerUps.Select(p => (p.Target, (IElement)new SimpleElement(p.Boost.Value, p.Boost.AggregateType)))];

        if (magicEffectDefinition.DurationDependsOnTargetLevel)
        {
            var divisor = target is Player ? magicEffectDefinition.PlayerTargetLevelDivisor : magicEffectDefinition.MonsterTargetLevelDivisor;
            if (divisor != 0)
            {
                finalDuration -= target.Attributes[Stats.Level] / divisor;
            }
        }

        TimeSpan durationSpan = TimeSpan.FromSeconds(finalDuration);
        if (durationSpan < TimeSpan.FromSeconds(1))
        {
            return;
        }

        MagicEffect magicEffect;
        if (magicEffectDefinition.PowerUpDefinitions.Any(e => e.TargetAttribute == Stats.IsPoisoned))
        {
            magicEffect = new PoisonMagicEffect(powerUps[0].Boost, magicEffectDefinition, durationSpan, attacker, target);
        }
        else if (magicEffectDefinition.PowerUpDefinitions.Any(e => e.TargetAttribute == Stats.IsBleeding))
        {
            if (hitInfo is not { } hit || hit.TotalDamage < 1)
            {
                return;
            }

            var multiplier = magicEffectDefinition.Number == ExplosionMagicEffectNumber ? attacker.Attributes[Stats.BleedingDamageMultiplier] : 0.6f;
            var damage = hit.TotalDamage * multiplier;
            magicEffect = new BleedingMagicEffect(powerUps[0].Boost, magicEffectDefinition, durationSpan, attacker, target, damage);
        }
        else if (magicEffectDefinition.PowerUpDefinitions.Any(e => e.TargetAttribute == Stats.IsStunned))
        {
            var stunChancePowerUp = powerUps.FirstOrDefault(p => p.Target == Stats.MasteryStunChance);
            if (stunChancePowerUp.Boost is null || !Rand.NextRandomBool(stunChancePowerUp.Boost.Value))
            {
                return;
            }

            magicEffect = new MagicEffect(durationSpan, magicEffectDefinition, [.. powerUps.Where(p => p != stunChancePowerUp).Select(p => new MagicEffect.ElementWithTarget(p.Boost, p.Target))]);
        }
        else
        {
            magicEffect = new MagicEffect(durationSpan, magicEffectDefinition, [.. powerUps.Select(p => new MagicEffect.ElementWithTarget(p.Boost, p.Target))]);
        }

        if (magicEffect.Definition.SubType > 0
            && target.MagicEffectList.TryGetActiveEffectOfSubType(magicEffect.Definition.SubType) is { } existingEffect
            && existingEffect.Id != magicEffect.Id)
        {
            // The new effect replaces an existing effect with a different number
            await existingEffect.DisposeAsync().ConfigureAwait(false);
        }

        await target.MagicEffectList.AddEffectAsync(magicEffect).ConfigureAwait(false);
        if (target is ISupportWalk walkSupporter
            && walkSupporter.IsWalking
            && magicEffectDefinition.PowerUpDefinitions.Any(e => e.TargetAttribute == Stats.IsFrozen || e.TargetAttribute == Stats.IsStunned || e.TargetAttribute == Stats.IsAsleep))
        {
            await walkSupporter.StopWalkingAsync().ConfigureAwait(false);

            // Since the actual coordinates could be out of sync with the client
            // coordinates, we simply update the position on the client side.
            if (walkSupporter is IObservable observable)
            {
                await observable.ForEachWorldObserverAsync<IObjectMovedPlugIn>(p => p.ObjectMovedAsync(walkSupporter, MoveType.Instant), true).ConfigureAwait(false);
            }
        }
    }

    private static int GetMasterSkillTreePhysicalPassiveDamageBonus(IAttacker attacker, bool preBuffsStage)
    {
        if (preBuffsStage)
        {
            if (attacker.Attributes[Stats.IsBowEquipped] > 0)
            {
                return (int)attacker.Attributes[Stats.BowStrBonusDamage];
            }
            else if (attacker.Attributes[Stats.IsCrossBowEquipped] > 0)
            {
                return (int)attacker.Attributes[Stats.CrossBowStrBonusDamage];
            }
            else if (attacker.Attributes[Stats.IsTwoHandedSwordEquipped] > 0)
            {
                return (int)attacker.Attributes[Stats.TwoHandedSwordStrBonusDamage];
            }
            else
            {
                return 0;
            }
        }
        else
        {
            int bonusDamage = 0;

            if (attacker.Attributes[Stats.IsSpearEquipped] > 0)
            {
                bonusDamage = (int)attacker.Attributes[Stats.SpearBonusDamage];
            }
            else if (attacker.Attributes[Stats.IsScepterEquipped] > 0)
            {
                bonusDamage = (int)attacker.Attributes[Stats.ScepterStrBonusDamage];
            }
            else if (attacker.Attributes[Stats.IsGloveWeaponEquipped] > 0)
            {
                bonusDamage = (int)attacker.Attributes[Stats.GloveWeaponBonusDamage];
            }
            else
            {
                if (attacker.Attributes[Stats.IsOneHandedSwordEquipped] > 0)
                {
                    bonusDamage = (int)attacker.Attributes[Stats.OneHandedSwordBonusDamage];
                }

                if (attacker.Attributes[Stats.IsMaceEquipped] > 0)
                {
                    // In case of a double wielding with different possible bonuses, take the average.
                    bonusDamage = (int)(bonusDamage == 0
                        ? attacker.Attributes[Stats.MaceBonusDamage]
                        : (bonusDamage + attacker.Attributes[Stats.MaceBonusDamage]) / 2);
                }
            }

            return bonusDamage + (int)attacker.Attributes[Stats.MasterSkillPhysBonusDmg];
        }
    }

    private static int GetMasterSkillTreeMasteryPvpDamageBonus(IAttacker attacker)
    {
        if (attacker.Attributes[Stats.IsTwoHandedSwordEquipped] > 0)
        {
            return (int)attacker.Attributes[Stats.TwoHandedSwordMasteryBonusDamage];
        }
        else if (attacker.Attributes[Stats.IsTwoHandedStaffEquipped] > 0)
        {
            return (int)attacker.Attributes[Stats.TwoHandedStaffMasteryBonusDamage];
        }
        else if (attacker.Attributes[Stats.IsCrossBowEquipped] > 0)
        {
            return (int)attacker.Attributes[Stats.CrossBowMasteryBonusDamage];
        }
        else if (attacker.Attributes[Stats.IsStickEquipped] > 0)
        {
            return (int)attacker.Attributes[Stats.StickMasteryBonusDamage];
        }
        else if (attacker.Attributes[Stats.IsScepterEquipped] > 0)
        {
            return (int)attacker.Attributes[Stats.ScepterMasteryBonusDamage];
        }
        else
        {
            return 0;
        }
    }

    /// <summary>
    /// Whether the <paramref name="defender"/> (a <see cref="Player"/>) should be "hit-shocked".
    /// This will cause a pain animation to be displayed on the client, interrupting other actions.
    /// </summary>
    /// <param name="defender">The defending player.</param>
    /// <param name="damage">The damage caused.</param>
    /// <returns><c>true</c> if the hit should shock the defender; <c>false</c> otherwise.</returns>
    private static bool GetsHitShocked(this IAttackable defender, float damage)
    {
        if (defender is not Player
            || defender.Attributes[Stats.IsUniriaEquipped] > 0
            || defender.Attributes[Stats.IsDinorantEquipped] > 0
            || defender.Attributes[Stats.IsHorseEquipped] > 0)
        {
            return false;
        }

        return damage >= defender.Attributes[Stats.HitShockDamageThreshold]
            && Rand.NextRandomBool(defender.Attributes[Stats.HitShockChance]);
    }
}
