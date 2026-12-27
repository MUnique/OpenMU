// <copyright file="ExplosionEffectInitializer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Skills;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Initializer for the explosion effect (book of samut).
/// </summary>
public class ExplosionEffectInitializer : InitializerBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExplosionEffectInitializer"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public ExplosionEffectInitializer(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        var magicEffect = this.Context.CreateNew<MagicEffectDefinition>();
        this.GameConfiguration.MagicEffects.Add(magicEffect);
        magicEffect.Number = (short)MagicEffectNumber.Explosion;
        magicEffect.Name = LocalizedString.FromResource(() => MagicEffectNames.ExplosionEffect);
        magicEffect.InformObservers = true;
        magicEffect.SendDuration = false;
        magicEffect.StopByDeath = true;
        magicEffect.Duration = this.Context.CreateNew<PowerUpDefinitionValue>();

        // Damage is applied 5 times for every second
        magicEffect.Duration.ConstantValue.Value = 5;

        var isBleedingPowerUpDefinition = this.Context.CreateNew<PowerUpDefinition>();
        magicEffect.PowerUpDefinitions.Add(isBleedingPowerUpDefinition);
        isBleedingPowerUpDefinition.TargetAttribute = Stats.IsBleeding.GetPersistent(this.GameConfiguration);
        isBleedingPowerUpDefinition.Boost = this.Context.CreateNew<PowerUpDefinitionValue>();

        // The damage per second depends on the attribute of the caster, which is increased by a master skill.
        var damageMultiplier = this.Context.CreateNew<AttributeRelationship>();
        damageMultiplier.InputAttribute = Stats.BleedingDamageMultiplier.GetPersistent(this.GameConfiguration);
        damageMultiplier.InputOperator = InputOperator.Multiply;
        damageMultiplier.InputOperand = 1;
        isBleedingPowerUpDefinition.Boost.RelatedValues.Add(damageMultiplier);
    }
}