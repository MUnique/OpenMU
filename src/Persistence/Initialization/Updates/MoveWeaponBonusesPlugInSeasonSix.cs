// <copyright file="MoveWeaponBonusesPlugInSeasonSix.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update adds the damage bonuses of the master skills for the equipped weapon type to the character classes. Before, they were part of the server code.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.MoveWeaponBonusesPlugInSeasonSix_Name), Description = nameof(PlugInResources.MoveWeaponBonusesPlugInSeasonSix_Description), ResourceType = typeof(PlugInResources))]
[Guid("EEBF7B63-BEF8-4523-B4AC-70C133C6A43D")]
public class MoveWeaponBonusesPlugInSeasonSix : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.MoveWeaponBonusesPlugInSeasonSix_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.MoveWeaponBonusesPlugInSeasonSix_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        this.AddStatIfNotExists(context, gameConfiguration, Stats.OneHandedSwordCount);
        this.AddStatIfNotExists(context, gameConfiguration, Stats.WeaponTypeBonusDamage);
        this.AddStatIfNotExists(context, gameConfiguration, Stats.PhysicalDamageBonusBeforeBuffs);

        var swordCount = Stats.OneHandedSwordCount.GetPersistent(gameConfiguration);
        foreach (var sword in gameConfiguration.Items.Where(i => i.BasePowerUpAttributes.Any(p => p.TargetAttribute == Stats.IsOneHandedSwordEquipped)))
        {
            if (sword.BasePowerUpAttributes.Any(p => p.TargetAttribute == swordCount))
            {
                continue;
            }

            var powerUp = context.CreateNew<ItemBasePowerUpDefinition>();
            powerUp.TargetAttribute = swordCount;
            powerUp.BaseValue = 1;
            powerUp.AggregateType = AggregateType.AddRaw;
            sword.BasePowerUpAttributes.Add(powerUp);
        }

        foreach (var characterClass in gameConfiguration.CharacterClasses)
        {
            WeaponBonusHelper.AddWeaponBonuses(context, gameConfiguration, characterClass);
        }

        return ValueTask.CompletedTask;
    }
}
