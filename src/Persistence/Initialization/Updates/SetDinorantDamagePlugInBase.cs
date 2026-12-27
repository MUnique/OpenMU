// <copyright file="SetDinorantDamagePlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Properties;

/// <summary>
/// This update adds the increased damage of attacks without a skill to the Horn of Dinorant. Before, it was part of the server code.
/// </summary>
public abstract class SetDinorantDamagePlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.SetDinorantDamagePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.SetDinorantDamagePlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        this.AddStatIfNotExists(context, gameConfiguration, Stats.AttackDamageIncreaseWithoutSkill);
        var increase = Stats.AttackDamageIncreaseWithoutSkill.GetPersistent(gameConfiguration);

        // The server code checked this attribute, so that it was applied to all items which have it.
        foreach (var item in gameConfiguration.Items.Where(i => i.BasePowerUpAttributes.Any(p => p.TargetAttribute == Stats.IsDinorantEquipped)))
        {
            if (item.BasePowerUpAttributes.Any(p => p.TargetAttribute == increase))
            {
                continue;
            }

            var powerUp = context.CreateNew<ItemBasePowerUpDefinition>();
            powerUp.TargetAttribute = increase;
            powerUp.BaseValue = 1.3f;
            powerUp.AggregateType = AggregateType.AddRaw;
            item.BasePowerUpAttributes.Add(powerUp);
        }

        return ValueTask.CompletedTask;
    }
}
