// <copyright file="IPlayerSkillRestrictionPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.ComponentModel;
using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Plugins which can prevent a player from using a skill,
/// e.g. a Castle Siege skill outside of the battle.
/// </summary>
[Guid("FE218EF8-6825-4159-A9B1-8D293E0235E8")]
[PlugInPoint("Player skill restriction", "Plugins which can prevent a player from using a skill.")]
public interface IPlayerSkillRestrictionPlugIn
{
    /// <summary>
    /// Checks if the player may use the skill.
    /// </summary>
    /// <param name="player">The player who wants to use the skill.</param>
    /// <param name="skill">The skill.</param>
    /// <param name="eventArgs">The event args. A plugin sets <see cref="CancelEventArgs.Cancel"/> to prevent the usage.</param>
    void CheckSkill(Player player, Skill skill, CancelEventArgs eventArgs);
}
