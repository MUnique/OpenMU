// <copyright file="PlayerCombatWearTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests how <see cref="PlayerCombat"/> decides that an item wears when its owner attacks or is hit.
/// The formulas are pure calculations, so they can be checked without a hit.
/// </summary>
[TestFixture]
public class PlayerCombatWearTests
{
    /// <summary>
    /// A staff which can't hold a skill is a magic weapon: its rise value counts 1.33 times, it survives
    /// more hits than a regular weapon and the target's defense counts only once.
    /// </summary>
    [Test]
    public async Task StaffWearsLikeAMagicWeaponAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var staff = CreateWeapon(Stats.StaffRise);

        var wear = ItemWear.DetermineWeaponWear(staff, player.Attributes!);

        Assert.That(wear.DamageAttribute, Is.EqualTo(Stats.StaffRise));
        Assert.That(wear.DefenseFactor, Is.EqualTo(1));
        Assert.That(wear.DamageFactor, Is.EqualTo(1.33));
        Assert.That(wear.HitsFactor, Is.EqualTo(1056f / 564).Within(0.0001f));
    }

    /// <summary>
    /// A book is a magic weapon which uses its book rise value.
    /// </summary>
    [Test]
    public async Task BookWearsWithItsBookRiseAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var book = CreateWeapon(Stats.BookRise);

        var wear = ItemWear.DetermineWeaponWear(book, player.Attributes!);

        Assert.That(wear.DamageAttribute, Is.EqualTo(Stats.BookRise));
        Assert.That(wear.DefenseFactor, Is.EqualTo(1));
        Assert.That(wear.DamageFactor, Is.EqualTo(1.33));
    }

    /// <summary>
    /// A physical weapon counts the target's defense twice, and its damage 1.5 times.
    /// </summary>
    [Test]
    public async Task PhysicalWeaponWearsWithItsOwnDamageAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var sword = CreateWeapon();

        var wear = ItemWear.DetermineWeaponWear(sword, player.Attributes!);

        Assert.That(wear.DamageAttribute, Is.EqualTo(Stats.MinimumPhysBaseDmgByWeapon));
        Assert.That(wear.DefenseFactor, Is.EqualTo(2));
        Assert.That(wear.DamageFactor, Is.EqualTo(1.5));
        Assert.That(wear.HitsFactor, Is.EqualTo(1));
    }

    /// <summary>
    /// A bow survives more hits per point of durability than a melee weapon.
    /// </summary>
    [Test]
    public async Task BowWearsSlowerThanAMeleeWeaponAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.ArcheryAttackMode);
        var bow = CreateWeapon();

        var wear = ItemWear.DetermineWeaponWear(bow, player.Attributes);

        Assert.That(wear.HitsFactor, Is.EqualTo(780f / 564).Within(0.0001f));
    }

    /// <summary>
    /// The weapon in the right hand of a double wielder is compared with its own damage contribution,
    /// because the left weapon has its own wear.
    /// </summary>
    [Test]
    public async Task RightHandOfADoubleWielderUsesItsOwnDamageAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.HasDoubleWield);
        var rightHand = CreateWeapon();
        rightHand.ItemSlot = InventoryConstants.RightHandSlot;

        var wear = ItemWear.DetermineWeaponWear(rightHand, player.Attributes);

        Assert.That(wear.DamageAttribute, Is.EqualTo(Stats.MinPhysBaseDmgByRightWeapon));
    }

    /// <summary>
    /// A shield wears by its own defense attribute, which counts only a fifth, so it wears slower than an
    /// armor piece of the same defense.
    /// </summary>
    [Test]
    public async Task ShieldWearsByItsOwnDefenseAsync()
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var shield = new BasicModel.Item { Definition = new BasicModel.ItemDefinition { Group = 6 }, ItemSlot = InventoryConstants.LeftHandSlot };
        shield.Definition.BasePowerUpAttributes.Add(new BasicModel.ItemBasePowerUpDefinition { TargetAttribute = Stats.IsShieldEquipped, BaseValue = 1 });

        var wear = ItemWear.DetermineDefenseItemWear(shield, player.Attributes!);

        Assert.That(wear, Is.Not.Null);
        Assert.That(wear!.Value.Defense, Is.EqualTo(player.Attributes![Stats.DefenseShield]));
        Assert.That(wear.Value.Factor, Is.EqualTo(5));
    }

    private static BasicModel.Item CreateWeapon(AttributeDefinition? riseAttribute = null)
    {
        var definition = new BasicModel.ItemDefinition
        {
            Group = 0,
            Number = 1,

            // A staff which can hold a skill would count as a physical weapon, so the magic weapon cases
            // leave the slot empty.
            ItemSlot = riseAttribute is null ? new ItemSlotType() : null,
        };
        if (riseAttribute is not null)
        {
            definition.BasePowerUpAttributes.Add(new BasicModel.ItemBasePowerUpDefinition { TargetAttribute = riseAttribute, BaseValue = 50 });
        }

        return new BasicModel.Item { Definition = definition, ItemSlot = InventoryConstants.RightHandSlot };
    }
}
