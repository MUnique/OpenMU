// <copyright file="ItemWear.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns;

/// <summary>
/// The wear formulas of items: how much durability a weapon, an armor item or a pet loses on a hit.
/// </summary>
/// <remarks>
/// The values are defined by the configurations of the plugins which apply them. The formulas are kept together here,
/// so that the plugins and the tests which check them use the same calculation.
/// </remarks>
internal static class ItemWear
{
    /// <summary>
    /// Determines whether a hit wears the items of the hit player.
    /// </summary>
    /// <param name="hitInfo">The hit information.</param>
    /// <returns><c>true</c>, if the hit wears items; otherwise, <c>false</c>.</returns>
    internal static bool IsWearRelevant(HitInfo hitInfo)
    {
        return hitInfo is not { HealthDamage: 0, ShieldDamage: 0 }
            && (hitInfo.Attributes & (DamageAttributes.Poison | DamageAttributes.Bleed | DamageAttributes.Reflected)) == 0;
    }

    /// <summary>
    /// Reads the item duration increase attribute and falls back to <c>1</c> when it is not set.
    /// </summary>
    /// <param name="attributes">The attributes of the player.</param>
    /// <param name="stat">The duration increase attribute.</param>
    /// <returns>The configured increase, or <c>1</c> when the attribute is <c>0</c>.</returns>
    internal static float GetItemDurationIncrease(IAttributeSystem attributes, AttributeDefinition stat)
    {
        var increase = attributes[stat];
        return increase > 0 ? increase : 1;
    }

    /// <summary>
    /// Determines the defense which a defensive item contributes to the durability loss of a hit.
    /// </summary>
    /// <param name="item">The defensive item.</param>
    /// <param name="attributes">The attributes of the player who wears it.</param>
    /// <param name="characterClassNumber">The number of the character class of the player.</param>
    /// <param name="configuration">The configuration with the factors.</param>
    /// <returns>The relevant defense, or <c>null</c> when the item takes no wear from a hit.</returns>
    internal static DefenseItemWear? DetermineDefenseItemWear(
        Item item,
        ItemAwareAttributeSystem attributes,
        byte? characterClassNumber,
        DefensiveItemDurabilityConfiguration configuration)
    {
        if (item.IsShield())
        {
            // A shield absorbs the damage with its own attribute.
            return new DefenseItemWear(attributes[Stats.DefenseShield], configuration.ShieldDefenseFactor);
        }

        if (!attributes.ItemPowerUps.TryGetValue(item, out var itemPowerUps))
        {
            return null;
        }

        var defense = attributes.GetComposableAttribute(Stats.DefenseBase)?.Elements
            .Where(e => e.AggregateType == AggregateType.AddRaw && itemPowerUps.Contains(e))
            .Sum(e => e.Value) ?? 0;

        return defense > 0
            ? new DefenseItemWear(defense, GetArmorDefenseFactor(characterClassNumber, configuration))
            : null;
    }

    /// <summary>
    /// Determines how much durability a defensive item loses on a hit.
    /// </summary>
    /// <param name="item">The defensive item.</param>
    /// <param name="attributes">The attributes of the player who wears it.</param>
    /// <param name="damage">The damage of the hit.</param>
    /// <param name="damagePerOneItemDurability">The configured damage per one item durability.</param>
    /// <param name="characterClassNumber">The number of the character class of the player.</param>
    /// <param name="configuration">The configuration with the factors.</param>
    /// <returns>The decrement, or <c>null</c> when the item takes no wear from the hit.</returns>
    internal static double? DetermineDefenseItemWearDecrement(
        Item item,
        ItemAwareAttributeSystem attributes,
        float damage,
        double damagePerOneItemDurability,
        byte? characterClassNumber,
        DefensiveItemDurabilityConfiguration configuration)
    {
        if (DetermineDefenseItemWear(item, attributes, characterClassNumber, configuration) is not { } wear)
        {
            return null;
        }

        var itemDurationIncrease = GetItemDurationIncrease(attributes, Stats.WeaponAndArmorDurationIncrease);
        var damageToDefenseRatio = damage / (wear.Defense * wear.Factor);
        return LimitWear(damageToDefenseRatio / (damagePerOneItemDurability * itemDurationIncrease));
    }

    /// <summary>
    /// Determines how a weapon wears when its owner attacks with it.
    /// </summary>
    /// <param name="weapon">The weapon which was used.</param>
    /// <param name="attributes">The attributes of the player who used it.</param>
    /// <param name="configuration">The configuration with the factors.</param>
    /// <returns>How the weapon's damage and the target's defense count for the wear.</returns>
    internal static WeaponWear DetermineWeaponWear(Item weapon, ItemAwareAttributeSystem attributes, WeaponDurabilityConfiguration configuration)
    {
        if (weapon.IsWizardryWeapon(out _) && !weapon.CanHaveSkill())
        {
            return MagicWeaponWear(Stats.StaffRise, configuration);
        }

        if (weapon.IsBook(out _))
        {
            return MagicWeaponWear(Stats.BookRise, configuration);
        }

        // The right weapon of a double wielder is compared with its own damage contribution, because
        // the left weapon has its own wear.
        var damageAttribute = attributes[Stats.HasDoubleWield] > 0 && weapon.ItemSlot == InventoryConstants.RightHandSlot
            ? Stats.MinPhysBaseDmgByRightWeapon
            : Stats.MinimumPhysBaseDmgByWeapon;

        var hitsFactor = attributes[Stats.ArcheryAttackMode] > 0 ? configuration.RangedWeaponHitsFactor : 1;
        return new WeaponWear(damageAttribute, configuration.PhysicalWeaponDefenseFactor, configuration.PhysicalWeaponDamageFactor, hitsFactor);
    }

    /// <summary>
    /// Determines how much durability a weapon loses when its owner hits a target with it.
    /// </summary>
    /// <param name="weapon">The weapon which was used.</param>
    /// <param name="attributes">The attributes of the player who used it.</param>
    /// <param name="targetDefense">The defense of the target.</param>
    /// <param name="hitsPerOneItemDurability">The configured hits per one item durability.</param>
    /// <param name="configuration">The configuration with the factors.</param>
    /// <returns>The decrement, or <c>null</c> when the weapon takes no wear from the hit.</returns>
    internal static double? DetermineWeaponWearDecrement(
        Item weapon,
        ItemAwareAttributeSystem attributes,
        float targetDefense,
        double hitsPerOneItemDurability,
        WeaponDurabilityConfiguration configuration)
    {
        if (!attributes.ItemPowerUps.TryGetValue(weapon, out var itemPowerUps))
        {
            return null;
        }

        var itemDurationIncrease = GetItemDurationIncrease(attributes, Stats.WeaponAndArmorDurationIncrease);
        var wear = DetermineWeaponWear(weapon, attributes, configuration);
        var weaponAttributeValue = attributes.GetComposableAttribute(wear.DamageAttribute)?.Elements
            .Where(e => e.AggregateType == AggregateType.AddRaw && itemPowerUps.Contains(e))
            .Sum(e => e.Value) ?? 0;
        var weaponDamage = wear.DamageFactor * weaponAttributeValue;
        if (weaponDamage == 0)
        {
            return null;
        }

        var defenseToDamageRatio = targetDefense * wear.DefenseFactor / weaponDamage;
        if (GetWeaponDurationIncrease(weapon) is { } socketIncrease)
        {
            defenseToDamageRatio -= defenseToDamageRatio * socketIncrease;
        }

        hitsPerOneItemDurability *= wear.HitsFactor;
        return LimitWear(defenseToDamageRatio / (hitsPerOneItemDurability * itemDurationIncrease));
    }

    /// <summary>
    /// Determines how much durability a pet loses on a hit.
    /// </summary>
    /// <param name="pet">The pet.</param>
    /// <param name="attributes">The attributes of the player who owns it.</param>
    /// <param name="damage">The damage of the hit.</param>
    /// <param name="damagePerOnePetDurability">The configured damage per one pet durability.</param>
    /// <param name="configuration">The configuration with the wear of the pets.</param>
    /// <returns>The decrement.</returns>
    internal static double DeterminePetWearDecrement(
        Item pet,
        IAttributeSystem attributes,
        double damage,
        double damagePerOnePetDurability,
        PetDurabilityConfiguration configuration)
    {
        var wear = configuration.Pets.FirstOrDefault(p => p.ItemGroup == pet.Definition?.Group && p.ItemNumber == pet.Definition.Number)
            ?? new PetDurabilityConfiguration.PetWear();
        var divisor = attributes[Stats.ArcheryMaxDmg] > 0 ? wear.ArcherDivisor : wear.Divisor;
        if (pet.IsTrainablePet())
        {
            // The duration increase of trainable pets is added to the divisor.
            divisor += attributes[Stats.TrainablePetDurationIncrease];
        }
        else if (!wear.IgnoresDurationIncrease)
        {
            damagePerOnePetDurability *= GetItemDurationIncrease(attributes, Stats.PetDurationIncrease);
        }
        else
        {
            // Nothing increases the duration of this pet.
        }

        return LimitWear((wear.BaseWear + (damage * wear.DamageFactor / damagePerOnePetDurability)) / divisor);
    }

    private static double GetArmorDefenseFactor(byte? characterClassNumber, DefensiveItemDurabilityConfiguration configuration)
    {
        return configuration.ArmorDefenseFactorsOfClasses.FirstOrDefault(c => c.CharacterClassNumber == characterClassNumber)?.Factor
            ?? configuration.ArmorDefenseFactor;
    }

    private static WeaponWear MagicWeaponWear(AttributeDefinition damageAttribute, WeaponDurabilityConfiguration configuration)
        => new(damageAttribute, configuration.MagicWeaponDefenseFactor, configuration.MagicWeaponDamageFactor, configuration.MagicWeaponHitsFactor);

    /// <summary>
    /// Limits the wear, so that a wrong value of the configuration (e.g. a factor of 0) can neither repair nor break the item.
    /// </summary>
    /// <param name="wear">The calculated wear.</param>
    /// <returns>The limited wear.</returns>
    private static double LimitWear(double wear) => double.IsFinite(wear) ? Math.Max(0, wear) : 0;

    private static float? GetWeaponDurationIncrease(Item weapon)
    {
        if (weapon.ItemOptions.FirstOrDefault(o => o.ItemOption?.PowerUpDefinition?.TargetAttribute == Stats.WeaponDurationIncrease) is { } option
            && option.ItemOption?.LevelDependentOptions.FirstOrDefault(o => o.Level == option.Level)?.PowerUpDefinition is { } powerUp
            && powerUp.Boost?.ConstantValue is { } increase)
        {
            return increase.Value;
        }

        return null;
    }

    /// <summary>
    /// The defense which a defensive item contributes to the durability loss of a hit.
    /// </summary>
    /// <param name="Defense">The defense of the item.</param>
    /// <param name="Factor">The factor by which the character class multiplies the defense; a higher
    /// factor makes the item wear slower.</param>
    internal readonly record struct DefenseItemWear(float Defense, double Factor);

    /// <summary>
    /// How a weapon wears when its owner attacks with it.
    /// </summary>
    /// <param name="DamageAttribute">The attribute which holds the part of the weapon's damage which the
    /// wear is compared to.</param>
    /// <param name="DefenseFactor">The factor by which the target's defense counts for the wear; a higher
    /// factor makes the weapon wear faster.</param>
    /// <param name="DamageFactor">The factor by which the weapon's damage counts against the wear.</param>
    /// <param name="HitsFactor">The factor which adapts the configured hits per one item durability to the
    /// weapon type.</param>
    internal readonly record struct WeaponWear(AttributeDefinition DamageAttribute, double DefenseFactor, double DamageFactor, double HitsFactor);
}
