// <copyright file="MonsterSkill.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Configuration;

using MUnique.OpenMU.Annotations;

/// <summary>
/// A special skill of a monster, which it uses with a certain chance instead of its normal attack.
/// </summary>
/// <remarks>
/// It's not the same as a <see cref="Skill"/>: the game client has its own numbers for the skills of monsters,
/// which overlap with the numbers of the skills of the players. The client only shows the animation of the skill,
/// so everything else is decided by the server. A skill hits with the damage of a normal attack.
/// </remarks>
[Cloneable]
public partial class MonsterSkill
{
    /// <summary>
    /// Gets or sets the number of the monster skill, by which the game client selects the animation.
    /// </summary>
    /// <remarks>
    /// The client knows for each monster which numbers it can show. For other numbers, it shows the normal attack.
    /// </remarks>
    public short Number { get; set; }

    /// <summary>
    /// Gets or sets the chance in percent that the monster uses this skill instead of its normal attack.
    /// </summary>
    /// <remarks>
    /// When a monster has several skills, their chances add up. With 20 and 10 percent, 70 percent of the attacks are normal ones.
    /// </remarks>
    public int ChancePercent { get; set; }

    /// <summary>
    /// Gets or sets the radius of the area in which the skill hits. When it's 0, the skill only hits the target.
    /// </summary>
    public byte Radius { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the area of the skill is around the monster. Otherwise, it's around the target.
    /// </summary>
    public bool IsAroundMonster { get; set; }

    /// <summary>
    /// Gets or sets the magic effect which can be applied to the hit targets, e.g. a stun. Optional.
    /// </summary>
    public virtual MagicEffectDefinition? MagicEffect { get; set; }

    /// <summary>
    /// Gets or sets the chance in percent to apply the <see cref="MagicEffect"/>. It's determined separately for each hit target.
    /// </summary>
    public int MagicEffectChancePercent { get; set; }

    /// <summary>
    /// Gets or sets the duration of the <see cref="MagicEffect"/>. When it's not set, the duration of the magic effect definition is used.
    /// </summary>
    public TimeSpan? MagicEffectDuration { get; set; }

    /// <summary>
    /// Gets or sets the number of fields by which hit players can be pushed away from the monster.
    /// </summary>
    public byte PushDistance { get; set; }

    /// <summary>
    /// Gets or sets the chance in percent to push a hit player away. It's determined separately for each hit player.
    /// </summary>
    public int PushChancePercent { get; set; }

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{this.Number} ({this.ChancePercent} %)";
    }
}
