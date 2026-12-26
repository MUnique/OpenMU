// <copyright file="DamageReflectionPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Reflects the damage of a hit to the attacker, as the reflection attributes of the hit player define it.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.DamageReflectionPlugIn_Name), Description = nameof(PlugInResources.DamageReflectionPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("3555E424-D7C3-419D-BA35-6DEDE42FCD87")]
public class DamageReflectionPlugIn : IAttackableGotHitPlugIn
{
    /// <inheritdoc />
    public ValueTask AttackableGotHitAsync(IAttackable attackable, IAttacker attacker, HitInfo hitInfo)
    {
        if (attackable is not Player defender
            || defender.Attributes is not { } attributes
            || attacker is not (IAttackable or AttackerSurrogate))
        {
            return ValueTask.CompletedTask;
        }

        if (hitInfo.Attributes.HasFlag(DamageAttributes.Poison)
            || hitInfo.Attributes.HasFlag(DamageAttributes.Bleed))
        {
            // Neither Poison nor Bleed damage reflect to the attacker.
            return ValueTask.CompletedTask;
        }

        var attackableAttacker = attacker is AttackerSurrogate surrogate ? surrogate.Owner : (IAttackable)attacker;

        var reflectPercentage = attributes[Stats.DamageReflection];
        if (reflectPercentage > 0)
        {
            HitReflector.ReflectAfterDelay(defender, attackableAttacker, hitInfo.TotalDamage * reflectPercentage);
        }

        if (attacker is not AttackerSurrogate)
        {
            // Raven does not cause full reflect.
            var fullReflectChance = attributes[Stats.FullyReflectDamageAfterHitChance];
            if (fullReflectChance > 0 && Rand.NextRandomBool(fullReflectChance))
            {
                var reflectedDamage = attackableAttacker is Player
                    ? hitInfo.TotalDamage
                    : attackableAttacker.Attributes[Stats.MaximumPhysBaseDmg];
                HitReflector.ReflectAfterDelay(defender, attackableAttacker, reflectedDamage);
            }
        }

        return ValueTask.CompletedTask;
    }
}
