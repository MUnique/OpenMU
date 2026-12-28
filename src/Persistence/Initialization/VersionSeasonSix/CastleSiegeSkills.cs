// <copyright file="CastleSiegeSkills.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Defines the skills which can only be used on the castle siege map while the battle is running.
/// </summary>
internal static class CastleSiegeSkills
{
    private static readonly SkillNumber[] Skills =
    [
        SkillNumber.CrescentMoonSlash,
        SkillNumber.Lance,
        SkillNumber.Starfall,
        SkillNumber.SpiralSlash,
        SkillNumber.Stun,
        SkillNumber.CancelStun,
        SkillNumber.SwellMana,
        SkillNumber.Invisibility,
        SkillNumber.CancelInvisibility,
        SkillNumber.AbolishMagic,
        SkillNumber.ManaRays,
        SkillNumber.FireBlast,
        SkillNumber.Charge,
    ];

    /// <summary>
    /// Adds the requirement of <see cref="Stats.IsSiegeOccupant"/> to the siege skills which don't have it yet.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void AddMissingRequirements(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var skill in gameConfiguration.Skills.Where(s => Skills.Contains((SkillNumber)s.Number)))
        {
            if (skill.Requirements.Any(r => r.Attribute == Stats.IsSiegeOccupant))
            {
                continue;
            }

            var requirement = context.CreateNew<AttributeRequirement>();
            requirement.Attribute = Stats.IsSiegeOccupant.GetPersistent(gameConfiguration);
            requirement.MinimumValue = 1;
            skill.Requirements.Add(requirement);
        }
    }
}
