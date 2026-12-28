// <copyright file="SetBleedingDamagePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update sets the damage of the bleeding effects at their power ups. Before, it was part of the server code,
/// and the value of these power ups was always 1.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetBleedingDamagePlugIn_Name), Description = nameof(PlugInResources.SetBleedingDamagePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("1BFF2942-327E-4C21-88EB-74FD7376A4E1")]
public class SetBleedingDamagePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The multiplier which was used before for all bleeding effects except the one of the explosion skill.
    /// </summary>
    private const float DefaultMultiplier = 0.6f;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.SetBleedingDamagePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.SetBleedingDamagePlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override IEnumerable<UpdateDependency> DependsOn => [typeof(FixSummonerCurseSkillsPlugIn).GUID];

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var effect in gameConfiguration.MagicEffects)
        {
            foreach (var powerUp in effect.PowerUpDefinitions.Where(p => p.TargetAttribute == Stats.IsBleeding))
            {
                if (powerUp.Boost is not { ConstantValue.Value: 1, RelatedValues.Count: 0 } boost)
                {
                    // It has a damage already.
                    continue;
                }

                if (effect.Number != (short)MagicEffectNumber.Explosion)
                {
                    boost.ConstantValue.Value = DefaultMultiplier;
                    continue;
                }

                boost.ConstantValue.Value = 0;
                var damageMultiplier = context.CreateNew<AttributeRelationship>();
                damageMultiplier.InputAttribute = Stats.BleedingDamageMultiplier.GetPersistent(gameConfiguration);
                damageMultiplier.InputOperator = InputOperator.Multiply;
                damageMultiplier.InputOperand = 1;
                boost.RelatedValues.Add(damageMultiplier);
            }
        }

        return ValueTask.CompletedTask;
    }
}
