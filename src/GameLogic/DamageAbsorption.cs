// <copyright file="DamageAbsorption.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Calculates how the damage of a hit is distributed between shield and health.
/// </summary>
internal static class DamageAbsorption
{
    /// <summary>
    /// Splits the damage of the specified hit: the shield absorbs what it can, the rest reaches the health.
    /// </summary>
    /// <param name="hit">The hit.</param>
    /// <param name="shield">The shield of the defender at the time of the hit.</param>
    /// <returns>The part of the hit which the shield absorbed and the part which reaches the health.</returns>
    public static DamageSplit Split(HitInfo hit, float shield)
    {
        var remainingShield = (int)(shield - hit.ShieldDamage);
        if (remainingShield < 0)
        {
            return new DamageSplit(shield, hit.HealthDamage + (uint)-remainingShield, shield > 0);
        }

        return new DamageSplit(shield - remainingShield, hit.HealthDamage, false);
    }
}
