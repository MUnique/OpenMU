// <copyright file="FixMasterSkillDisplayValuesPlugInSeason6.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Fixes the displayed values of the passive master skills whose display formula was the same as the value formula,
/// so the client printed the fraction or the multiplier as if it was the percentage.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixMasterSkillDisplayValuesPlugInSeason6_Name), Description = nameof(PlugInResources.FixMasterSkillDisplayValuesPlugInSeason6_Description), ResourceType = typeof(PlugInResources))]
[Guid("838C3428-A97C-4B92-A2B8-01440914932E")]
public class FixMasterSkillDisplayValuesPlugInSeason6 : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Fix the displayed values of master skills";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "Shows the percentage in the tooltips of Defense Success Rate Increase, Mace, Spear and the three Tome Masteries, both Summoned Monster Strengtheners and Durability Reduction (1) and (2), instead of the fraction or multiplier. The effects of the skills do not change. The client has to read the value of Defense Success Rate Increase as a percentage.";

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    /// <remarks>
    /// It's optional, because a client which still uses the value of Defense Success Rate Increase as a multiplier
    /// would show a wrong defense rate.
    /// </remarks>
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 07, 12, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        (SkillNumber Skill, string OldDisplayFormula, string NewDisplayFormula)[] fixes =
        [
            (SkillNumber.DurabilityReduction1, $"{SkillsInitializer.Formula1204} / 100", SkillsInitializer.Formula1204),
            (SkillNumber.DurabilityReduction2, $"{SkillsInitializer.Formula1204} / 100", SkillsInitializer.Formula1204),
            (SkillNumber.DurabilityReduction1FistMaster, $"{SkillsInitializer.Formula1204} / 100", SkillsInitializer.Formula1204),
            (SkillNumber.DurabilityReduction2FistMaster, $"{SkillsInitializer.Formula1204} / 100", SkillsInitializer.Formula1204),
            (SkillNumber.DefenseSuccessRateInc, $"1 + {SkillsInitializer.Formula120} / 100", SkillsInitializer.Formula120),
            (SkillNumber.MaceMastery, $"{SkillsInitializer.Formula120} / 100", SkillsInitializer.Formula120),
            (SkillNumber.SpearMastery, $"{SkillsInitializer.Formula120} / 100", SkillsInitializer.Formula120),
            (SkillNumber.WindTomeMastery, $"{SkillsInitializer.Formula120} / 100", SkillsInitializer.Formula120),
            (SkillNumber.FireTomeMastery, $"{SkillsInitializer.Formula181} / 100", SkillsInitializer.Formula181),
            (SkillNumber.LightningTomeMastery, $"{SkillsInitializer.Formula181} / 100", SkillsInitializer.Formula181),
            (SkillNumber.SummonedMonsterStr1, SkillsInitializer.Formula6020Value, SkillsInitializer.Formula6020),
            (SkillNumber.SummonedMonsterStr2, SkillsInitializer.Formula6020Value, SkillsInitializer.Formula6020),
        ];

        foreach (var (number, oldFormula, newFormula) in fixes)
        {
            var definition = gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)number)?.MasterDefinition;
            if (definition?.DisplayValueFormula == oldFormula)
            {
                definition.DisplayValueFormula = newFormula;
            }
        }

        return ValueTask.CompletedTask;
    }
}
