// <copyright file="IShowMonsterSkillAnimationPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Views.World;

/// <summary>
/// Interface of a view whose implementation informs about the special skills of monsters.
/// </summary>
public interface IShowMonsterSkillAnimationPlugIn : IViewPlugIn
{
    /// <summary>
    /// Shows the animation of a special skill of a monster.
    /// </summary>
    /// <param name="monster">The monster which uses the skill.</param>
    /// <param name="target">The target of the skill.</param>
    /// <param name="skillNumber">The number of the monster skill, see <see cref="MonsterSkill.Number"/>.</param>
    ValueTask ShowMonsterSkillAnimationAsync(IAttacker monster, IAttackable target, short skillNumber);
}
