// <copyright file="NpcHealth.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.NPC;

using System.Threading;

/// <summary>
/// The health of an attackable NPC. Exactly one hit owns the death, and a dead NPC stays dead until
/// <see cref="Initialize"/> starts a new life.
/// </summary>
internal sealed class NpcHealth
{
    private const int Dead = -1;

    private int _current = Dead;

    /// <summary>
    /// The result of a hit which was applied to the health.
    /// </summary>
    public enum DamageOutcome
    {
        /// <summary>
        /// The NPC was already dead, so the hit had no effect.
        /// </summary>
        AlreadyDead,

        /// <summary>
        /// The NPC survived the hit.
        /// </summary>
        Survived,

        /// <summary>
        /// The hit took the last health and owns the death.
        /// </summary>
        Lethal,
    }

    /// <summary>
    /// Gets a value indicating whether the current life isn't dead. A fresh life may have zero health.
    /// </summary>
    public bool IsAlive => Volatile.Read(ref this._current) >= 0;

    /// <summary>
    /// Gets the current health, which is zero for a dead NPC.
    /// </summary>
    public int Value => Math.Max(Volatile.Read(ref this._current), 0);

    /// <summary>
    /// Starts a fresh life with the specified health and discards an owned death.
    /// </summary>
    /// <param name="health">The health of the new life, which may be zero.</param>
    public void Initialize(int health)
    {
        Interlocked.Exchange(ref this._current, Math.Max(health, 0));
    }

    /// <summary>
    /// Assigns the current health without reviving a dead NPC.
    /// </summary>
    /// <param name="health">The new health.</param>
    public void Assign(int health)
    {
        var assigned = Math.Max(health, 0);
        while (true)
        {
            var current = Volatile.Read(ref this._current);
            if (current < 0)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref this._current, assigned, current) == current)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Applies damage to the current life.
    /// </summary>
    /// <param name="damage">The damage.</param>
    /// <returns>Whether this hit owns the death.</returns>
    public DamageOutcome ApplyDamage(uint damage)
    {
        while (true)
        {
            var current = Volatile.Read(ref this._current);
            if (current < 0)
            {
                return DamageOutcome.AlreadyDead;
            }

            var remaining = (int)Math.Max(0L, current - (long)damage);
            var next = remaining > 0 ? remaining : Dead;
            if (Interlocked.CompareExchange(ref this._current, next, current) == current)
            {
                return remaining > 0 ? DamageOutcome.Survived : DamageOutcome.Lethal;
            }
        }
    }

    /// <summary>
    /// Restores health up to the specified maximum.
    /// </summary>
    /// <param name="amount">The maximum amount of health to restore.</param>
    /// <param name="maximum">The maximum health after the restoration.</param>
    /// <returns>The restored health.</returns>
    public int Restore(int amount, int maximum)
    {
        if (amount <= 0 || maximum <= 0)
        {
            return 0;
        }

        while (true)
        {
            var current = Volatile.Read(ref this._current);
            if (current <= 0 || current >= maximum)
            {
                return 0;
            }

            var restored = Math.Min(amount, maximum - current);
            if (Interlocked.CompareExchange(ref this._current, current + restored, current) == current)
            {
                return restored;
            }
        }
    }

    /// <summary>
    /// Ends the life without a death, e.g. when the NPC is disposed.
    /// </summary>
    public void Kill()
    {
        Interlocked.Exchange(ref this._current, Dead);
    }
}
