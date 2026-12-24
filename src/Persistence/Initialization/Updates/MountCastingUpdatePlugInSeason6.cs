// <copyright file="MountCastingUpdatePlugInSeason6.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates mount casting restrictions and mount data for Season 6 Episode 3.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.MountCastingUpdatePlugIn_Name), Description = nameof(PlugInResources.MountCastingUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("74D2F8A6-1C53-47E9-A82B-3F560D971C84")]
public class MountCastingUpdatePlugInSeason6 : MountCastingUpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    protected override void UpdateVersionSpecificSkills(IContext context, GameConfiguration gameConfiguration)
    {
        this.UpdateMountPets(context, gameConfiguration, 2, 3, 4, 37);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.PowerSlash);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.KillingBlow);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.BeastUppercut);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.ChainDrive);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.DragonSlasher);
        this.UpdateMountRestrictedSkill(gameConfiguration, (short)SkillNumber.Charge);

        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.TwistingSlash, Stats.EquippedWeaponCount);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.RagefulBlow, Stats.EquippedWeaponCount);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.DeathStab, Stats.EquippedWeaponCount);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.Impale, Stats.IsSpearEquipped);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.Impale, Stats.IsMountEquipped);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.IceArrow, Stats.ArcheryAttackMode);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.Penetration, Stats.ArcheryAttackMode);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.FireSlash, Stats.EquippedWeaponCount);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.SpiralSlash, Stats.EquippedWeaponCount);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.StrikeofDestruction, Stats.EquippedWeaponCount);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.MultiShot, Stats.ArcheryAttackMode);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.FlameStrike, Stats.EquippedWeaponCount);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.ChainDrive, Stats.IsGloveWeaponEquipped);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.DragonRoar, Stats.IsGloveWeaponEquipped);
        this.EnsureSkillFlagRequirement(context, gameConfiguration, (short)SkillNumber.DragonSlasher, Stats.IsGloveWeaponEquipped);
    }
}
