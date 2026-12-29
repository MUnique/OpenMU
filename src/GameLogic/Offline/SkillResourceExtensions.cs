// <copyright file="SkillResourceExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Offline;

using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// Extensions to check whether a player can use a skill, without consuming its resources.
/// </summary>
internal static class SkillResourceExtensions
{
    /// <summary>
    /// Checks that the player complies with the <see cref="Skill.Requirements"/> and has enough mana AND ability (AG)
    /// to cast the skill. Both resources are consumed by skills via <see cref="Skill.ConsumeRequirements"/>.
    /// These are the checks of <see cref="Player.TryConsumeForSkillAsync"/>, which refuses such a skill silently.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="skillEntry">The skill entry.</param>
    /// <returns><c>true</c>, if the player can cast the skill.</returns>
    internal static bool CanCastSkill(this Player player, SkillEntry? skillEntry)
    {
        if (skillEntry?.Skill is not { } skill || player.Attributes is null)
        {
            return true;
        }

        if (!player.CompliesRequirements(skill))
        {
            return false;
        }

        foreach (var requirement in skill.ConsumeRequirements)
        {
            int required = player.GetRequiredValue(requirement, skillEntry);
            if (player.Attributes[requirement.Attribute] < required)
            {
                return false;
            }
        }

        return true;
    }
}
