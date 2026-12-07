// <copyright file="IAttackable.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Interface for an object which is attackable.
/// </summary>
public interface IAttackable : IIdentifiable, ILocateable
{
    /// <summary>
    /// Occurs when this instance died.
    /// </summary>
    event EventHandler<DeathInformation>? Died;

    /// <summary>
    /// Gets the attributes.
    /// </summary>
    IAttributeSystem Attributes { get; }

    /// <summary>
    /// Gets the magic effect list which contains buffs and de-buffs.
    /// </summary>
    MagicEffectsList MagicEffectList { get; }

    /// <summary>
    /// Gets a value indicating whether this <see cref="IAttackable"/> is alive.
    /// </summary>
    /// <value>
    ///   <c>true</c> if alive; otherwise, <c>false</c>.
    /// </value>
    bool IsAlive { get; }

    /// <summary>
    /// Gets a value indicating whether this <see cref="IAttackable"/> is currently teleporting and can't be directly targeted.
    /// It can still receive damage, if the teleport target coordinates are within an target skill area for area attacks.
    /// </summary>
    /// <value>
    ///   <c>true</c> if teleporting; otherwise, <c>false</c>.
    /// </value>
    bool IsTeleporting { get; }

    /// <summary>
    /// Gets the information about the last death.
    /// </summary>
    DeathInformation? LastDeath { get; }

    /// <summary>
    /// Attacks this object by the attacker with the specified skill.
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
    /// <returns>
    /// The damage inflicted, or <c>null</c> when the target was not hit, e.g. because the attack was
    /// not possible or because an earlier hit already decided the target's death. No effect may be
    /// applied to the target in that case.
    /// </returns>
    ValueTask<HitInfo?> AttackByAsync(IAttacker attacker, SkillEntry? skill, bool isCombo, double damageFactor = 1.0, bool? isFinalStreakHit = null);

    /// <summary>
    /// Reflects the damage which was done previously with <see cref="AttackByAsync" /> or even <see cref="ReflectDamageAsync" /> to the <paramref name="reflector" />.
    /// </summary>
    /// <param name="reflector">The reflector.</param>
    /// <param name="damage">The damage.</param>
    ValueTask ReflectDamageAsync(IAttacker reflector, uint damage)
         => this.ApplyDamageAsync(reflector, damage, DamageAttributes.Reflected);

    /// <summary>
    /// Applies the poison damage.
    /// </summary>
    /// <param name="initialAttacker">The initial attacker.</param>
    /// <param name="damage">The damage.</param>
    ValueTask ApplyPoisonDamageAsync(IAttacker initialAttacker, uint damage)
        => this.ApplyDamageAsync(initialAttacker, damage, DamageAttributes.Poison);

    /// <summary>
    /// Applies the bleeding damage.
    /// </summary>
    /// <param name="initialAttacker">The initial attacker.</param>
    /// <param name="damage">The damage.</param>
    ValueTask ApplyBleedingDamageAsync(IAttacker initialAttacker, uint damage)
        => this.ApplyDamageAsync(initialAttacker, damage, DamageAttributes.Bleed);

    /// <summary>
    /// Applies damage to this instance.
    /// </summary>
    /// <param name="attacker">The initial attacker.</param>
    /// <param name="damage">The damage.</param>
    /// <param name="damageAttributes">The damage attributes.</param>
    ValueTask ApplyDamageAsync(IAttacker attacker, uint damage, DamageAttributes damageAttributes = DamageAttributes.Undefined);

    /// <summary>
    /// Kills the attackable instantly.
    /// </summary>
    ValueTask KillInstantlyAsync();

    /// <summary>
    /// Restores the specified current value by the amount, publishing the change. A no-op when the
    /// vitals are no longer available.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. Stats.CurrentHealth.</param>
    /// <param name="amount">The amount to add.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <remarks>
    /// The default implementation mutates the attribute directly and clamps health to its maximum.
    /// Player and NPC overrides use their own atomic writers, so a regeneration attribute is only
    /// required for those. External implementers inherit this default.
    /// </remarks>
    ValueTask RestoreAsync(AttributeDefinition currentAttribute, double amount)
    {
        var attributes = this.Attributes;
        var maximumAttribute = Stats.IntervalRegenerationAttributes
            .FirstOrDefault(regeneration => regeneration.CurrentAttribute == currentAttribute)?.MaximumAttribute;
        attributes[currentAttribute] = maximumAttribute is { } maximum
            ? Math.Min(attributes[currentAttribute] + (float)amount, attributes[maximum])
            : attributes[currentAttribute] + (float)amount;
        return ValueTask.CompletedTask;
    }

    /// <remarks>
    /// The default implementation multiplies the attribute directly. Player and NPC overrides keep
    /// a living minimum for health.
    /// </remarks>
    ValueTask ScaleAsync(AttributeDefinition currentAttribute, float factor)
    {
        this.Attributes[currentAttribute] *= factor;
        return ValueTask.CompletedTask;
    }
}
