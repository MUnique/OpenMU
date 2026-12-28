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
/// Defines the requirements of the skills which can only be used on the castle siege map while the battle is running.
/// </summary>
internal static class CastleSiegeSkills
{
    /// <summary>
    /// The skills with the required position in a guild, if there is any.
    /// The attack skills are available to everyone, the others only to certain positions in a guild which takes part in the siege.
    /// </summary>
    private static readonly Dictionary<SkillNumber, AttributeDefinition?> Skills = new()
    {
        { SkillNumber.CrescentMoonSlash, null },
        { SkillNumber.Lance, null },
        { SkillNumber.Starfall, null },
        { SkillNumber.SpiralSlash, null },
        { SkillNumber.ManaRays, null },
        { SkillNumber.FireBlast, null },
        { SkillNumber.Charge, null },
        { SkillNumber.Stun, Stats.IsGuildBattleMaster },
        { SkillNumber.CancelStun, Stats.IsGuildBattleMaster },
        { SkillNumber.SwellMana, Stats.IsGuildBattleMaster },
        { SkillNumber.Invisibility, Stats.IsGuildCommander },
        { SkillNumber.CancelInvisibility, Stats.IsGuildCommander },
        { SkillNumber.AbolishMagic, Stats.IsGuildMaster },
    };

    /// <summary>
    /// Gets the attributes which are required by the siege skills.
    /// </summary>
    public static IEnumerable<AttributeDefinition> RequiredAttributes => [Stats.IsSiegeOccupant, Stats.IsSiegeParticipant, Stats.IsGuildMaster, Stats.IsGuildCommander, Stats.IsGuildBattleMaster];

    /// <summary>
    /// Adds the requirements to the siege skills which don't have them yet.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void AddMissingRequirements(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var skill in gameConfiguration.Skills)
        {
            if (!Skills.TryGetValue((SkillNumber)skill.Number, out var positionAttribute))
            {
                continue;
            }

            AddMissingRequirement(context, gameConfiguration, skill, Stats.IsSiegeOccupant);
            if (positionAttribute is not null)
            {
                AddMissingRequirement(context, gameConfiguration, skill, Stats.IsSiegeParticipant);
                AddMissingRequirement(context, gameConfiguration, skill, positionAttribute);
            }
        }
    }

    private static void AddMissingRequirement(IContext context, GameConfiguration gameConfiguration, Skill skill, AttributeDefinition attribute)
    {
        if (skill.Requirements.Any(r => r.Attribute == attribute))
        {
            return;
        }

        var requirement = context.CreateNew<AttributeRequirement>();
        requirement.Attribute = attribute.GetPersistent(gameConfiguration);
        requirement.MinimumValue = 1;
        skill.Requirements.Add(requirement);
    }
}
