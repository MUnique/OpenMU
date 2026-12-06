// <copyright file="HitReflector.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Reflects the damage of a hit back to the attacker.
/// </summary>
internal static class HitReflector
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Reflects the damage to the attacker after a short delay, but only if it's still alive then.
    /// </summary>
    /// <param name="defender">The defender which reflects the damage.</param>
    /// <param name="attacker">The attacker which receives the reflected damage.</param>
    /// <param name="damage">The damage to reflect.</param>
    public static void ReflectAfterDelay(Player defender, IAttackable attacker, float damage)
    {
        if (damage < 1)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(Delay).ConfigureAwait(false);
            if (attacker.IsAlive)
            {
                await attacker.ReflectDamageAsync(defender, (uint)damage).ConfigureAwait(false);
            }
        });
    }
}
