// <copyright file="MountCastingUpdatePlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Updates mount casting restrictions and mount-equipped state.
/// </summary>
public abstract class MountCastingUpdatePlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.MountCastingUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.MountCastingUpdatePlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        this.AddStatIfNotExists(context, gameConfiguration, Stats.IsMountEquipped);

        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.Defense);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.FallingSlash);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.Lunge);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.Uppercut);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.Cyclone);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.Slash);
        this.UpdateVersionSpecificSkills(context, gameConfiguration);

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Updates mount casting data which exists only in a specific game version.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    protected virtual void UpdateVersionSpecificSkills(IContext context, GameConfiguration gameConfiguration)
    {
    }

    /// <summary>
    /// Adds mount-equipped state to mount pet definitions.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="mountPetNumbers">The mount pet item numbers.</param>
    protected void UpdateMountPets(IContext context, GameConfiguration gameConfiguration, params byte[] mountPetNumbers)
    {
        var mountAttribute = Stats.IsMountEquipped.GetPersistent(gameConfiguration);
        foreach (var mountPet in gameConfiguration.Items.Where(item =>
                     item.Group == 13
                     && mountPetNumbers.Contains((byte)item.Number)))
        {
            if (mountPet.BasePowerUpAttributes.Any(powerUp => powerUp.TargetAttribute == mountAttribute))
            {
                continue;
            }

            var powerUp = context.CreateNew<MUnique.OpenMU.DataModel.Configuration.Items.ItemBasePowerUpDefinition>();
            powerUp.TargetAttribute = mountAttribute;
            powerUp.BaseValue = 1;
            powerUp.AggregateType = AggregateType.AddRaw;
            mountPet.BasePowerUpAttributes.Add(powerUp);
        }
    }

    /// <summary>
    /// Marks a skill as not castable while a mount is equipped.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="skillNumber">The skill number.</param>
    protected void UpdateMountRestrictedSkill(GameConfiguration gameConfiguration, short skillNumber)
    {
        if (gameConfiguration.Skills.FirstOrDefault(skill => skill.Number == skillNumber) is { } skill)
        {
            skill.IsCastableOnMount = false;
        }
    }

    /// <summary>
    /// Ensures that a skill has the specified flag requirement.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="skillNumber">The skill number.</param>
    /// <param name="attribute">The required flag attribute.</param>
    protected void EnsureSkillFlagRequirement(
        IContext context,
        GameConfiguration gameConfiguration,
        short skillNumber,
        AttributeDefinition attribute)
    {
        this.AddStatIfNotExists(context, gameConfiguration, attribute);

        if (gameConfiguration.Skills.FirstOrDefault(skill => skill.Number == skillNumber) is not { } skill)
        {
            return;
        }

        var persistentAttribute = attribute.GetPersistent(gameConfiguration);
        if (skill.Requirements.FirstOrDefault(requirement => requirement.Attribute == persistentAttribute) is not { } requirement)
        {
            requirement = context.CreateNew<AttributeRequirement>();
            requirement.Attribute = persistentAttribute;
            skill.Requirements.Add(requirement);
        }

        requirement.MinimumValue = 1;
    }
}
