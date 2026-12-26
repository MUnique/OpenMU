// <copyright file="ItemWear.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// The wear formulas of items: how much durability a weapon, an armor item or a pet loses on a hit.
/// </summary>
/// <remarks>
/// The values come from the original implementation. They are kept together here, so that the
/// plugins which apply them and the tests which check them use the same calculation.
/// </remarks>
internal static class ItemWear
{
    private const int ShieldDefenseFactor = 5;
    private const int PhysicalWeaponDefenseFactor = 2;
    private const double PhysicalWeaponDamageFactor = 1.5;
    private const float PhysicalWeaponHitsFactor = 780f / 564;
    private const double MagicWeaponDamageFactor = 1.33;
    private const float MagicWeaponHitsFactor = 1056f / 564;
    private const int ArcherArmorWearFactor = 2;
    private const int DarkLordArmorWearFactor = 6;
    private const int MagicGladiatorArmorWearFactor = 7;
    private const int DefaultArmorWearFactor = 3;
    private const int DarkHorseHits = 1500;
    private const int FenrirArcherHits = 160;
    private const int FenrirHits = 200;
    private const double AngelOrRudolfDamageFactor = 3;
    private const double ImpOrDarkHorseOrFenrirDamageFactor = 2;
    private const double DinorantDamageFactor = 10;
    private const double DemonDamageFactor = 1.5;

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
    /// <returns>The relevant defense, or <c>null</c> when the item takes no wear from a hit.</returns>
    internal static DefenseItemWear? DetermineDefenseItemWear(Item item, ItemAwareAttributeSystem attributes)
    {
        if (item.IsShield())
        {
            // A shield absorbs the damage with its own attribute, and it wears slower than its value
            // suggests: the original implementation multiplies its defense by 5.
            return new DefenseItemWear(attributes[Stats.DefenseShield], ShieldDefenseFactor);
        }

        if (!attributes.ItemPowerUps.TryGetValue(item, out var itemPowerUps))
        {
            return null;
        }

        var defense = attributes.GetComposableAttribute(Stats.DefenseBase)?.Elements
            .Where(e => e.AggregateType == AggregateType.AddRaw && itemPowerUps.Contains(e))
            .Sum(e => e.Value) ?? 0;

        return defense > 0
            ? new DefenseItemWear(defense, GetArmorWearFactor(attributes))
            : null;
    }

    /// <summary>
    /// Determines how much durability a defensive item loses on a hit.
    /// </summary>
    /// <param name="item">The defensive item.</param>
    /// <param name="attributes">The attributes of the player who wears it.</param>
    /// <param name="damage">The damage of the hit.</param>
    /// <param name="damagePerOneItemDurability">The configured damage per one item durability.</param>
    /// <returns>The decrement, or <c>null</c> when the item takes no wear from the hit.</returns>
    internal static double? DetermineDefenseItemWearDecrement(
        Item item,
        ItemAwareAttributeSystem attributes,
        float damage,
        double damagePerOneItemDurability)
    {
        if (DetermineDefenseItemWear(item, attributes) is not { } wear)
        {
            return null;
        }

        var itemDurationIncrease = GetItemDurationIncrease(attributes, Stats.WeaponAndArmorDurationIncrease);
        var damageToDefenseRatio = damage / (wear.Defense * wear.Factor);
        return damageToDefenseRatio / (damagePerOneItemDurability * itemDurationIncrease);
    }

    /// <summary>
    /// Determines how a weapon wears when its owner attacks with it.
    /// </summary>
    /// <param name="weapon">The weapon which was used.</param>
    /// <param name="attributes">The attributes of the player who used it.</param>
    /// <returns>How the weapon's damage and the target's defense count for the wear.</returns>
    internal static WeaponWear DetermineWeaponWear(Item weapon, ItemAwareAttributeSystem attributes)
    {
        if (weapon.IsWizardryWeapon(out _) && !weapon.CanHaveSkill())
        {
            return MagicWeaponWear(Stats.StaffRise);
        }

        if (weapon.IsBook(out _))
        {
            return MagicWeaponWear(Stats.BookRise);
        }

        // The right weapon of a double wielder is compared with its own damage contribution, because
        // the left weapon has its own wear.
        var damageAttribute = attributes[Stats.HasDoubleWield] > 0 && weapon.ItemSlot == InventoryConstants.RightHandSlot
            ? Stats.MinPhysBaseDmgByRightWeapon
            : Stats.MinimumPhysBaseDmgByWeapon;

        // A physical weapon's wear counts the target's defense twice, and bows and crossbows survive
        // more hits per point of durability: 780 instead of the configured 564 (original values).
        var hitsFactor = attributes[Stats.ArcheryAttackMode] > 0 ? PhysicalWeaponHitsFactor : 1;
        return new WeaponWear(damageAttribute, PhysicalWeaponDefenseFactor, PhysicalWeaponDamageFactor, hitsFactor);
    }

    /// <summary>
    /// Determines how much durability a weapon loses when its owner hits a target with it.
    /// </summary>
    /// <param name="weapon">The weapon which was used.</param>
    /// <param name="attributes">The attributes of the player who used it.</param>
    /// <param name="targetDefense">The defense of the target.</param>
    /// <param name="hitsPerOneItemDurability">The configured hits per one item durability.</param>
    /// <returns>The decrement, or <c>null</c> when the weapon takes no wear from the hit.</returns>
    internal static double? DetermineWeaponWearDecrement(
        Item weapon,
        ItemAwareAttributeSystem attributes,
        float targetDefense,
        double hitsPerOneItemDurability)
    {
        if (!attributes.ItemPowerUps.TryGetValue(weapon, out var itemPowerUps))
        {
            return null;
        }

        var itemDurationIncrease = GetItemDurationIncrease(attributes, Stats.WeaponAndArmorDurationIncrease);
        var wear = DetermineWeaponWear(weapon, attributes);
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
        return defenseToDamageRatio / (hitsPerOneItemDurability * itemDurationIncrease);
    }

    /// <summary>
    /// Determines how much durability a pet loses on a hit.
    /// </summary>
    /// <param name="identifier">The identifier of the pet.</param>
    /// <param name="attributes">The attributes of the player who owns it.</param>
    /// <param name="damage">The damage of the hit.</param>
    /// <param name="damagePerOnePetDurability">The configured damage per one pet durability.</param>
    /// <returns>The decrement.</returns>
    internal static double DeterminePetWearDecrement(
        ItemIdentifier identifier,
        IAttributeSystem attributes,
        double damage,
        double damagePerOnePetDurability)
    {
        var itemDurationIncrease = GetPetDurationIncrease(identifier, attributes);
        var damageFactor = GetPetDamageFactor(identifier);

        if (identifier == ItemConstants.DarkHorse)
        {
            // A dark horse wears continuously while it's used, so its base wear is spread over a much
            // longer distance: the original implementation used 1500 hits.
            return (1 + (damage * damageFactor / damagePerOnePetDurability)) / (DarkHorseHits + itemDurationIncrease);
        }

        if (identifier == ItemConstants.Fenrir)
        {
            // A fenrir is only worn by hits and wears slower for archers: the original implementation
            // divided by 200, or 160 for a character in archery attack mode.
            var decrement = 1 + (damage * damageFactor / (damagePerOnePetDurability * itemDurationIncrease));
            return decrement / (attributes[Stats.ArcheryMaxDmg] > 0 ? FenrirArcherHits : FenrirHits);
        }

        return damage * damageFactor / (damagePerOnePetDurability * itemDurationIncrease);
    }

    /// <summary>
    /// Determines how strongly the defense of an armor item counts against the wear of a hit.
    /// </summary>
    /// <param name="attributes">The attributes of the player who wears the item.</param>
    /// <returns>The factor of the character class; a higher factor makes the item wear slower.</returns>
    /// <remarks>
    /// The values are taken from the original implementation: archers wear their armor with factor 2,
    /// dark lords 6, magic gladiators 7 and every other class 3.
    /// </remarks>
    private static int GetArmorWearFactor(IAttributeSystem attributes)
    {
        if (attributes[Stats.ArcheryMinDmg] > 0)
        {
            return ArcherArmorWearFactor;
        }

        if (attributes[Stats.TotalLeadership] > 0)
        {
            return DarkLordArmorWearFactor;
        }

        if (attributes[Stats.SkillMultiplier] > 1 && attributes[Stats.WizardryAttackDamageIncrease] > 0)
        {
            return MagicGladiatorArmorWearFactor;
        }

        return DefaultArmorWearFactor;
    }

    /// <summary>
    /// Determines how a magic weapon wears.
    /// </summary>
    /// <param name="damageAttribute">The attribute which holds the damage of the magic weapon.</param>
    /// <returns>How the weapon's damage and the target's defense count for the wear.</returns>
    /// <remarks>
    /// The values are those of the original implementation: the weapon's rise value counts 1.33 times,
    /// the weapon survives 1056 hits per point of durability instead of the configured 564, and the
    /// target's defense counts only once.
    /// </remarks>
    private static WeaponWear MagicWeaponWear(AttributeDefinition damageAttribute)
        => new(damageAttribute, DefenseFactor: 1, MagicWeaponDamageFactor, MagicWeaponHitsFactor);

    private static float GetPetDurationIncrease(ItemIdentifier identifier, IAttributeSystem attributes)
    {
        if (identifier == ItemConstants.DarkHorse)
        {
            return attributes[Stats.TrainablePetDurationIncrease];
        }

        if (identifier.Number >= ItemConstants.Demon.Number)
        {
            // Excludes cash shop pets: demon, spirit of guardian, rudolf, panda, unicorn, skeleton
            return 1;
        }

        return GetItemDurationIncrease(attributes, Stats.PetDurationIncrease);
    }

    private static double GetPetDamageFactor(ItemIdentifier identifier)
    {
        // The damage factor of a pet is how strongly a hit wears it. The values are those of the original
        // implementation: an angel or rudolf wear three times as fast as an imp, dark horse or fenrir, a
        // dinorant ten times, a demon one and a half times.
        return identifier switch
        {
            var item when item == ItemConstants.Angel
                       || item == ItemConstants.Rudolf => AngelOrRudolfDamageFactor,
            var item when item == ItemConstants.Imp
                       || item == ItemConstants.DarkHorse
                       || item == ItemConstants.Fenrir => ImpOrDarkHorseOrFenrirDamageFactor,
            var item when item == ItemConstants.Dinorant => DinorantDamageFactor,
            var item when item == ItemConstants.Demon => DemonDamageFactor,
            _ => 1,
        };
    }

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
    internal readonly record struct DefenseItemWear(float Defense, int Factor);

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
    internal readonly record struct WeaponWear(AttributeDefinition DamageAttribute, int DefenseFactor, double DamageFactor, float HitsFactor);
}
