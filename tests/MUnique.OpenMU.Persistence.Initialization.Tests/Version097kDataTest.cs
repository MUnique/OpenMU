// <copyright file="Version097kDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the data of the initialization of version 0.97k.
/// </summary>
[TestFixture]
internal class Version097kDataTest
{
    private GameConfiguration _gameConfiguration = null!;

    /// <summary>
    /// Initializes a new database of version 0.97k.
    /// </summary>
    [OneTimeSetUp]
    public async Task SetUpAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Version097k.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        this._gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    /// <summary>
    /// Tests that the dark wizard, dark knight and fairy elf can evolve to their second class, which can't get created.
    /// </summary>
    /// <param name="firstClass">The first class.</param>
    /// <param name="secondClass">The second class.</param>
    [TestCase(CharacterClassNumber.DarkWizard, CharacterClassNumber.SoulMaster)]
    [TestCase(CharacterClassNumber.DarkKnight, CharacterClassNumber.BladeKnight)]
    [TestCase(CharacterClassNumber.FairyElf, CharacterClassNumber.MuseElf)]
    public void FirstClassEvolvesToSecondClass(CharacterClassNumber firstClass, CharacterClassNumber secondClass)
    {
        var first = this.GetClass(firstClass);
        var second = this.GetClass(secondClass);
        Assert.That(first.NextGenerationClass, Is.SameAs(second));
        Assert.That(first.CanGetCreated, Is.True);
        Assert.That(second.CanGetCreated, Is.False);
        Assert.That(second.NextGenerationClass, Is.Null);
        Assert.That(second.HomeMap, Is.SameAs(first.HomeMap));
    }

    /// <summary>
    /// Tests that the second classes can use every item and skill which their first classes can use.
    /// </summary>
    /// <param name="firstClass">The first class.</param>
    /// <param name="secondClass">The second class.</param>
    [TestCase(CharacterClassNumber.DarkWizard, CharacterClassNumber.SoulMaster)]
    [TestCase(CharacterClassNumber.DarkKnight, CharacterClassNumber.BladeKnight)]
    [TestCase(CharacterClassNumber.FairyElf, CharacterClassNumber.MuseElf)]
    public void SecondClassIsQualifiedLikeFirstClass(CharacterClassNumber firstClass, CharacterClassNumber secondClass)
    {
        var first = this.GetClass(firstClass);
        var second = this.GetClass(secondClass);
        var itemsWithoutSecondClass = this._gameConfiguration.Items
            .Where(item => item.QualifiedCharacters.Contains(first) && !item.QualifiedCharacters.Contains(second))
            .Select(item => item.Name.ValueInNeutralLanguage);
        var skillsWithoutSecondClass = this._gameConfiguration.Skills
            .Where(skill => skill.QualifiedCharacters.Contains(first) && !skill.QualifiedCharacters.Contains(second))
            .Select(skill => skill.Name.ValueInNeutralLanguage);

        Assert.That(itemsWithoutSecondClass, Is.Empty);
        Assert.That(skillsWithoutSecondClass, Is.Empty);
    }

    /// <summary>
    /// Tests that each second wing is usable by its second class and can be crafted with the Loch's Feather.
    /// </summary>
    /// <param name="wingNumber">The item number of the wing.</param>
    /// <param name="characterClass">The qualified character class.</param>
    [TestCase(3, CharacterClassNumber.MuseElf)]
    [TestCase(4, CharacterClassNumber.SoulMaster)]
    [TestCase(5, CharacterClassNumber.BladeKnight)]
    [TestCase(6, CharacterClassNumber.MagicGladiator)]
    public void SecondWingsCanBeCrafted(short wingNumber, CharacterClassNumber characterClass)
    {
        var wing = this._gameConfiguration.Items.Single(item => item.Group == 12 && item.Number == wingNumber);
        Assert.That(wing.QualifiedCharacters, Is.EquivalentTo(new[] { this.GetClass(characterClass) }));

        var crafting = this._gameConfiguration.Monsters.SelectMany(m => m.ItemCraftings).Single(c => c.Number == 7);
        var settings = crafting.SimpleCraftingSettings!;
        Assert.That(settings.ResultItems.Select(r => r.ItemDefinition), Does.Contain(wing));
        Assert.That(settings.RequiredItems.SelectMany(r => r.PossibleItems), Does.Contain(this._gameConfiguration.Items.Single(item => item.Group == 13 && item.Number == 14)));
    }

    /// <summary>
    /// Tests that the six levels of Blood Castle are defined with their maps, entrances and the Messenger of Archangel in Devias.
    /// </summary>
    [Test]
    public void BloodCastleIsDefined()
    {
        var bloodCastles = this._gameConfiguration.MiniGameDefinitions.Where(m => m.Type == MiniGameType.BloodCastle).OrderBy(m => m.GameLevel).ToList();

        Assert.That(bloodCastles.Select(m => (int)m.GameLevel), Is.EqualTo(Enumerable.Range(1, 6)));
        Assert.That(bloodCastles.Select(m => (int)m.Entrance!.Map!.Number), Is.EqualTo(Enumerable.Range(11, 6)));
        Assert.That(bloodCastles.Select(m => m.TicketItem), Has.All.Matches<ItemDefinition>(item => item is { Group: 13, Number: 18 }));
        Assert.That(bloodCastles.Last().MaximumCharacterLevel, Is.EqualTo(this._gameConfiguration.MaximumLevel));

        var devias = this._gameConfiguration.Maps.Single(m => m.Number == 2);
        Assert.That(devias.MonsterSpawns.Any(spawn => spawn.MonsterDefinition?.Number == 233), Is.True);
        Assert.That(this._gameConfiguration.Monsters.SelectMany(m => m.ItemCraftings).Any(c => c.Number == 8), Is.True);
    }

    /// <summary>
    /// Tests that Sevina the Priestess offers the quests for the evolution to the second class.
    /// </summary>
    /// <param name="characterClass">The first character class.</param>
    [TestCase(CharacterClassNumber.DarkWizard)]
    [TestCase(CharacterClassNumber.DarkKnight)]
    [TestCase(CharacterClassNumber.FairyElf)]
    public void SevinaOffersEvolutionQuests(CharacterClassNumber characterClass)
    {
        var sevina = this._gameConfiguration.Monsters.Single(m => m.Number == 235);
        var quests = sevina.Quests.Where(q => q.QualifiedCharacter == this.GetClass(characterClass)).OrderBy(q => q.Number).ToList();

        Assert.That(quests.Select(q => (int)q.Number), Is.EqualTo(new[] { 0, 1 }));
        Assert.That(quests.Last().Rewards.Select(r => r.RewardType), Does.Contain(QuestRewardType.CharacterEvolutionFirstToSecond));
        Assert.That(quests.SelectMany(q => q.RequiredItems).Select(r => r.Item), Has.All.Not.Null);
    }

    /// <summary>
    /// Tests that the items which the client of 0.97k supports in addition to 0.95d exist.
    /// </summary>
    /// <param name="group">The item group.</param>
    /// <param name="number">The item number.</param>
    [TestCase(0, 19)] // Divine Sword of Archangel
    [TestCase(0, 20)] // Knight Blade
    [TestCase(0, 31)] // Rune Blade
    [TestCase(2, 7)] // Elemental Mace
    [TestCase(3, 10)] // Dragon Spear
    [TestCase(4, 18)] // Divine Crossbow of Archangel
    [TestCase(5, 10)] // Divine Staff of Archangel
    [TestCase(6, 15)] // Grand Soul Shield
    [TestCase(6, 16)] // Elemental Shield
    [TestCase(7, 21)] // Great Dragon Helm
    [TestCase(8, 21)] // Great Dragon Armor
    [TestCase(9, 21)] // Great Dragon Pants
    [TestCase(10, 21)] // Great Dragon Gloves
    [TestCase(11, 21)] // Great Dragon Boots
    [TestCase(12, 12)] // Orb of Rageful Blow
    [TestCase(12, 13)] // Orb of Impale
    [TestCase(12, 14)] // Orb of Greater Fortitude
    [TestCase(12, 16)] // Orb of Fire Slash
    [TestCase(12, 17)] // Orb of Penetration
    [TestCase(12, 18)] // Orb of Ice Arrow
    [TestCase(12, 19)] // Orb of Death Stab
    [TestCase(13, 15)] // Fruits
    [TestCase(15, 14)] // Scroll of Teleport Ally
    [TestCase(15, 15)] // Scroll of Soul Barrier
    public void ItemOfTheClientExists(byte group, short number)
    {
        var item = this._gameConfiguration.Items.SingleOrDefault(i => i.Group == group && i.Number == number);
        Assert.That(item, Is.Not.Null);
        Assert.That(item!.IntroducedIn, Is.Not.EqualTo(GameVersion.Unknown));
    }

    /// <summary>
    /// Tests that the skills which the client of 0.97k supports in addition to 0.95d exist,
    /// and that the orbs and scrolls teach them.
    /// </summary>
    /// <param name="skillNumber">The skill number.</param>
    [TestCase(15)] // Teleport Ally
    [TestCase(16)] // Soul Barrier
    [TestCase(36)] // Summon Soldier
    [TestCase(42)] // Rageful Blow
    [TestCase(43)] // Death Stab
    [TestCase(48)] // Swell Life
    [TestCase(51)] // Ice Arrow
    [TestCase(52)] // Penetration
    [TestCase(55)] // Fire Slash
    [TestCase(56)] // Power Slash
    public void SkillOfTheClientExists(short skillNumber)
    {
        var skill = this._gameConfiguration.Skills.Single(s => s.Number == skillNumber);
        Assert.That(skill.QualifiedCharacters, Is.Not.Empty);
        if (skillNumber != 36)
        {
            Assert.That(this._gameConfiguration.Items.Where(i => i.Skill == skill), Is.Not.Empty, "an item teaches or uses the skill");
        }
    }

    /// <summary>
    /// Tests that the buffs of the new skills have their effects.
    /// </summary>
    /// <param name="skillNumber">The skill number.</param>
    [TestCase(16)] // Soul Barrier
    [TestCase(48)] // Swell Life
    [TestCase(55)] // Fire Slash
    public void SkillHasEffect(short skillNumber)
    {
        var skill = this._gameConfiguration.Skills.Single(s => s.Number == skillNumber);
        Assert.That(skill.MagicEffectDef, Is.Not.Null);
    }

    /// <summary>
    /// Tests that the monsters of the golden invasion and the summoned soldier exist, but not the white wizard of later versions.
    /// </summary>
    [Test]
    public void InvasionAndSummonMonstersExist()
    {
        var monsterNumbers = this._gameConfiguration.Monsters.Select(m => (int)m.Number).ToList();
        Assert.That(monsterNumbers, Is.SupersetOf(new[] { 78, 79, 80, 81, 82, 83, 151 }));
        Assert.That(monsterNumbers, Does.Not.Contain(135));
    }

    /// <summary>
    /// Tests that the Great Dragon set has the same set bonuses as the other sets.
    /// </summary>
    [Test]
    public void GreatDragonSetHasSetBonuses()
    {
        var bronzeArmor = this._gameConfiguration.Items.Single(i => i is { Group: 8, Number: 0 });
        var pieces = this._gameConfiguration.Items.Where(i => i.Group is >= 7 and <= 11 && i.Number == 21).ToList();
        Assert.That(pieces, Has.Count.EqualTo(5));
        Assert.That(pieces.SelectMany(p => p.PossibleItemSetGroups).Distinct().Count(), Is.EqualTo(bronzeArmor.PossibleItemSetGroups.Count));
    }

    /// <summary>
    /// Tests that the second wings are wings for the attribute relationships of the character classes, like the first wings.
    /// </summary>
    /// <param name="wingNumber">The number of the wing.</param>
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    public void SecondWingIsWing(short wingNumber)
    {
        var wing = this._gameConfiguration.Items.Single(item => item.Group == 12 && item.Number == wingNumber);
        Assert.That(wing.BasePowerUpAttributes.Select(p => p.TargetAttribute), Does.Contain(Stats.IsWingEquipped.GetPersistent(this._gameConfiguration)));
    }

    /// <summary>
    /// Tests that the fruit mix gives the four fruits of this version, and not only the first one.
    /// </summary>
    [Test]
    public void FruitMixGivesAllFruits()
    {
        var settings = this._gameConfiguration.Monsters.SelectMany(m => m.ItemCraftings).Single(c => c.Number == 6).SimpleCraftingSettings!;
        var fruit = settings.ResultItems.Single();
        Assert.That(settings.ResultItemLevelTable, Is.Not.Null);
        Assert.That(fruit.RandomMinimumLevel, Is.EqualTo(0));
        Assert.That(fruit.RandomMaximumLevel, Is.EqualTo(3));
        Assert.That(fruit.ItemDefinition!.MaximumItemLevel, Is.EqualTo(3));
    }

    /// <summary>
    /// Tests that the castle gate and the statues of Blood Castle can't get poisoned, frozen or the like.
    /// </summary>
    /// <param name="monsterNumber">The number of the monster.</param>
    [TestCase(131)]
    [TestCase(132)]
    [TestCase(133)]
    [TestCase(134)]
    public void BloodCastleObjectIsResistant(short monsterNumber)
    {
        var monster = this._gameConfiguration.Monsters.Single(m => m.Number == monsterNumber);
        foreach (var resistance in new[] { Stats.IceResistance, Stats.PoisonResistance, Stats.LightningResistance, Stats.FireResistance })
        {
            Assert.That(monster.Attributes.SingleOrDefault(a => a.AttributeDefinition == resistance.GetPersistent(this._gameConfiguration))?.Value, Is.EqualTo(100), resistance.Designation);
        }
    }

    /// <summary>
    /// Tests that the boxes which the monsters drop have contents at their level, like the Boxes of Kundun of the golden monsters.
    /// </summary>
    [Test]
    public void DroppedBoxesHaveContents()
    {
        var box = this._gameConfiguration.Items.Single(item => item is { Group: 14, Number: 11 });
        var droppedLevels = this._gameConfiguration.Monsters
            .SelectMany(m => m.DropItemGroups)
            .Where(group => group.PossibleItems.Contains(box))
            .Select(group => group.ItemLevel ?? (byte)0)
            .Distinct()
            .ToList();
        Assert.That(droppedLevels, Is.SupersetOf(new byte[] { 8, 9, 10, 11, 12 }));
        foreach (var level in droppedLevels)
        {
            Assert.That(level, Is.LessThanOrEqualTo(box.MaximumItemLevel), $"level {level}");
            var contents = box.DropItems.Where(drop => drop.SourceItemLevel == level && drop.ItemType != SpecialItemType.Money);
            Assert.That(contents.SelectMany(drop => drop.PossibleItems), Is.Not.Empty, $"level {level}");
        }
    }

    private CharacterClass GetClass(CharacterClassNumber number)
    {
        return this._gameConfiguration.CharacterClasses.Single(c => c.Number == (byte)number);
    }
}
