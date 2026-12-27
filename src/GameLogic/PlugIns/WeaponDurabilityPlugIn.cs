// <copyright file="WeaponDurabilityPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Decreases the durability of the weapon which a player attacked with.
/// </summary>
[PlugIn]
[PlugInOrder(-100)]
[Display(Name = nameof(PlugInResources.WeaponDurabilityPlugIn_Name), Description = nameof(PlugInResources.WeaponDurabilityPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("CB6233D1-B063-4F64-9FAC-1C84E15E5156")]
public class WeaponDurabilityPlugIn : IAttackerHitTargetPlugIn, ISupportCustomConfiguration<WeaponDurabilityConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public WeaponDurabilityConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new WeaponDurabilityConfiguration();

    /// <inheritdoc />
    public async ValueTask AttackerHitTargetAsync(IAttacker attacker, IAttackable target, HitInfo hitInfo, SkillEntry? skill)
    {
        if (attacker is not Player player || player.Inventory is not { } inventory || player.Attributes is not { } attributes)
        {
            return;
        }

        var weapon = inventory.GetRandomWeapon(skill?.Skill?.DamageType ?? DamageType.Physical);
        if (weapon is null || weapon.Durability == 0)
        {
            return;
        }

        var targetDefense = target is Player targetPlayer
            ? targetPlayer.Attributes?[Stats.DefenseFinal] ?? 0
            : target.Attributes[Stats.DefensePvm];
        var configuration = this.Configuration ??= new WeaponDurabilityConfiguration();
        if (ItemWear.DetermineWeaponWearDecrement(
            weapon,
            attributes,
            targetDefense,
            player.GameContext.Configuration.HitsPerOneItemDurability,
            configuration) is { } decrement)
        {
            await player.DecreaseItemDurabilityAsync(weapon, decrement).ConfigureAwait(false);
        }
    }
}
