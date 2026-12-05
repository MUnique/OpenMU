// <copyright file="SkillExplosionSettings.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Configuration;

using MUnique.OpenMU.Annotations;

/// <summary>
/// Settings of the explosion around a target which got hit by a skill, like the one of Fire Scream.
/// </summary>
/// <remarks>
/// A master skill without these settings uses the ones of the skill it replaces.
/// Settings with a <see cref="Chance"/> of 0 switch an inherited explosion off.
/// </remarks>
[Cloneable]
public partial class SkillExplosionSettings
{
    /// <summary>
    /// Gets or sets the chance that a hit target explodes, between 0 (never) and 1 (always).
    /// </summary>
    public double Chance { get; set; }

    /// <summary>
    /// Gets or sets the share of the hit's total damage which the explosion deals to each attackable around the target,
    /// e.g. 0.1 for a tenth.
    /// </summary>
    public double DamageShare { get; set; }

    /// <summary>
    /// Gets or sets the radius of the explosion around the hit target, in tiles.
    /// </summary>
    public short Radius { get; set; }

    /// <summary>
    /// Gets or sets the time between the hit and the explosion's damage.
    /// </summary>
    public TimeSpan Delay { get; set; }

    /// <summary>
    /// Gets or sets the skill which the attacker shows on each target of the explosion, e.g. Explosion (79) for Fire Scream.
    /// Without it, the explosion's damage comes without an animation.
    /// </summary>
    public virtual Skill? Skill { get; set; }

    /// <inheritdoc />
    public override string ToString()
    {
        return typeof(SkillExplosionSettings).GetTypeCaption();
    }
}
