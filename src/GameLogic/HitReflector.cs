// <copyright file="HitReflector.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// Reflects the damage of a hit back to the attacker.
/// </summary>
internal static class HitReflector
{
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The time provider used for the delayed reflection, to make the delay testable.
    /// </summary>
    internal static TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    /// <summary>
    /// Reflects the damage to the attacker after a short delay, but only if it's still alive then.
    /// </summary>
    /// <param name="defender">The defender which reflects the damage.</param>
    /// <param name="attacker">The attacker which receives the reflected damage.</param>
    /// <param name="damage">The damage to reflect.</param>
    public static void ReflectAfterDelay(Player defender, IAttackable attacker, float damage)
        => _ = ReflectAfterDelayAsync(defender, attacker, damage, DefaultDelay);

    /// <summary>
    /// Reflects the damage to the attacker after the specified delay, but only if it's still alive then.
    /// An error is logged instead of becoming an unobserved task exception.
    /// </summary>
    /// <param name="defender">The defender which reflects the damage.</param>
    /// <param name="attacker">The attacker which receives the reflected damage.</param>
    /// <param name="damage">The damage to reflect.</param>
    /// <param name="delay">The delay before the damage is reflected.</param>
    /// <returns>The task of the delayed reflection.</returns>
    internal static async Task ReflectAfterDelayAsync(Player defender, IAttackable attacker, float damage, TimeSpan delay)
    {
        if (damage < 1)
        {
            return;
        }

        try
        {
            await Task.Delay(delay, HitReflector.TimeProvider).ConfigureAwait(false);
            if (attacker.IsAlive)
            {
                await attacker.ReflectDamageAsync(defender, (uint)damage).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            defender.Logger.LogError(ex, "Error while reflecting {Damage} damage of {Defender} to {Attacker}.", damage, defender, attacker);
        }
    }
}
