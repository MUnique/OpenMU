// <copyright file="FixSkillBehaviorUpdatePlugInSeason6.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates elemental modifiers and movement settings for Rage Fighter skills and their master skills.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixSkillBehaviorUpdatePlugInBase_Name), Description = nameof(PlugInResources.FixSkillBehaviorUpdatePlugInBase_Description), ResourceType = typeof(PlugInResources))]
[Guid("183f18e4-d611-4a91-9e97-bc35398a3492")]
public class FixSkillBehaviorUpdatePlugInSeason6 : FixSkillBehaviorUpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    protected override void UpdateVersionSpecificSkills(GameConfiguration gameConfiguration)
    {
        this.UpdateSkill(gameConfiguration, SkillNumber.KillingBlow);
        this.UpdateSkill(gameConfiguration, SkillNumber.BeastUppercut);
        this.UpdateSkill(gameConfiguration, SkillNumber.ChainDrive);
        this.UpdateSkill(gameConfiguration, SkillNumber.PhoenixShot, movesToTarget: false);
        this.UpdateSkill(gameConfiguration, SkillNumber.DragonSlasher, movesTarget: false);
        this.UpdateSkill(gameConfiguration, SkillNumber.Charge, movesTarget: false);
        this.UpdateSkill(gameConfiguration, SkillNumber.KillingBlowStrengthener);
        this.UpdateSkill(gameConfiguration, SkillNumber.KillingBlowMastery);
        this.UpdateSkill(gameConfiguration, SkillNumber.BeastUppercutStrengthener);
        this.UpdateSkill(gameConfiguration, SkillNumber.BeastUppercutMastery);
        this.UpdateSkill(gameConfiguration, SkillNumber.ChainDriveStrengthener);
        this.UpdateBlastSkill(gameConfiguration, SkillNumber.BlastStrengthener);
        this.UpdateBlastSkill(gameConfiguration, SkillNumber.BlastStrengthenerDuelMaster);
        this.UpdateFireSlashSkill(gameConfiguration, SkillNumber.FireSlash);
        this.UpdateFireSlashSkill(gameConfiguration, SkillNumber.BloodAttackStrengthen);
    }

    private void UpdateSkill(GameConfiguration gameConfiguration, SkillNumber skillNumber, bool movesToTarget = true, bool movesTarget = true)
    {
        if (gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)skillNumber) is { } skill)
        {
            skill.MovesToTarget = movesToTarget;
            skill.MovesTarget = movesTarget;
        }
    }

    private void UpdateBlastSkill(GameConfiguration gameConfiguration, SkillNumber skillNumber)
    {
        if (gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)skillNumber) is { } masterSkill)
        {
            masterSkill.ElementalModifierTarget = Stats.LightningResistance.GetPersistent(gameConfiguration);
            masterSkill.SkipElementalModifier = true;
        }
    }

    private void UpdateFireSlashSkill(GameConfiguration gameConfiguration, SkillNumber skillNumber)
    {
        if (gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)skillNumber) is { } masterSkill)
        {
            masterSkill.ElementalModifierTarget = Stats.PoisonResistance.GetPersistent(gameConfiguration);
            masterSkill.SkipElementalModifier = true;
        }
    }
}
