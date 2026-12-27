// <copyright file="DefensiveItemDurabilityPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Decreases the durability of the defensive items of a player who got hit.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.DefensiveItemDurabilityPlugIn_Name), Description = nameof(PlugInResources.DefensiveItemDurabilityPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("14286F91-9E2C-49AF-89BD-77B15B725C02")]
public class DefensiveItemDurabilityPlugIn : IAttackableGotHitPlugIn, ISupportCustomConfiguration<DefensiveItemDurabilityConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public DefensiveItemDurabilityConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new DefensiveItemDurabilityConfiguration();

    /// <inheritdoc />
    public async ValueTask AttackableGotHitAsync(IAttackable attackable, IAttacker attacker, HitInfo hitInfo)
    {
        if (attackable is not Player player
            || player.Attributes is not { } attributes
            || !ItemWear.IsWearRelevant(hitInfo))
        {
            return;
        }

        var configuration = this.Configuration ??= new DefensiveItemDurabilityConfiguration();

        // A player's hit is measured by its damage, so that a strong hit wears the items more. The hit
        // of a monster is measured by its base damage instead, because its damage depends on the target.
        bool isPvpDamage = attacker is Player or IPlayerSurrogate;
        float damage = isPvpDamage ? hitInfo.TotalDamage : attacker.Attributes[Stats.MinimumPhysBaseDmg];

        if (!isPvpDamage)
        {
            await DecreaseMonsterHitDurabilityAsync(player, damage, attributes, configuration).ConfigureAwait(false);
        }

        if (hitInfo.SkillEntry?.Skill?.DamageType == DamageType.Fenrir)
        {
            await DecreaseFenrirDurabilityAsync(player, configuration).ConfigureAwait(false);
        }

        if (Rand.NextRandomBool(hitInfo.SkillEntry?.Attributes?[Stats.RagefulBlowMasteryDurabilityDecChance] ?? 0))
        {
            await DecreaseRagefulBlowDurabilityAsync(player, attributes).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Decreases the durability of a defensive item which took a hit of a monster.
    /// </summary>
    /// <param name="player">The player who wears the item.</param>
    /// <param name="damage">The damage of the hit.</param>
    /// <param name="attributes">The attributes of the player.</param>
    /// <param name="configuration">The configuration of the plugin.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async ValueTask DecreaseMonsterHitDurabilityAsync(Player player, float damage, ItemAwareAttributeSystem attributes, DefensiveItemDurabilityConfiguration configuration)
    {
        var randomDefensiveItem = player.Inventory?.EquippedItems.Where(ItemExtensions.IsDefensiveItem).SelectRandom();
        if (randomDefensiveItem is { Durability: > 0.0 })
        {
            await DecreaseDefenseItemDurabilityAsync(player, randomDefensiveItem, damage, attributes, configuration).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Takes half of the durability of one of the items which can be hit by a fenrir skill effect.
    /// </summary>
    /// <param name="player">The player who wears the item.</param>
    /// <param name="configuration">The configuration of the plugin.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async ValueTask DecreaseFenrirDurabilityAsync(Player player, DefensiveItemDurabilityConfiguration configuration)
    {
        var randomItem = player.Inventory?.EquippedItems.Where(i => i.ItemSlot <= InventoryConstants.BootsSlot).SelectRandom();
        if (randomItem is { Durability: > 0.0 })
        {
            await player.DecreaseItemDurabilityAsync(randomItem, randomItem.Durability * Math.Clamp(configuration.FenrirDurabilityLossPercent, 0, 100) / 100).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Decreases the durability of a random armor item when the rageful blow mastery triggers.
    /// </summary>
    /// <param name="player">The player who wears the item.</param>
    /// <param name="attributes">The attributes of the player.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async ValueTask DecreaseRagefulBlowDurabilityAsync(Player player, ItemAwareAttributeSystem attributes)
    {
        var randomArmorItem = player.Inventory?.EquippedItems.Where(ItemExtensions.IsArmorItem).SelectRandom();
        if (randomArmorItem is { Durability: > 0.0 })
        {
            await player.DecreaseItemDurabilityAsync(
                randomArmorItem,
                randomArmorItem.GetMaximumDurabilityOfOnePiece() * attributes[Stats.DurabilityReductionFactor])
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Decreases the durability of a defensive item which took a hit.
    /// </summary>
    /// <param name="player">The player who wears the item.</param>
    /// <param name="targetItem">The item which took the hit.</param>
    /// <param name="damage">The damage of the hit.</param>
    /// <param name="attributes">The attributes of the player.</param>
    /// <param name="configuration">The configuration of the plugin.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private static async ValueTask DecreaseDefenseItemDurabilityAsync(Player player, Item targetItem, float damage, ItemAwareAttributeSystem attributes, DefensiveItemDurabilityConfiguration configuration)
    {
        if (targetItem.Durability == 0
            || ItemWear.DetermineDefenseItemWearDecrement(
                targetItem,
                attributes,
                damage,
                player.GameContext.Configuration.DamagePerOneItemDurability,
                player.SelectedCharacter?.CharacterClass?.Number,
                configuration) is not { } decrement)
        {
            return;
        }

        await player.DecreaseItemDurabilityAsync(targetItem, decrement).ConfigureAwait(false);
    }
}
