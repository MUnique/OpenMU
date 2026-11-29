// <copyright file="AreaSkillSettings.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Configuration;

using MUnique.OpenMU.Annotations;

/// <summary>
/// Settings for area skills.
/// </summary>
[Cloneable]
public partial class AreaSkillSettings
{
    /// <summary>
    /// Gets or sets a value indicating whether to use a frustum to filter potential targets.
    /// </summary>
    public bool UseFrustumFilter { get; set; }

    /// <summary>
    /// Gets or sets the width of the frustum at the start.
    /// </summary>
    public float FrustumStartWidth { get; set; }

    /// <summary>
    /// Gets or sets the width of the frustum at the end.
    /// </summary>
    public float FrustumEndWidth { get; set; }

    /// <summary>
    /// Gets or sets the distance.
    /// </summary>
    public float FrustumDistance { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to consider the target area coordinate to filter potential targets.
    /// </summary>
    public bool UseTargetAreaFilter { get; set; }

    /// <summary>
    /// Gets or sets the target area diameter.
    /// </summary>
    public float TargetAreaDiameter { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to use deferred hits,
    /// for skills which take a while to visually arrive at the target.
    /// </summary>
    public bool UseDeferredHits { get; set; }

    /// <summary>
    /// Gets or sets the delay per one distance, when <see cref="UseDeferredHits"/> is active.
    /// </summary>
    public TimeSpan DelayPerOneDistance { get; set; }

    /// <summary>
    /// Gets or sets the delay between hits.
    /// </summary>
    public TimeSpan DelayBetweenHits { get; set; }

    /// <summary>
    /// Gets or sets the minimum number of hits per target.
    /// </summary>
    public int MinimumNumberOfHitsPerTarget { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of hits per target.
    /// </summary>
    public int MaximumNumberOfHitsPerTarget { get; set; }

    /// <summary>
    /// Gets or sets the minimum number of hits per attack, after which subsequent hits have a reduced chance to hit.
    /// </summary>
    public int MinimumNumberOfHitsPerAttack { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of hits per attack.
    /// </summary>
    public int MaximumNumberOfHitsPerAttack { get; set; }

    /// <summary>
    /// Gets or sets the hit chance per distance multiplier.
    /// E.g. when set to 0.9 and the target is 5 steps away,
    /// the chance to hit is 0.9^5 = 0.59.
    /// </summary>
    public float HitChancePerDistanceMultiplier { get; set; }

    /// <summary>
    /// Gets or sets the number of projectiles/arrows that are fired.
    /// When greater than 1, the projectiles are evenly distributed within the frustum.
    /// Each target can only be hit by projectiles whose paths cross the target's position.
    /// Default is 1 (single projectile).
    /// </summary>
    public int ProjectileCount { get; set; }

    /// <summary>
    /// Gets or sets the effect range of the skill, which is the maximum distance from the target area center.
    /// </summary>
    public int EffectRange { get; set; }

    /// <summary>
    /// Gets or sets the chance that a hit target explodes and damages the attackables around it. 0 means no explosion.
    /// </summary>
    public double ExplosionChance { get; set; }

    /// <summary>
    /// Gets or sets the share of the hit's total damage which the explosion deals to each attackable around the target.
    /// </summary>
    public double ExplosionDamageShare { get; set; }

    /// <summary>
    /// Gets or sets the radius of the explosion around the hit target.
    /// </summary>
    public short ExplosionRadius { get; set; }

    /// <summary>
    /// Gets or sets the time between the hit and the explosion's damage.
    /// </summary>
    public TimeSpan ExplosionDelay { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of targets of one rage attack, like the one of Dark Side. 0 means no limit.
    /// </summary>
    public int MaximumNumberOfTargets { get; set; }

    /// <inheritdoc />
    public override string ToString()
    {
        return typeof(AreaSkillSettings).GetTypeCaption();
    }
}