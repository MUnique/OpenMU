// <copyright file="MossRewardGeneratorTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Tests.QuestScenarios;
using MUnique.OpenMU.Persistence.InMemory;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the <see cref="MossRewardGenerator"/> and the <see cref="MossRewardDefaults"/>.
/// </summary>
[TestFixture]
public class MossRewardGeneratorTest
{
    private const byte WeaponGroup = 0;

    private const byte LastWeaponGroup = 5;

    /// <summary>
    /// Default values which never add anything, so that a test only has to name the values it needs.
    /// </summary>
    private static readonly MossRewardProfile ZeroProfile = new()
    {
        Weight = 1,
        MinimumLevel = 0,
        MaximumLevel = 0,
        SkillChancePercentage = 0,
        LuckChancePercentage = 0,
        AdditionalOptionChancePercentage = 0,
        MinimumAdditionalOptionLevel = 0,
        MaximumAdditionalOptionLevel = 0,
        ExcellentChancePercentage = 0,
        MinimumExcellentOptions = 0,
        MaximumExcellentOptions = 0,
    };

    private static readonly ItemIdentifier[] RageFighterGloves = [new(32, 0), new(33, 0), new(34, 0)];

    private IContext? _context;

    private GameConfiguration? _seasonSixConfiguration;

    /// <summary>
    /// Creates the season 6 configuration once, because its initialization is slow.
    /// </summary>
    /// <returns>The task.</returns>
    [OneTimeSetUp]
    public async Task CreateSeasonSixConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, NullLoggerFactory.Instance);
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        this._context = contextProvider.CreateNewContext();
        this._seasonSixConfiguration = (await this._context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
    }

    /// <summary>
    /// Disposes the context of the season 6 configuration.
    /// </summary>
    [OneTimeTearDown]
    public void DisposeSeasonSixConfiguration()
    {
        this._context?.Dispose();
    }

    /// <summary>
    /// Tests that the entry is selected by the weight roll.
    /// </summary>
    /// <param name="roll">The roll of the randomizer.</param>
    /// <param name="expectedNumber">The expected item number.</param>
    [TestCase(0, 1)]
    [TestCase(9, 1)]
    [TestCase(10, 2)]
    [TestCase(39, 2)]
    public void SelectsEntryByWeight(int roll, int expectedNumber)
    {
        var configuration = CreateConfiguration(CreateDefinition(1), CreateDefinition(2));
        var group = CreateGroup(CreateReward(1, weight: 10), CreateReward(2, weight: 30));

        var item = new MossRewardGenerator(CreateRandomizer(roll)).GenerateReward(configuration, group, ZeroProfile)?.Item;

        Assert.That(item?.Definition?.Number, Is.EqualTo((short)expectedNumber));
    }

    /// <summary>
    /// Tests that the level of the reward stays within the configured bounds.
    /// </summary>
    /// <param name="roll">The roll of the randomizer.</param>
    /// <param name="expectedLevel">The expected level.</param>
    [TestCase(int.MinValue, 3)]
    [TestCase(5, 5)]
    [TestCase(int.MaxValue, 7)]
    public void LevelIsWithinBounds(int roll, int expectedLevel)
    {
        var configuration = CreateConfiguration(CreateDefinition(1));
        var reward = CreateReward(1);
        reward.MinimumLevel = 3;
        reward.MaximumLevel = 7;

        var item = new MossRewardGenerator(CreateRandomizer(roll)).GenerateReward(configuration, CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item?.Level, Is.EqualTo((byte)expectedLevel));
    }

    /// <summary>
    /// Tests that the level of the reward never exceeds the maximum level of the item.
    /// </summary>
    [Test]
    public void LevelIsLimitedByMaximumItemLevel()
    {
        var definition = CreateDefinition(1);
        definition.MaximumItemLevel = 5;
        var reward = CreateReward(1);
        reward.MaximumLevel = 9;

        var item = new MossRewardGenerator(CreateRandomizer(int.MaxValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item?.Level, Is.EqualTo((byte)5));
    }

    /// <summary>
    /// Tests that 0 percent chances add nothing.
    /// </summary>
    [Test]
    public void ZeroPercentAddsNothing()
    {
        var definition = CreateFullDefinition(1);
        var reward = CreateReward(1);
        reward.MaximumAdditionalOptionLevel = 3;
        reward.MaximumExcellentOptions = 2;

        var item = new MossRewardGenerator(CreateRandomizer(int.MaxValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item, Is.Not.Null);
        Assert.That(item!.ItemOptions, Is.Empty);
        Assert.That(item.HasSkill, Is.False);
    }

    /// <summary>
    /// Tests that 100 percent chances add exactly the expected links.
    /// </summary>
    [Test]
    public void HundredPercentAddsExpectedLinks()
    {
        var definition = CreateFullDefinition(1);
        definition.Skill = new BasicModel.Skill();
        var reward = CreateReward(1);
        reward.SkillChancePercentage = 100;
        reward.LuckChancePercentage = 100;
        reward.AdditionalOptionChancePercentage = 100;
        reward.MinimumAdditionalOptionLevel = 2;
        reward.MaximumAdditionalOptionLevel = 2;
        reward.ExcellentChancePercentage = 100;
        reward.MinimumExcellentOptions = 1;
        reward.MaximumExcellentOptions = 1;

        var item = new MossRewardGenerator(CreateRandomizer(int.MinValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item, Is.Not.Null);
        Assert.That(item!.ItemOptions.Count(link => Equals(link.ItemOption?.OptionType, ItemOptionTypes.Excellent)), Is.EqualTo(1));
        Assert.That(item.ItemOptions.Count(link => Equals(link.ItemOption?.OptionType, ItemOptionTypes.Luck)), Is.EqualTo(1));
        Assert.That(item.ItemOptions.Single(link => Equals(link.ItemOption?.OptionType, ItemOptionTypes.Option)).Level, Is.EqualTo(2));
        Assert.That(item.ItemOptions, Has.Count.EqualTo(3));
        Assert.That(item.HasSkill, Is.True);
    }

    /// <summary>
    /// Tests that the additional option level is limited by the levels the option offers.
    /// </summary>
    [Test]
    public void AdditionalOptionLevelIsLimitedByAvailableLevels()
    {
        var definition = CreateFullDefinition(1);
        var reward = CreateReward(1);
        reward.AdditionalOptionChancePercentage = 100;
        reward.MaximumAdditionalOptionLevel = 4;

        var item = new MossRewardGenerator(CreateRandomizer(int.MaxValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item!.ItemOptions.Single().Level, Is.EqualTo(3));
    }

    /// <summary>
    /// Tests that only distinct excellent options within the configured count are added.
    /// </summary>
    /// <param name="roll">The roll of the randomizer.</param>
    /// <param name="expectedCount">The expected number of excellent options.</param>
    [TestCase(int.MinValue, 1)]
    [TestCase(int.MaxValue, 2)]
    public void ExcellentOptionsAreDistinctAndWithinBounds(int roll, int expectedCount)
    {
        var definition = CreateFullDefinition(1, excellentOptionCount: 4, maximumExcellentOptions: 3);
        var reward = CreateReward(1);
        reward.ExcellentChancePercentage = 100;
        reward.MinimumExcellentOptions = 1;
        reward.MaximumExcellentOptions = 2;

        var item = new MossRewardGenerator(CreateRandomizer(roll)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item!.ItemOptions, Has.Count.EqualTo(expectedCount));
        Assert.That(item.ItemOptions.Select(link => link.ItemOption!.OptionType), Has.All.EqualTo(ItemOptionTypes.Excellent));
        Assert.That(item.ItemOptions.Select(link => link.ItemOption).Distinct().Count(), Is.EqualTo(expectedCount));
        Assert.That(item.ItemOptions, Has.All.Property(nameof(ItemOptionLink.Level)).EqualTo(0));
    }

    /// <summary>
    /// Tests that an item with excellent options is reset to level +0, and an item without keeps its level.
    /// </summary>
    /// <param name="excellentChancePercentage">The excellent chance in percent.</param>
    /// <param name="expectedLevel">The expected level.</param>
    [TestCase(100, 0)]
    [TestCase(0, 7)]
    public void ExcellentItemIsResetToLevelZero(int excellentChancePercentage, int expectedLevel)
    {
        var definition = CreateFullDefinition(1);
        var reward = CreateReward(1);
        reward.MinimumLevel = 7;
        reward.MaximumLevel = 7;
        reward.ExcellentChancePercentage = excellentChancePercentage;
        reward.MinimumExcellentOptions = 1;
        reward.MaximumExcellentOptions = 1;

        var item = new MossRewardGenerator(CreateRandomizer(int.MinValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item!.Level, Is.EqualTo((byte)expectedLevel));
    }

    /// <summary>
    /// Tests that an excellent item with a skill gets its skill, even if the skill chance is 0.
    /// </summary>
    [Test]
    public void ExcellentWeaponWithSkillHasSkill()
    {
        var definition = CreateFullDefinition(1);
        definition.Skill = new BasicModel.Skill();
        var reward = CreateReward(1);
        reward.ExcellentChancePercentage = 100;
        reward.MinimumExcellentOptions = 1;

        var item = new MossRewardGenerator(CreateRandomizer(int.MinValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item!.HasSkill, Is.True);
    }

    /// <summary>
    /// Tests that a skill is only set, if the item has one.
    /// </summary>
    /// <param name="hasSkill">If set to <c>true</c>, the definition has a skill.</param>
    [TestCase(true)]
    [TestCase(false)]
    public void SkillIsOnlySetIfDefinitionHasSkill(bool hasSkill)
    {
        var definition = CreateFullDefinition(1);
        definition.Skill = hasSkill ? new BasicModel.Skill() : null;
        var reward = CreateReward(1);
        reward.SkillChancePercentage = 100;

        var item = new MossRewardGenerator(CreateRandomizer(int.MinValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item!.HasSkill, Is.EqualTo(hasSkill));
    }

    /// <summary>
    /// Tests that the rare profile gets its configured number of excellent options, clamped to the
    /// maximum of the definition.
    /// </summary>
    /// <param name="maximumOfDefinition">The maximum number of excellent options of the definition.</param>
    /// <param name="expectedCount">The expected number of excellent options.</param>
    [TestCase(3, 3)]
    [TestCase(2, 2)]
    [TestCase(1, 1)]
    public void RareProfileIsClampedToMaximumOfDefinition(int maximumOfDefinition, int expectedCount)
    {
        var definition = CreateFullDefinition(1, excellentOptionCount: 5, maximumExcellentOptions: maximumOfDefinition);
        var reward = CreateReward(1);
        reward.ExcellentChancePercentage = 100;
        reward.MinimumExcellentOptions = 2;
        reward.MaximumExcellentOptions = 3;

        var item = new MossRewardGenerator(CreateRandomizer(int.MaxValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item!.ItemOptions, Has.Count.EqualTo(expectedCount));
    }

    /// <summary>
    /// Tests that the generator never adds ancient or socket options.
    /// </summary>
    [Test]
    public void NeverAddsAncientOrSocketOptions()
    {
        var definition = CreateFullDefinition(1);
        var reward = CreateReward(1);
        reward.SkillChancePercentage = 100;
        reward.LuckChancePercentage = 100;
        reward.AdditionalOptionChancePercentage = 100;
        reward.MaximumAdditionalOptionLevel = 3;
        reward.ExcellentChancePercentage = 100;
        reward.MaximumExcellentOptions = 6;

        var item = new MossRewardGenerator(CreateRandomizer(int.MaxValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        var types = item!.ItemOptions.Select(link => link.ItemOption!.OptionType).ToList();
        Assert.That(types, Has.None.EqualTo(ItemOptionTypes.AncientOption));
        Assert.That(types, Has.None.EqualTo(ItemOptionTypes.AncientBonus));
        Assert.That(types, Has.None.EqualTo(ItemOptionTypes.SocketOption));
        Assert.That(types, Has.None.EqualTo(ItemOptionTypes.SocketBonusOption));
        Assert.That(item.SocketCount, Is.EqualTo(0));
        Assert.That(item.ItemSetGroups, Is.Empty);
    }

    /// <summary>
    /// Tests that the durability depends on the level, like for dropped items.
    /// </summary>
    [Test]
    public void DurabilityDependsOnLevel()
    {
        var definition = CreateDefinition(1);
        definition.ItemSlot = new BasicModel.ItemSlotType();
        definition.Durability = 20;
        var reward = CreateReward(1);
        reward.MinimumLevel = 9;
        reward.MaximumLevel = 9;

        var item = new MossRewardGenerator(CreateRandomizer(int.MinValue)).GenerateReward(CreateConfiguration(definition), CreateGroup(reward), ZeroProfile)?.Item;

        Assert.That(item!.Durability, Is.EqualTo((byte)34));
    }

    /// <summary>
    /// Tests that entries without an existing or active definition are skipped.
    /// </summary>
    [Test]
    public void MissingAndInactiveDefinitionsAreSkipped()
    {
        var inactive = CreateDefinition(2);
        inactive.IsActive = false;
        var configuration = CreateConfiguration(CreateDefinition(1), inactive);
        var group = CreateGroup(CreateReward(99), CreateReward(2), CreateReward(1));

        for (var roll = 0; roll < 3; roll++)
        {
            var item = new MossRewardGenerator(CreateRandomizer(roll)).GenerateReward(configuration, group, ZeroProfile)?.Item;
            Assert.That(item?.Definition?.Number, Is.EqualTo((short)1));
        }
    }

    /// <summary>
    /// Tests that entries without weight are never selected.
    /// </summary>
    [Test]
    public void EntriesWithoutWeightAreSkipped()
    {
        var configuration = CreateConfiguration(CreateDefinition(1), CreateDefinition(2));
        var group = CreateGroup(CreateReward(1, weight: 0), CreateReward(2));

        var item = new MossRewardGenerator(CreateRandomizer(int.MinValue)).GenerateReward(configuration, group, ZeroProfile)?.Item;

        Assert.That(item?.Definition?.Number, Is.EqualTo((short)2));
    }

    /// <summary>
    /// Tests that <c>null</c> is returned if nothing can be resolved.
    /// </summary>
    [Test]
    public void ReturnsNullIfNothingCanBeResolved()
    {
        var generator = new MossRewardGenerator(CreateRandomizer(0));
        var configuration = CreateConfiguration(CreateDefinition(1));

        Assert.That(generator.GenerateReward(configuration, CreateGroup(), ZeroProfile)?.Item, Is.Null, "empty group");
        Assert.That(generator.GenerateReward(configuration, CreateGroup(CreateReward(99)), ZeroProfile)?.Item, Is.Null, "missing definition");
    }

    /// <summary>
    /// Tests that a reward without overrides uses the default values, and that an override wins.
    /// </summary>
    [Test]
    public void ResolveUsesOverridesAndFallsBackToDefaults()
    {
        var defaults = new MossRewardProfile { Weight = 7, MinimumLevel = 2, MaximumLevel = 4, SkillChancePercentage = 11 };
        var reward = new MossRewardItem { Weight = 3, MaximumLevel = 8 };

        var profile = reward.Resolve(defaults);

        Assert.That(profile.Weight, Is.EqualTo(3));
        Assert.That(profile.MinimumLevel, Is.EqualTo((byte)2));
        Assert.That(profile.MaximumLevel, Is.EqualTo((byte)8));
        Assert.That(profile.SkillChancePercentage, Is.EqualTo(11));
        Assert.That(profile.LuckChancePercentage, Is.EqualTo(defaults.LuckChancePercentage));
    }

    /// <summary>
    /// Tests that the overrides are counted and can be cleared.
    /// </summary>
    [Test]
    public void OverridesCanBeCountedAndCleared()
    {
        var reward = new MossRewardItem { Weight = 3, MaximumLevel = 8, ExcellentChancePercentage = 0 };

        Assert.That(reward.OverrideCount, Is.EqualTo(3));

        reward.ClearOverrides();

        Assert.That(reward.OverrideCount, Is.Zero);
        Assert.That(new MossRewardItem().OverrideCount, Is.Zero);

        var json = System.Text.Json.JsonSerializer.Serialize(new MossRewardItem { Weight = 5 });
        Assert.That(json, Does.Not.Contain(nameof(MossRewardItem.OverrideCount)));
    }

    /// <summary>
    /// Tests that the generator uses the default values for everything a reward doesn't override.
    /// </summary>
    /// <param name="overriddenMaximumLevel">The overridden maximum level, or <c>null</c>.</param>
    /// <param name="expectedLevel">The expected level.</param>
    [TestCase(null, 6)]
    [TestCase(2, 2)]
    public void GeneratorUsesDefaultValuesUnlessOverridden(int? overriddenMaximumLevel, int expectedLevel)
    {
        var defaults = new MossRewardProfile
        {
            Weight = 1,
            MinimumLevel = 0,
            MaximumLevel = 6,
            SkillChancePercentage = 0,
            LuckChancePercentage = 0,
            AdditionalOptionChancePercentage = 0,
            ExcellentChancePercentage = 0,
        };
        var reward = new MossRewardItem { ItemGroup = WeaponGroup, ItemNumber = 1, MaximumLevel = (byte?)overriddenMaximumLevel };

        var item = new MossRewardGenerator(CreateRandomizer(int.MaxValue)).GenerateReward(CreateConfiguration(CreateDefinition(1)), CreateGroup(reward), defaults)?.Item;

        Assert.That(item?.Level, Is.EqualTo((byte)expectedLevel));
    }

    /// <summary>
    /// Tests that items which can have sockets are never generated, because sockets are not generated.
    /// </summary>
    [Test]
    public void SocketItemsAreNeverGenerated()
    {
        var socketItem = CreateDefinition(1);
        socketItem.MaximumSockets = 3;
        var normalItem = CreateDefinition(2);
        var group = CreateGroup(CreateReward(1), CreateReward(2));

        for (var roll = 0; roll < 2; roll++)
        {
            var item = new MossRewardGenerator(CreateRandomizer(roll)).GenerateReward(CreateConfiguration(socketItem, normalItem), group, ZeroProfile)?.Item;
            Assert.That(item?.Definition?.Number, Is.EqualTo((short)2));
        }

        Assert.That(new MossRewardGenerator(CreateRandomizer(0)).GenerateReward(CreateConfiguration(socketItem), CreateGroup(CreateReward(1)), ZeroProfile)?.Item, Is.Null);
    }

    /// <summary>
    /// Tests that each category rewards its rare item as a normal item without excellent options and as an
    /// announced rare item with excellent options, and that the other rewards keep the default values.
    /// </summary>
    [Test]
    public void RareItemsAreNormalAndAnnouncedRewards()
    {
        var rareItems = new[] { MossMerchantItemConstants.Brova, MossMerchantItemConstants.ChromaticStaff, MossMerchantItemConstants.AileenBow, MossMerchantItemConstants.StrikerScepter, MossMerchantItemConstants.RavenStick };

        foreach (var group in MossRewardDefaults.CreateRewardGroups())
        {
            var announced = group.Rewards.Single(reward => reward.Announce);
            var rare = new ItemIdentifier(announced.ItemNumber, announced.ItemGroup);
            Assert.That(rareItems, Does.Contain(rare));
            Assert.That(announced.ExcellentChancePercentage, Is.EqualTo(100));

            var normal = group.Rewards.Single(reward => !reward.Announce && new ItemIdentifier(reward.ItemNumber, reward.ItemGroup) == rare);
            Assert.That(normal.ExcellentChancePercentage, Is.EqualTo(0), $"{rare}");

            var commonRewards = group.Rewards.Where(reward => !reward.Announce && !Equals(new ItemIdentifier(reward.ItemNumber, reward.ItemGroup), rare));
            Assert.That(commonRewards, Has.All.Matches<MossRewardItem>(reward => reward.OverrideCount == 0));
        }
    }

    /// <summary>
    /// Tests that the default configuration covers exactly the moss items 13,71 to 13,75, each with at least one reward
    /// and a rare outcome.
    /// </summary>
    [Test]
    public void DefaultsCoverAllMossItems()
    {
        var groups = MossRewardDefaults.CreateRewardGroups();

        var shopItems = new[] { MossMerchantItemConstants.MossSwordMaceSpear, MossMerchantItemConstants.MossStaff, MossMerchantItemConstants.MossBowCrossbow, MossMerchantItemConstants.MossScepter, MossMerchantItemConstants.MossStick };
        Assert.That(groups.Select(group => new ItemIdentifier(group.MossItemNumber, group.MossItemGroup)), Is.EqualTo(shopItems));
        Assert.That(groups, Has.All.Matches<MossRewardGroup>(group => group.Rewards.Count > 1));
        Assert.That(groups, Has.All.Matches<MossRewardGroup>(group => group.Rewards.Count(reward => reward.ExcellentChancePercentage == 100) == 1));
    }

    /// <summary>
    /// Tests that every item which is referenced by the default configuration exists in the season 6 data, is active,
    /// is not ammunition and can be generated.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task DefaultsResolveInSeasonSixConfigurationAsync()
    {
        var configuration = this._seasonSixConfiguration!;
        var generator = new MossRewardGenerator(new SeededRandomizer(42));

        foreach (var group in MossRewardDefaults.CreateRewardGroups())
        {
            // Only the rare item is referenced twice: as a normal reward and as the announced rare reward.
            var references = group.Rewards.Select(reward => (reward.ItemGroup, reward.ItemNumber)).ToList();
            Assert.That(references.Distinct().Count(), Is.EqualTo(references.Count - 1), $"moss item {group.MossItemNumber}");
            foreach (var reward in group.Rewards)
            {
                var definition = configuration.Items.SingleOrDefault(item => item.Group == reward.ItemGroup && item.Number == reward.ItemNumber);
                Assert.That(definition, Is.Not.Null, $"{reward.ItemGroup},{reward.ItemNumber} of moss item {group.MossItemNumber}");
                Assert.That(definition!.IsActive, Is.True, $"{reward.ItemGroup},{reward.ItemNumber}");
                Assert.That(definition.IsAmmunition, Is.False, $"{reward.ItemGroup},{reward.ItemNumber}");
            }

            for (var i = 0; i < 200; i++)
            {
                var item = generator.GenerateReward(configuration, group, new MossRewardProfile())?.Item;
                Assert.That(item, Is.Not.Null, $"moss item {group.MossItemNumber}");
                Assert.That(item!.ItemOptions.Select(link => link.ItemOption!.OptionType), Has.None.EqualTo(ItemOptionTypes.AncientOption));
            }
        }
    }

    /// <summary>
    /// Tests that every weapon which monsters can drop and which has no sockets is a reward of exactly one moss category, except the
    /// gloves of the Rage Fighter, which fit none of them, and the excluded weapons of <see cref="MossRewardDefaults"/>.
    /// Rare rewards are fixed items which monsters don't drop.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task DefaultsContainAllDroppableWeaponsAsync()
    {

        var configuration = this._seasonSixConfiguration!;
        var rewarded = MossRewardDefaults.CreateRewardGroups()
            .SelectMany(group => group.Rewards)
            .Select(reward => new ItemIdentifier(reward.ItemNumber, reward.ItemGroup))
            .Distinct()
            .ToList();

        var missing = configuration.Items
            .Where(item => item.Group <= LastWeaponGroup && item.DropsFromMonsters && !item.IsAmmunition && item.MaximumSockets == 0)
            .Select(item => new ItemIdentifier(item.Number, item.Group))
            .Where(identifier => !RageFighterGloves.Contains(identifier)
                && !MossRewardDefaults.ExcludedWeapons.Contains(identifier)
                && !rewarded.Contains(identifier))
            .ToList();
        Assert.That(missing, Is.Empty);
    }

    private static MossRewardItem CreateReward(short number, int weight = 1)
    {
        return new MossRewardItem
        {
            ItemGroup = WeaponGroup,
            ItemNumber = number,
            Weight = weight,
        };
    }

    private static MossRewardGroup CreateGroup(params MossRewardItem[] rewards)
    {
        var group = new MossRewardGroup { MossItemGroup = 13, MossItemNumber = 71 };
        foreach (var reward in rewards)
        {
            group.Rewards.Add(reward);
        }

        return group;
    }

    /// <summary>
    /// Creates a randomizer which returns the <paramref name="roll"/> for integer rolls, limited to the requested range.
    /// <see cref="int.MinValue"/> always returns the minimum, <see cref="int.MaxValue"/> always the maximum.
    /// </summary>
    private static IRandomizer CreateRandomizer(int roll)
    {
        var randomizer = new Mock<IRandomizer>();
        randomizer.Setup(r => r.NextInt(It.IsAny<int>(), It.IsAny<int>()))
            .Returns((int min, int max) => Math.Clamp(roll, min, Math.Max(min, max - 1)));
        randomizer.Setup(r => r.NextRandomBool(It.IsAny<int>())).Returns(true);
        return randomizer.Object;
    }

    private static GameConfiguration CreateConfiguration(params ItemDefinition[] items)
    {
        var gameConfiguration = new Mock<GameConfiguration>();
        gameConfiguration.Setup(c => c.Items).Returns(items.ToList());
        return gameConfiguration.Object;
    }

    private static ItemDefinition CreateDefinition(short number, IList<ItemOptionDefinition>? options = null)
    {
        var itemDefinition = new Mock<ItemDefinition>();
        itemDefinition.SetupAllProperties();
        itemDefinition.Object.Group = WeaponGroup;
        itemDefinition.Object.Number = number;
        itemDefinition.Object.Durability = 1;
        itemDefinition.Object.IsActive = true;
        itemDefinition.Object.MaximumItemLevel = 15;
        itemDefinition.Setup(d => d.PossibleItemOptions).Returns(options ?? new List<ItemOptionDefinition>());
        itemDefinition.Setup(d => d.PossibleItemSetGroups).Returns(new List<ItemSetGroup>());
        itemDefinition.Setup(d => d.QualifiedCharacters).Returns(new List<CharacterClass>());
        return itemDefinition.Object;
    }

    /// <summary>
    /// Creates a definition which can have excellent options, luck and an additional option with three levels.
    /// </summary>
    private static ItemDefinition CreateFullDefinition(short number, int excellentOptionCount = 2, int maximumExcellentOptions = 2)
    {
        var excellent = new BasicModel.ItemOptionDefinition { MaximumOptionsPerItem = maximumExcellentOptions };
        for (var i = 0; i < excellentOptionCount; i++)
        {
            // Distinct ids, because the basic model determines equality by the id.
            excellent.PossibleOptions.Add(new BasicModel.IncreasableItemOption { Id = Guid.NewGuid(), OptionType = ItemOptionTypes.Excellent });
        }

        var luck = new BasicModel.ItemOptionDefinition { MaximumOptionsPerItem = 1 };
        luck.PossibleOptions.Add(new BasicModel.IncreasableItemOption { Id = Guid.NewGuid(), OptionType = ItemOptionTypes.Luck });

        var additional = new BasicModel.ItemOptionDefinition { MaximumOptionsPerItem = 1 };
        var additionalOption = new BasicModel.IncreasableItemOption { Id = Guid.NewGuid(), OptionType = ItemOptionTypes.Option };
        for (var level = 1; level <= 3; level++)
        {
            additionalOption.LevelDependentOptions.Add(new BasicModel.ItemOptionOfLevel { Id = Guid.NewGuid(), Level = level });
        }

        additional.PossibleOptions.Add(additionalOption);

        return CreateDefinition(number, new List<ItemOptionDefinition> { excellent, luck, additional });
    }
}
