// <copyright file="FixElfSummonSkillRequirementsPlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Corrects the energy requirements of elf summon skills.
/// </summary>
public abstract class FixElfSummonSkillRequirementsPlugInBase : UpdatePlugInBase
{
    private static readonly IReadOnlyDictionary<SkillNumber, int> Requirements = new Dictionary<SkillNumber, int>
    {
        { SkillNumber.SummonGoblin, 30 },
        { SkillNumber.SummonStoneGolem, 60 },
        { SkillNumber.SummonAssassin, 90 },
        { SkillNumber.SummonEliteYeti, 130 },
        { SkillNumber.SummonDarkKnight, 170 },
        { SkillNumber.SummonBali, 210 },
        { SkillNumber.SummonSoldier, 300 },
    };

    /// <inheritdoc />
    public override string Name => PlugInResources.FixElfSummonSkillRequirementsPlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.FixElfSummonSkillRequirementsPlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Applies the corrected requirements.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    internal static void Apply(GameConfiguration gameConfiguration)
    {
        foreach (var (skillNumber, energyRequirement) in Requirements)
        {
            var skill = gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)skillNumber);
            var requirement = skill?.Requirements.FirstOrDefault(r => r.Attribute == Stats.TotalEnergy);
            if (requirement is not null)
            {
                requirement.MinimumValue = energyRequirement;
            }
        }
    }

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        Apply(gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
