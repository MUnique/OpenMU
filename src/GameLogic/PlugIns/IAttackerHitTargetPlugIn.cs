// <copyright file="IAttackerHitTargetPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A plugin interface which is called when an attacker successfully hit a target.
/// </summary>
[Guid("695AB442-F81F-4077-BD6C-007878FA8285")]
[PlugInPoint("Attacker hit target", "Plugins which are executed when an attacker hit a target, e.g. for the wear of the weapon or a health toll.")]
public interface IAttackerHitTargetPlugIn
{
    /// <summary>
    /// Is called when the <paramref name="attacker"/> hit the <paramref name="target"/>.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="target">The target which was hit.</param>
    /// <param name="hitInfo">The hit information.</param>
    /// <param name="skill">The skill which was used, if any.</param>
    ValueTask AttackerHitTargetAsync(IAttacker attacker, IAttackable target, HitInfo hitInfo, SkillEntry? skill);
}
