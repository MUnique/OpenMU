// <copyright file="PlayerVitals.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Owns the current values of a player, i.e. its health, shield, mana and ability.
/// </summary>
/// <remarks>
/// It's the only place which changes them, so that a hit, a potion, a regeneration tick or a lowered
/// maximum can't overwrite each other's read-modify-write. Additionally, only one hit can own a death:
/// once a commit took the last health, every further one is rejected until <see cref="Revive"/> starts
/// the next life.
/// </remarks>
internal sealed class PlayerVitals
{
    /// <summary>
    /// The fraction of the maximum ability a character starts with when it enters the game.
    /// </summary>
    private const float AbilityStartFraction = 0.5f;

    /// <summary>
    /// The minimum health of a living player. Scaled health is clamped to it, so that a non-lethal
    /// change can't leave the player in the range which <see cref="CommitDeath"/> treats as death.
    /// </summary>
    private const float MinimumHealthWhileAlive = 1;

    private static readonly Stats.Regeneration[] RegenerationValues = Stats.IntervalRegenerationAttributes.ToArray();

    private readonly object _gate = new();
    private readonly ItemAwareAttributeSystem _attributes;

    private bool _deathOwned;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerVitals"/> class.
    /// </summary>
    /// <param name="attributes">The attributes of the player.</param>
    public PlayerVitals(ItemAwareAttributeSystem attributes)
    {
        this._attributes = attributes;
    }

    /// <summary>
    /// Gets a value indicating whether this life is already over, i.e. a commit took its last health.
    /// </summary>
    public bool IsDeathOwned => this._deathOwned;

    /// <summary>
    /// Applies a hit: the health toll is paid first, then the shield absorbs its part and the rest
    /// reaches the health.
    /// </summary>
    /// <param name="hit">The hit.</param>
    /// <param name="healthToll">The health which the player pays for getting hit, before the damage is applied.</param>
    /// <param name="fullyRecoverHealthAfterHit">A value indicating whether the hit is fully recovered before the damage is applied.</param>
    /// <returns>
    /// The commit, which tells which part of the hit took effect (rejected when this life is already over),
    /// and the attributes which changed while the vitals lock was held.
    /// </returns>
    public (HitCommit Commit, IReadOnlyList<IAttribute> Changes) TakeHit(HitInfo hit, float healthToll, bool fullyRecoverHealthAfterHit)
        => this.ExecuteDeferredCore(() =>
        {
            if (this._deathOwned)
            {
                return HitCommit.Rejected;
            }

            var health = Math.Max(0, this._attributes[Stats.CurrentHealth] - healthToll);
            if (fullyRecoverHealthAfterHit)
            {
                health = this._attributes[Stats.MaximumHealth];
            }

            var shield = Math.Max(0, this._attributes[Stats.CurrentShield]);
            var split = DamageAbsorption.Split(hit, shield);
            this._attributes[Stats.CurrentShield] = shield - split.ShieldDamage;
            this._attributes[Stats.CurrentHealth] = Math.Max(0, health - split.HealthDamage);
            return this.CommitDeath(split);
        });

    /// <summary>
    /// Applies a health cost which the player pays for a hit it dealt, e.g. a skill's toll.
    /// </summary>
    /// <param name="amount">The health which the player pays.</param>
    /// <returns>The commit, which tells whether the cost took the last health, and the attributes which changed while the vitals lock was held.</returns>
    public (HitCommit Commit, IReadOnlyList<IAttribute> Changes) TakeHealthToll(float amount)
        => this.ExecuteDeferredCore(() =>
        {
            if (this._deathOwned)
            {
                return HitCommit.Rejected;
            }

            this._attributes[Stats.CurrentHealth] = Math.Max(0, this._attributes[Stats.CurrentHealth] - amount);
            return this.CommitDeath(default);
        });

    /// <summary>
    /// Adds the amount to the specified current value, limited by its maximum. It's ignored when this
    /// life is over, because a corpse has nothing to heal.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <param name="amount">The amount to add.</param>
    /// <returns>The attributes which changed while the vitals lock was held.</returns>
    public IReadOnlyList<IAttribute> Restore(AttributeDefinition currentAttribute, double amount)
        => this.Restore(currentAttribute, amount, wholePoints: false);

    /// <summary>
    /// Adds the amount to the specified current value like <see cref="Restore(AttributeDefinition, double)"/>, but limits the result
    /// to whole points. Potions recover whole points, as in the original game.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <param name="amount">The amount to add.</param>
    /// <returns>The attributes which changed while the vitals lock was held.</returns>
    public IReadOnlyList<IAttribute> RestoreWholePoints(AttributeDefinition currentAttribute, double amount)
        => this.Restore(currentAttribute, amount, wholePoints: true);

    /// <summary>
    /// Applies the mana which a hit costs and/or recovers, in one lock section so that neither part
    /// overwrites the other and a death can't slip in between.
    /// </summary>
    /// <param name="manaToll">The mana which the hit costs.</param>
    /// <param name="fullyRecover">A value indicating whether the mana is fully recovered before the toll is paid.</param>
    /// <returns>The attributes which changed while the vitals lock was held.</returns>
    public IReadOnlyList<IAttribute> ApplyManaAfterHit(uint manaToll, bool fullyRecover)
        => this.ExecuteDeferred(() =>
        {
            if (this._deathOwned)
            {
                return;
            }

            if (fullyRecover)
            {
                this._attributes[Stats.CurrentMana] = this._attributes[Stats.MaximumMana];
            }

            if (manaToll > 0)
            {
                this._attributes[Stats.CurrentMana] = Math.Max(0, this._attributes[Stats.CurrentMana] - manaToll);
            }
        });

    /// <summary>
    /// Reduces the specified current value by the amount, limited by zero, e.g. the mana toll of a hit.
    /// It's ignored when this life is over.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentMana"/>.</param>
    /// <param name="amount">The amount to subtract.</param>
    /// <returns>The attributes which changed while the vitals lock was held.</returns>
    public IReadOnlyList<IAttribute> Reduce(AttributeDefinition currentAttribute, double amount)
        => this.ExecuteDeferred(() =>
        {
            if (this._deathOwned)
            {
                return;
            }

            this._attributes[currentAttribute] = (float)Math.Max(0, this._attributes[currentAttribute] - amount);
        });

    /// <summary>
    /// Multiplies the specified current value, e.g. a party cost or a weakening skill. It's ignored
    /// when this life is over. Health is kept at a living minimum, because a scaled value must not
    /// decide a death - only a commit may own one.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <param name="factor">The factor to apply.</param>
    /// <returns>The attributes which changed while the vitals lock was held.</returns>
    public IReadOnlyList<IAttribute> Scale(AttributeDefinition currentAttribute, float factor)
        => this.ExecuteDeferred(() =>
        {
            if (this._deathOwned)
            {
                return;
            }

            var value = this._attributes[currentAttribute];
            var scaledValue = value * factor;
            if (currentAttribute == Stats.CurrentHealth && value >= MinimumHealthWhileAlive)
            {
                // A party cost or a weakening skill is not a hit: it doesn't own a death, so it must not
                // leave the health in the range which CommitDeath treats as death without a commit.
                scaledValue = Math.Max(MinimumHealthWhileAlive, scaledValue);
            }

            this._attributes[currentAttribute] = scaledValue;
        });

    /// <summary>
    /// Limits the current value which belongs to the specified maximum, which is necessary after that
    /// maximum was lowered.
    /// </summary>
    /// <param name="maximumAttribute">The maximum attribute, e.g. <see cref="Stats.MaximumHealth"/>.</param>
    /// <returns>The attributes which changed while the vitals lock was held.</returns>
    public IReadOnlyList<IAttribute> EnforceMaximum(AttributeDefinition maximumAttribute)
    {
        for (var i = 0; i < RegenerationValues.Length; i++)
        {
            if (RegenerationValues[i].MaximumAttribute == maximumAttribute)
            {
                var currentAttribute = RegenerationValues[i].CurrentAttribute;
                return this.ExecuteDeferred(() => this.ClampToMaximum(currentAttribute, maximumAttribute));
            }
        }

        return [];
    }

    /// <summary>
    /// Sets all current values to their maximums, e.g. on a level up.
    /// </summary>
    /// <returns>The attributes which changed while the vitals lock was held.</returns>
    public IReadOnlyList<IAttribute> SetToMaximums()
        => this.ExecuteDeferred(this.SetCurrentValuesToMaximums);

    /// <summary>
    /// Prepares the current values for a character which enters the game: shield and mana start at
    /// their maximum, ability at half of it, and the health restored from the previous session is
    /// limited by its maximum.
    /// </summary>
    /// <remarks>
    /// The changes are not published, because the caller sends the complete character stats right afterwards.
    /// </remarks>
    public void ResetForEnterGame()
    {
        this.ExecuteDeferred(() =>
        {
            this._attributes[Stats.CurrentShield] = this._attributes[Stats.MaximumShield];
            this._attributes[Stats.CurrentMana] = this._attributes[Stats.MaximumMana];
            this._attributes[Stats.CurrentAbility] = this._attributes[Stats.MaximumAbility] * AbilityStartFraction;
            this._attributes[Stats.CurrentHealth] = Math.Min(this._attributes[Stats.CurrentHealth], this._attributes[Stats.MaximumHealth]);
        });
    }

    /// <summary>
    /// Ends the current life: the health is zero and no further commit can take it.
    /// </summary>
    /// <returns>
    /// The commit, which is rejected when this life was already over, and the attributes which changed
    /// while the vitals lock was held.
    /// </returns>
    public (HitCommit Commit, IReadOnlyList<IAttribute> Changes) Kill()
        => this.ExecuteDeferredCore(() =>
        {
            if (this._deathOwned)
            {
                return HitCommit.Rejected;
            }

            this._attributes[Stats.CurrentHealth] = 0;
            this._deathOwned = true;
            return HitCommit.Lethal(default);
        });

    /// <summary>
    /// Gives up the ownership of the death without restoring the health, so that the next hit can
    /// retry it. It's used when the death couldn't be announced, e.g. because the player was in a
    /// state which couldn't advance to <see cref="PlayerState.Dead"/>.
    /// </summary>
    public void RollbackDeath()
    {
        lock (this._gate)
        {
            this._deathOwned = false;
        }
    }

    /// <summary>
    /// Starts the next life with full current values.
    /// </summary>
    /// <returns>The attributes which changed while the vitals lock was held.</returns>
    public IReadOnlyList<IAttribute> Revive()
        => this.ExecuteDeferred(() =>
        {
            this._deathOwned = false;
            this.SetCurrentValuesToMaximums();
        });

    /// <summary>
    /// Starts the next life with full current values, but only if no lethal hit claimed the current
    /// life in the meantime. Checking and reviving happens under the same lock, so a hit can't land
    /// between the check and the reset and get erased.
    /// </summary>
    /// <param name="changes">The attributes which changed while the vitals lock was held.</param>
    /// <returns><c>true</c> if the life was revived; <c>false</c> if a lethal hit already owns it.</returns>
    public bool TryReviveIfNotDeathOwned(out IReadOnlyList<IAttribute> changes)
    {
        var (revived, changed) = this.ExecuteDeferredCore(() =>
        {
            if (this._deathOwned)
            {
                return false;
            }

            this.SetCurrentValuesToMaximums();
            return true;
        });

        changes = changed;
        return revived;
    }

    private static AttributeDefinition MaximumOf(AttributeDefinition currentAttribute)
    {
        for (var i = 0; i < RegenerationValues.Length; i++)
        {
            if (RegenerationValues[i].CurrentAttribute == currentAttribute)
            {
                return RegenerationValues[i].MaximumAttribute;
            }
        }

        throw new ArgumentOutOfRangeException(
            nameof(currentAttribute),
            currentAttribute,
            "The attribute is not a current value of a player.");
    }

    private void ClampToMaximum(AttributeDefinition currentAttribute, AttributeDefinition maximumAttribute)
    {
        var maximum = this._attributes[maximumAttribute];
        if (this._attributes[currentAttribute] > maximum)
        {
            this._attributes[currentAttribute] = maximum;
        }
    }

    private IReadOnlyList<IAttribute> ExecuteDeferred(Action action)
        => this.ExecuteDeferredCore(action);

    private (T Result, IReadOnlyList<IAttribute> Changes) ExecuteDeferredCore<T>(Func<T> action)
    {
        lock (this._gate)
        {
            var batch = this._attributes.DeferNotifications();
            T result;
            try
            {
                result = action();
            }
            finally
            {
                batch.Dispose();
            }

            return (result, batch.Changes);
        }
    }

    private IReadOnlyList<IAttribute> ExecuteDeferredCore(Action action)
    {
        lock (this._gate)
        {
            var batch = this._attributes.DeferNotifications();
            try
            {
                action();
            }
            finally
            {
                batch.Dispose();
            }

            return batch.Changes;
        }
    }

    private IReadOnlyList<IAttribute> Restore(AttributeDefinition currentAttribute, double amount, bool wholePoints)
    {
        if (amount <= 0 || this.IsAtMaximum(currentAttribute))
        {
            // Nothing to recover - neither the lock nor a change batch is worth it.
            return [];
        }

        return this.ExecuteDeferred(() =>
        {
            if (this._deathOwned)
            {
                return;
            }

            var maximum = this._attributes[MaximumOf(currentAttribute)];
            var recovered = Math.Min(maximum, this._attributes[currentAttribute] + amount);
            this._attributes[currentAttribute] = wholePoints ? (float)Math.Floor(recovered) : (float)recovered;
        });
    }

    /// <summary>
    /// Determines whether the current value already reached its maximum. It's read without the lock,
    /// because it is only a shortcut for the common case that there is nothing to recover.
    /// </summary>
    /// <param name="currentAttribute">The current value, e.g. <see cref="Stats.CurrentHealth"/>.</param>
    /// <returns><c>true</c>, if there is nothing to recover.</returns>
    private bool IsAtMaximum(AttributeDefinition currentAttribute)
        => this._attributes[currentAttribute] >= this._attributes[MaximumOf(currentAttribute)];

    private HitCommit CommitDeath(DamageSplit split)
    {
        this._deathOwned = this._attributes[Stats.CurrentHealth] < MinimumHealthWhileAlive;
        return this._deathOwned ? HitCommit.Lethal(split) : HitCommit.Accepted(split);
    }

    private void SetCurrentValuesToMaximums()
    {
        foreach (var currentValue in RegenerationValues)
        {
            this._attributes[currentValue.CurrentAttribute] = this._attributes[currentValue.MaximumAttribute];
        }
    }
}
