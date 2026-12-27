// <copyright file="WeaponBonusTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests which damage bonuses of the master skills apply to which equipped weapons in season 6, and that the
/// <see cref="MoveWeaponBonusesPlugInSeasonSix"/> brings existing databases to the same state.
/// </summary>
[TestFixture]
internal class WeaponBonusTest
{
    private const int SwordBonus = 44;
    private const int MaceBonus = 53;

    private static readonly AttributeDefinition[] NewAttributes = [Stats.OneHandedSwordCount, Stats.WeaponTypeBonusDamage, Stats.PhysicalDamageBonusBeforeBuffs];

    /// <summary>
    /// The bonuses of the weapon types. All values are different, so that a mix-up is found.
    /// </summary>
    private static readonly (AttributeDefinition Attribute, int Value)[] AllBonuses =
    [
        (Stats.OneHandedSwordBonusDamage, SwordBonus),
        (Stats.MaceBonusDamage, MaceBonus),
        (Stats.SpearBonusDamage, 61),
        (Stats.GloveWeaponBonusDamage, 62),
        (Stats.ScepterStrBonusDamage, 63),
        (Stats.BowStrBonusDamage, 71),
        (Stats.CrossBowStrBonusDamage, 72),
        (Stats.TwoHandedSwordStrBonusDamage, 73),
        (Stats.TwoHandedSwordMasteryBonusDamage, 81),
        (Stats.TwoHandedStaffMasteryBonusDamage, 82),
        (Stats.CrossBowMasteryBonusDamage, 83),
        (Stats.StickMasteryBonusDamage, 84),
        (Stats.ScepterMasteryBonusDamage, 85),
    ];

    private InMemoryPersistenceContextProvider _contextProvider = null!;

    private IContext _context = null!;

    private GameConfiguration _configuration = null!;

    /// <summary>
    /// Creates the data of season 6.
    /// </summary>
    [OneTimeSetUp]
    public async Task SetupAsync()
    {
        this._contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(this._contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        this._context = this._contextProvider.CreateNewContext();
        this._configuration = (await this._context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
    }

    /// <summary>
    /// Disposes the context.
    /// </summary>
    [OneTimeTearDown]
    public void TearDown() => this._context.Dispose();

    /// <summary>
    /// Tests the bonus of one-handed swords and maces, which is averaged with a double wield.
    /// </summary>
    /// <param name="left">The type of the left weapon.</param>
    /// <param name="right">The type of the right weapon.</param>
    /// <param name="swordBonus">The bonus of one-handed swords.</param>
    /// <param name="maceBonus">The bonus of maces.</param>
    /// <param name="expected">The expected bonus.</param>
    [TestCase("Sword", null, SwordBonus, MaceBonus, 44)]
    [TestCase("Mace", null, SwordBonus, MaceBonus, 53)]
    [TestCase("Axe", null, SwordBonus, MaceBonus, 0)]
    [TestCase(null, null, SwordBonus, MaceBonus, 0)]
    [TestCase("Sword", "Sword", SwordBonus, MaceBonus, 44)]
    [TestCase("Mace", "Mace", SwordBonus, MaceBonus, 53)]
    [TestCase("Sword", "Mace", SwordBonus, MaceBonus, 48)]
    [TestCase("Mace", "Sword", SwordBonus, MaceBonus, 48)]
    [TestCase("Sword", "Mace", SwordBonus, 0, 22)]
    [TestCase("Sword", "Mace", 0, MaceBonus, 26)]
    [TestCase("Sword", "Axe", SwordBonus, MaceBonus, 22)]
    [TestCase("Mace", "Axe", SwordBonus, MaceBonus, 26)]
    [TestCase("Axe", "Axe", SwordBonus, MaceBonus, 0)]
    public void DoubleWield(string? left, string? right, int swordBonus, int maceBonus, int expected)
    {
        var attributes = this.CreateAttributes(CharacterClassNumber.BladeMaster, left, right, [(Stats.OneHandedSwordBonusDamage, swordBonus), (Stats.MaceBonusDamage, maceBonus)]);

        Assert.That((int)attributes[Stats.MasterSkillPhysBonusDmg], Is.EqualTo(expected));
    }

    /// <summary>
    /// Tests that only the bonuses of the equipped weapon type apply, at the right stage of the damage calculation.
    /// </summary>
    /// <param name="characterClass">The character class.</param>
    /// <param name="left">The type of the left weapon.</param>
    /// <param name="right">The type of the right weapon.</param>
    /// <param name="beforeBuffs">The expected bonus before buffs are applied.</param>
    /// <param name="late">The expected bonus after buffs are applied.</param>
    /// <param name="pvp">The expected bonus against other players.</param>
    [TestCase(CharacterClassNumber.BladeMaster, "Spear", null, 0, 61, 0)]
    [TestCase(CharacterClassNumber.BladeMaster, "TwoHandedSword", null, 73, 0, 81)]
    [TestCase(CharacterClassNumber.DuelMaster, "Sword", "Sword", 0, 44, 0)]
    [TestCase(CharacterClassNumber.DuelMaster, "Staff", "Sword", 0, 0, 0)]
    [TestCase(CharacterClassNumber.DuelMaster, "TwoHandedSword", null, 73, 0, 81)]
    [TestCase(CharacterClassNumber.DuelMaster, "TwoHandedStaff", null, 0, 0, 82)]
    [TestCase(CharacterClassNumber.GrandMaster, "TwoHandedStaff", null, 0, 0, 82)]
    [TestCase(CharacterClassNumber.HighElf, "Bow", null, 71, 0, 0)]
    [TestCase(CharacterClassNumber.HighElf, "Crossbow", null, 72, 0, 83)]
    [TestCase(CharacterClassNumber.DimensionMaster, "Stick", null, 0, 0, 84)]
    [TestCase(CharacterClassNumber.LordEmperor, "Scepter", null, 0, 63, 85)]
    [TestCase(CharacterClassNumber.FistMaster, "Glove", null, 0, 62, 0)]
    [TestCase(CharacterClassNumber.FistMaster, "Glove", "Glove", 0, 62, 0)]
    public void WeaponTypes(CharacterClassNumber characterClass, string left, string? right, int beforeBuffs, int late, int pvp)
    {
        var attributes = this.CreateAttributes(characterClass, left, right, AllBonuses);

        Assert.Multiple(() =>
        {
            Assert.That((int)attributes[Stats.PhysicalDamageBonusBeforeBuffs], Is.EqualTo(beforeBuffs));
            Assert.That((int)attributes[Stats.MasterSkillPhysBonusDmg], Is.EqualTo(late));
            Assert.That((int)attributes[Stats.FinalDamageIncreasePvp], Is.EqualTo(pvp));
        });
    }

    /// <summary>
    /// Tests that each class which can learn a master skill with a weapon bonus has a relationship which applies it.
    /// </summary>
    [Test]
    public void AllLearnableBonusesAreApplied()
    {
        var bonuses = AllBonuses.Select(b => b.Attribute).ToHashSet();
        var skills = this._configuration.Skills.Where(s => s.MasterDefinition?.TargetAttribute is { } target && bonuses.Contains(target)).ToList();

        Assert.That(skills.Select(s => s.MasterDefinition!.TargetAttribute).Distinct().Count(), Is.EqualTo(AllBonuses.Length));
        foreach (var skill in skills)
        {
            foreach (var characterClass in skill.QualifiedCharacters)
            {
                Assert.That(characterClass.AttributeCombinations.Any(r => r.InputAttribute == skill.MasterDefinition!.TargetAttribute), Is.True, $"{skill.Name}, {characterClass.Name}");
            }
        }
    }

    /// <summary>
    /// Tests that the update restores the state of a new database, and changes nothing when it runs again.
    /// </summary>
    [Test]
    public async Task UpdatedEqualsNewAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        var expected = Describe(configuration);
        var bonuses = AllBonuses.Select(b => b.Attribute).ToHashSet();
        foreach (var characterClass in configuration.CharacterClasses)
        {
            foreach (var relationship in characterClass.AttributeCombinations.Where(r => bonuses.Contains(r.InputAttribute!) || NewAttributes.Contains(r.InputAttribute!) || NewAttributes.Contains(r.TargetAttribute!)).ToList())
            {
                characterClass.AttributeCombinations.Remove(relationship);
            }

            foreach (var value in characterClass.BaseAttributeValues.Where(v => NewAttributes.Contains(v.Definition!)).ToList())
            {
                characterClass.BaseAttributeValues.Remove(value);
            }
        }

        foreach (var item in configuration.Items)
        {
            foreach (var powerUp in item.BasePowerUpAttributes.Where(p => NewAttributes.Contains(p.TargetAttribute!)).ToList())
            {
                item.BasePowerUpAttributes.Remove(powerUp);
            }
        }

        foreach (var attribute in NewAttributes)
        {
            configuration.Attributes.Remove(attribute.GetPersistent(configuration));
        }

        Assert.That(Describe(configuration), Is.Not.EqualTo(expected));

        var update = new MoveWeaponBonusesPlugInSeasonSix();
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(expected));

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(expected));
    }

    private static List<string> Describe(GameConfiguration configuration)
    {
        var classes = configuration.CharacterClasses.SelectMany(c => c.AttributeCombinations.Select(r => $"{c.Number}: {r} {r.AggregateType}")
            .Concat(c.BaseAttributeValues.Select(v => $"{c.Number}: {v.Definition} {v.Value} {v.AggregateType}")));
        var items = configuration.Items.SelectMany(i => i.BasePowerUpAttributes.Select(p => $"{i.Group}/{i.Number}: {p.TargetAttribute} {p.BaseValue} {p.AggregateType}"));
        return classes.Concat(items).Concat(configuration.Attributes.Select(a => a.Id.ToString())).Order(StringComparer.Ordinal).ToList();
    }

    private ItemAwareAttributeSystem CreateAttributes(CharacterClassNumber number, string? left, string? right, IEnumerable<(AttributeDefinition Attribute, int Value)> bonuses)
    {
        var characterClass = this._configuration.CharacterClasses.Single(c => c.Number == (byte)number);
        var character = this._context.CreateNew<Character>();
        character.CharacterClass = characterClass;
        var attributes = new ItemAwareAttributeSystem(this._context.CreateNew<Account>(), character, this._configuration);
        foreach (var (attribute, value) in bonuses)
        {
            attributes.AddElement(new SimpleElement(value, AggregateType.AddRaw), attribute);
        }

        var factory = new ItemPowerUpFactory(new NullLogger<ItemPowerUpFactory>(), this._configuration);
        foreach (var (type, slot) in new[] { (left, InventoryConstants.LeftHandSlot), (right, InventoryConstants.RightHandSlot) })
        {
            if (type is not null)
            {
                var item = this._context.CreateNew<Item>();
                item.Definition = this.GetWeapon(type);
                item.ItemSlot = slot;
                item.Durability = 100;
                attributes.ItemPowerUps.Add(item, factory.GetPowerUps(item, attributes).ToList());
            }
        }

        return attributes;
    }

    private ItemDefinition GetWeapon(string type)
    {
        return type switch
        {
            "Axe" => this._configuration.Items.First(i => i is { Group: 1, Width: 1 }),
            "Sword" => ByAttribute(Stats.IsOneHandedSwordEquipped),
            "Mace" => ByAttribute(Stats.IsMaceEquipped),
            "Spear" => ByAttribute(Stats.IsSpearEquipped),
            "TwoHandedSword" => ByAttribute(Stats.IsTwoHandedSwordEquipped),
            "Staff" => ByAttribute(Stats.IsOneHandedStaffEquipped),
            "TwoHandedStaff" => ByAttribute(Stats.IsTwoHandedStaffEquipped),
            "Bow" => ByAttribute(Stats.IsBowEquipped),
            "Crossbow" => ByAttribute(Stats.IsCrossBowEquipped),
            "Stick" => ByAttribute(Stats.IsStickEquipped),
            "Scepter" => ByAttribute(Stats.IsScepterEquipped),
            "Glove" => ByAttribute(Stats.IsGloveWeaponEquipped),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        ItemDefinition ByAttribute(AttributeDefinition attribute) => this._configuration.Items.First(i => i.BasePowerUpAttributes.Any(p => p.TargetAttribute == attribute));
    }
}
