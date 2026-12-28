// <copyright file="PlayerCombatWearTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.PlugIns;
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

        var wear = ItemWear.DetermineWeaponWear(staff, player.Attributes!, new WeaponDurabilityConfiguration());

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

        var wear = ItemWear.DetermineWeaponWear(book, player.Attributes!, new WeaponDurabilityConfiguration());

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

        var wear = ItemWear.DetermineWeaponWear(sword, player.Attributes!, new WeaponDurabilityConfiguration());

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

        var wear = ItemWear.DetermineWeaponWear(bow, player.Attributes, new WeaponDurabilityConfiguration());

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

        var wear = ItemWear.DetermineWeaponWear(rightHand, player.Attributes, new WeaponDurabilityConfiguration());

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

        var wear = ItemWear.DetermineDefenseItemWear(shield, player.Attributes!, null, new DefensiveItemDurabilityConfiguration());

        Assert.That(wear, Is.Not.Null);
        Assert.That(wear!.Value.Defense, Is.EqualTo(player.Attributes![Stats.DefenseShield]));
        Assert.That(wear.Value.Factor, Is.EqualTo(5));
    }

    /// <summary>
    /// Tests the wear of each pet with the default configuration.
    /// </summary>
    /// <param name="number">The item number of the pet.</param>
    /// <param name="isArcher">If set to <c>true</c>, the owner is an archer.</param>
    /// <param name="expectedWear">The expected wear of a hit with 100 damage, with 10 damage per durability and a doubled duration.</param>
    [TestCase(0, false, 15.0)] // Guardian Angel
    [TestCase(1, false, 10.0)] // Imp
    [TestCase(2, false, 5.0)] // Horn of Uniria
    [TestCase(3, false, 50.0)] // Horn of Dinorant
    [TestCase(3, true, 50.0)]
    [TestCase(4, false, 21.0 / 1502)] // Dark Horse
    [TestCase(37, false, 11.0 / 200)] // Horn of Fenrir
    [TestCase(37, true, 11.0 / 160)]
    [TestCase(64, false, 15.0)] // Demon
    [TestCase(65, false, 10.0)] // Spirit of Guardian
    [TestCase(67, false, 30.0)] // Pet Rudolf
    [TestCase(80, false, 10.0)] // Pet Panda
    [TestCase(106, false, 10.0)] // Pet Unicorn
    [TestCase(123, false, 10.0)] // Pet Skeleton
    public async Task PetWearAsync(short number, bool isArcher, double expectedWear)
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        AddAttributes(player, isArcher);

        var wear = ItemWear.DeterminePetWearDecrement(CreatePet(number), player.Attributes!, 100, 10, new PetDurabilityConfiguration());

        Assert.That(wear, Is.EqualTo(expectedWear).Within(0.000001));
    }

    /// <summary>
    /// Tests that the armor of some character classes wears differently.
    /// </summary>
    /// <param name="characterClassNumber">The number of the character class.</param>
    /// <param name="expectedFactor">The expected factor.</param>
    [TestCase((byte)0, 3)] // Dark Wizard
    [TestCase((byte)4, 3)] // Dark Knight
    [TestCase((byte)8, 2)] // Fairy Elf
    [TestCase((byte)10, 2)] // Muse Elf
    [TestCase((byte)11, 2)] // High Elf
    [TestCase((byte)12, 7)] // Magic Gladiator
    [TestCase((byte)13, 7)] // Duel Master
    [TestCase((byte)16, 6)] // Dark Lord
    [TestCase((byte)17, 6)] // Lord Emperor
    [TestCase((byte)20, 3)] // Summoner
    [TestCase((byte)24, 3)] // Rage Fighter
    public async Task ArmorWearDependsOnTheCharacterClassAsync(byte characterClassNumber, double expectedFactor)
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var armor = new BasicModel.Item { Definition = new BasicModel.ItemDefinition { Group = 8 } };
        var powerUp = new PowerUpWrapper(new SimpleElement(50, AggregateType.AddRaw), Stats.DefenseBase, player.Attributes!);
        player.Attributes!.ItemPowerUps.Add(armor, [powerUp]);

        var wear = ItemWear.DetermineDefenseItemWear(armor, player.Attributes, characterClassNumber, new DefensiveItemDurabilityConfiguration());

        Assert.That(wear?.Defense, Is.EqualTo(50));
        Assert.That(wear?.Factor, Is.EqualTo(expectedFactor));
    }

    /// <summary>
    /// Tests that a pet uses the values of its configuration, and that wrong values never repair or break it.
    /// </summary>
    /// <param name="damageFactor">The configured damage factor.</param>
    /// <param name="divisor">The configured divisor.</param>
    /// <param name="expectedWear">The expected wear.</param>
    [TestCase(4, 2, 20)]
    [TestCase(4, 0, 0)]
    [TestCase(0, 0, 0)]
    [TestCase(-4, 1, 0)]
    public async Task ConfiguredPetWearAsync(double damageFactor, double divisor, double expectedWear)
    {
        await using var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var configuration = new PetDurabilityConfiguration { Pets = [new() { ItemNumber = 1, DamageFactor = damageFactor, Divisor = divisor }] };

        var wear = ItemWear.DeterminePetWearDecrement(CreatePet(1), player.Attributes!, 100, 10, configuration);

        Assert.That(wear, Is.EqualTo(expectedWear));
    }

    /// <summary>
    /// Tests that edited lists of the configurations are still the same after they were saved and loaded, i.e. that the default entries don't come back.
    /// </summary>
    [Test]
    public void SavedListsReplaceTheDefaults()
    {
        var pets = SaveAndLoad(new PetDurabilityConfiguration { Pets = [new() { ItemNumber = 1, DamageFactor = 4 }] });
        var armor = SaveAndLoad(new DefensiveItemDurabilityConfiguration { ArmorDefenseFactorsOfClasses = [] });

        Assert.That(pets?.Pets.Select(p => (p.ItemNumber, p.DamageFactor)), Is.EqualTo(new[] { ((short)1, 4.0) }));
        Assert.That(armor?.ArmorDefenseFactorsOfClasses, Is.Empty);
    }

    private static T? SaveAndLoad<T>(T configuration)
        where T : class
    {
        var plugInConfiguration = new PlugInConfiguration();
        plugInConfiguration.SetConfiguration(configuration, null);
        return plugInConfiguration.GetConfiguration<T>(null);
    }

    private static void AddAttributes(Player player, bool isArcher)
    {
        player.Attributes!.AddElement(new SimpleElement(2, AggregateType.AddRaw), Stats.PetDurationIncrease);
        player.Attributes.AddElement(new SimpleElement(2, AggregateType.AddRaw), Stats.TrainablePetDurationIncrease);
        player.Attributes.AddElement(new SimpleElement(isArcher ? 1 : 0, AggregateType.AddRaw), Stats.ArcheryMaxDmg);
    }

    private static BasicModel.Item CreatePet(short number)
    {
        var definition = new BasicModel.ItemDefinition { Group = 13, Number = number, PetExperienceFormula = number == 4 ? "level" : null };
        return new BasicModel.Item { Definition = definition };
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
