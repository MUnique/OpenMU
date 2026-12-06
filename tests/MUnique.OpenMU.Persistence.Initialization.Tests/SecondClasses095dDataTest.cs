// <copyright file="SecondClasses095dDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the second classes of the 0.95d data, and the content which comes with them.
/// </summary>
[TestFixture]
internal class SecondClasses095dDataTest
{
    private const short SevinaNumber = 235;

    private const short SoldierNumber = 151;

    private static readonly (CharacterClassNumber First, CharacterClassNumber Second)[] Evolutions =
    [
        (CharacterClassNumber.DarkWizard, CharacterClassNumber.SoulMaster),
        (CharacterClassNumber.DarkKnight, CharacterClassNumber.BladeKnight),
        (CharacterClassNumber.FairyElf, CharacterClassNumber.MuseElf),
    ];

    /// <summary>
    /// Tests that a new database contains the second classes and their content.
    /// </summary>
    [Test]
    public async Task NewDatabaseContainsSecondClassesAsync()
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        AssertSecondClassContent(gameConfiguration);
    }

    /// <summary>
    /// Tests that the update adds the second classes and their content to a database which was created before they existed,
    /// reusing the level bonus tables and set bonus options of the existing items, and that applying it twice doesn't change anything.
    /// </summary>
    [Test]
    public async Task UpdateAddsSecondClassesToExistingDatabaseAsync()
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        RemoveSecondClassContent(gameConfiguration);
        var bonusTableCount = gameConfiguration.ItemLevelBonusTables.Count;
        var itemOptionCount = gameConfiguration.ItemOptions.Count;
        var monsterCount = gameConfiguration.Monsters.Count;

        var update = new AddSecondClassesUpdatePlugIn095d();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        var itemCount = gameConfiguration.Items.Count;
        var setGroupCount = gameConfiguration.ItemSetGroups.Count;
        var skillCount = gameConfiguration.Skills.Count;
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(gameConfiguration.Items, Has.Count.EqualTo(itemCount));
        Assert.That(gameConfiguration.ItemSetGroups, Has.Count.EqualTo(setGroupCount));
        Assert.That(gameConfiguration.ItemLevelBonusTables, Has.Count.EqualTo(bonusTableCount));
        Assert.That(gameConfiguration.ItemOptions, Has.Count.EqualTo(itemOptionCount));
        Assert.That(gameConfiguration.Skills, Has.Count.EqualTo(skillCount));
        Assert.That(gameConfiguration.Monsters, Has.Count.EqualTo(monsterCount + 1));
        AssertSecondClassContent(gameConfiguration);
    }

    private static void AssertSecondClassContent(GameConfiguration gameConfiguration)
    {
        CharacterClass GetClass(CharacterClassNumber number) => gameConfiguration.CharacterClasses.Single(c => c.Number == (byte)number);
        ItemDefinition GetItem(byte group, short number) => gameConfiguration.Items.Single(i => i.Group == group && i.Number == number);

        var bronzeArmor = GetItem(8, 0);
        var sevina = gameConfiguration.Monsters.Single(m => m.Number == SevinaNumber);
        Assert.Multiple(() =>
        {
            foreach (var (firstNumber, secondNumber) in Evolutions)
            {
                var first = GetClass(firstNumber);
                var second = GetClass(secondNumber);
                Assert.That(first.NextGenerationClass, Is.SameAs(second), firstNumber.ToString());
                Assert.That(second.CanGetCreated, Is.False, secondNumber.ToString());
                Assert.That(second.HomeMap, Is.SameAs(first.HomeMap), secondNumber.ToString());
                Assert.That(second.IntroducedIn, Is.Not.EqualTo(GameVersion.Unknown), secondNumber.ToString());

                Assert.That(gameConfiguration.Items.Where(i => i.QualifiedCharacters.Contains(first) && !i.QualifiedCharacters.Contains(second)).Select(i => i.Name.ValueInNeutralLanguage), Is.Empty, $"items of {firstNumber}");
                Assert.That(gameConfiguration.Skills.Where(s => s.QualifiedCharacters.Contains(first) && !s.QualifiedCharacters.Contains(second)).Select(s => s.Name.ValueInNeutralLanguage), Is.Empty, $"skills of {firstNumber}");

                var quests = sevina.Quests.Where(q => q.QualifiedCharacter == first).OrderBy(q => q.Number).ToList();
                Assert.That(quests.Select(q => (int)q.Number), Is.EqualTo(new[] { 0, 1 }), $"quests of {firstNumber}");
                Assert.That(quests.Last().Rewards.Select(r => r.RewardType), Does.Contain(QuestRewardType.CharacterEvolutionFirstToSecond));
            }

            Assert.That(GetItem(7, 17).QualifiedCharacters, Is.EquivalentTo(new[] { GetClass(CharacterClassNumber.BladeKnight) }), "Dark Phoenix Helm");
            Assert.That(GetItem(8, 16).QualifiedCharacters, Is.EquivalentTo(new[] { GetClass(CharacterClassNumber.DarkKnight), GetClass(CharacterClassNumber.BladeKnight) }), "Black Dragon Armor");
            Assert.That(GetItem(8, 15).QualifiedCharacters, Is.EquivalentTo(new[] { GetClass(CharacterClassNumber.MagicGladiator) }), "Storm Crow Armor");
            Assert.That(GetItem(4, 17).QualifiedCharacters, Is.EquivalentTo(new[] { GetClass(CharacterClassNumber.MuseElf) }), "Celestial Bow");
            Assert.That(GetItem(5, 9).QualifiedCharacters, Is.EquivalentTo(new[] { GetClass(CharacterClassNumber.SoulMaster) }), "Dragon Soul Staff");

            Assert.That(GetItem(12, 11).MaximumItemLevel, Is.EqualTo(6), "Orb of Summoning");
            Assert.That(gameConfiguration.Skills.Single(s => s.Number == (short)SkillNumber.SummonSoldier).QualifiedCharacters, Is.EquivalentTo(new[] { GetClass(CharacterClassNumber.FairyElf), GetClass(CharacterClassNumber.MuseElf) }), "Summon Soldier");
            Assert.That(gameConfiguration.Monsters.Count(m => m.Number == SoldierNumber), Is.EqualTo(1), "Soldier");

            foreach (var (number, pieceCount) in new (short Number, int PieceCount)[] { (15, 4), (16, 5), (17, 5), (18, 5), (19, 5), (20, 4) })
            {
                var pieces = gameConfiguration.Items.Where(i => i.Group is >= 7 and <= 11 && i.Number == number).ToList();
                Assert.That(pieces, Has.Count.EqualTo(pieceCount), $"set {number}");
                Assert.That(pieces.SelectMany(p => p.PossibleItemSetGroups).Distinct().Count(), Is.EqualTo(bronzeArmor.PossibleItemSetGroups.Count), $"set bonuses of set {number}");
                Assert.That(pieces.Select(p => GetPowerUp(p, Stats.DefenseBase).BonusPerLevelTable), Has.All.SameAs(GetPowerUp(bronzeArmor, Stats.DefenseBase).BonusPerLevelTable), $"defense table of set {number}");
            }

            foreach (var item in GetSecondClassItems(gameConfiguration))
            {
                Assert.That(item.IntroducedIn, Is.Not.EqualTo(GameVersion.Unknown), item.Name.ValueInNeutralLanguage);
                Assert.That(item.StatProfile, Is.Not.Null, item.Name.ValueInNeutralLanguage);
            }
        });
    }

    private static ItemBasePowerUpDefinition GetPowerUp(ItemDefinition item, AttributeDefinition attribute)
    {
        return item.BasePowerUpAttributes.Single(p => p.TargetAttribute == attribute);
    }

    private static IEnumerable<ItemDefinition> GetSecondClassItems(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Items.Where(i => i is { Group: >= 7 and <= 11, Number: >= 15 and <= 20 }
                                                  or { Group: 4, Number: 17 }
                                                  or { Group: 5, Number: 9 }
                                                  or { Group: 14, Number: >= 23 and <= 26 });
    }

    /// <summary>
    /// Removes the second classes and their content, so that the configuration looks like one which was created before they existed.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    private static void RemoveSecondClassContent(GameConfiguration gameConfiguration)
    {
        var secondClasses = Evolutions.Select(e => gameConfiguration.CharacterClasses.Single(c => c.Number == (byte)e.Second)).ToList();
        foreach (var characterClass in gameConfiguration.CharacterClasses.Where(c => secondClasses.Contains(c.NextGenerationClass!)).ToList())
        {
            characterClass.NextGenerationClass = null;
        }

        foreach (var secondClass in secondClasses)
        {
            foreach (var item in gameConfiguration.Items.Where(i => i.QualifiedCharacters.Contains(secondClass)))
            {
                item.QualifiedCharacters.Remove(secondClass);
            }

            foreach (var skill in gameConfiguration.Skills.Where(s => s.QualifiedCharacters.Contains(secondClass)))
            {
                skill.QualifiedCharacters.Remove(secondClass);
            }

            gameConfiguration.CharacterClasses.Remove(secondClass);
        }

        var items = GetSecondClassItems(gameConfiguration).ToList();
        foreach (var setGroup in gameConfiguration.ItemSetGroups.Where(g => g.Items.Any(i => items.Contains(i.ItemDefinition!))).ToList())
        {
            gameConfiguration.ItemSetGroups.Remove(setGroup);
        }

        foreach (var dropGroup in gameConfiguration.DropItemGroups.Where(g => g.PossibleItems.Any(items.Contains)).ToList())
        {
            gameConfiguration.DropItemGroups.Remove(dropGroup);
        }

        foreach (var item in items)
        {
            gameConfiguration.Items.Remove(item);
        }

        gameConfiguration.Monsters.Single(m => m.Number == SevinaNumber).Quests.Clear();

        gameConfiguration.Skills.Remove(gameConfiguration.Skills.Single(s => s.Number == (short)SkillNumber.SummonSoldier));
        gameConfiguration.Monsters.Remove(gameConfiguration.Monsters.Single(m => m.Number == SoldierNumber));
        gameConfiguration.Items.Single(i => i is { Group: 12, Number: 11 }).MaximumItemLevel = 5;
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Version095d.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
