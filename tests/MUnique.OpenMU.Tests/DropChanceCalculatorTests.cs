// <copyright file="DropChanceCalculatorTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Drops;
using MUnique.OpenMU.Tests.QuestScenarios;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that the calculated drop chances are the ones of the drop generator.
/// </summary>
[TestFixture]
public class DropChanceCalculatorTests
{
    private const int Samples = 60_000;

    private BasicModel.GameConfiguration _configuration = null!;
    private BasicModel.MonsterDefinition _monster = null!;
    private Player _player = null!;

    /// <summary>
    /// Creates a player on a map without drops.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        this._player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        this._player.CurrentMap!.Definition.DropItemGroups.Clear();
        this._configuration = new BasicModel.GameConfiguration { ExcellentItemDropLevelDelta = 25 };
        this._monster = new BasicModel.MonsterDefinition { NumberOfMaximumItemDrops = 3 };
        this._monster.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.Level, Value = 60 });
        for (short number = 0; number < 12; number++)
        {
            this._configuration.Items.Add(new BasicModel.ItemDefinition
            {
                Number = number,
                DropsFromMonsters = true,
                DropLevel = (byte)(number * 6),
                MaximumDropLevel = number == 9 ? (byte)55 : null,
                MaximumSockets = number == 10 ? 3 : 0,
                IsActive = number != 8,
                Durability = 1,
            });
        }
    }

    /// <summary>
    /// Disposes the player.
    /// </summary>
    [TearDown]
    public async Task TearDownAsync()
    {
        await this._player.DisposeAsync().ConfigureAwait(false);
        await ((GameContext)this._player.GameContext).DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// The chance of each item per kill is the share of the kills in which the generator drops it.
    /// </summary>
    /// <param name="guaranteedGroups">The number of groups with a chance of 100 %.</param>
    /// <param name="scale">The factor for the chances of the other groups; with 3 they add up to more than 100 %.</param>
    [TestCase(0, 1.0)]
    [TestCase(0, 3.0)]
    [TestCase(1, 1.0)]
    [TestCase(4, 1.0)]
    public async Task KillMatchesGeneratorAsync(int guaranteedGroups, double scale)
    {
        for (var i = 0; i < guaranteedGroups; i++)
        {
            this._monster.DropItemGroups.Add(this.CreateGroup(1.0, SpecialItemType.None, i, i + 1));
        }

        this._monster.DropItemGroups.Add(this.CreateGroup(0.05 * scale, SpecialItemType.None, 1, 11));
        var map = this._player.CurrentMap!.Definition;
        map.DropItemGroups.Add(this.CreateGroup(0.2 * scale, SpecialItemType.RandomItem));
        map.DropItemGroups.Add(this.CreateGroup(0.1 * scale, SpecialItemType.Excellent));
        map.DropItemGroups.Add(this.CreateGroup(0.08 * scale, SpecialItemType.SocketItem));
        map.DropItemGroups.Add(this.CreateGroup(0.05 * scale, SpecialItemType.None, 0, 9, 11));
        map.DropItemGroups.Add(this.CreateGroup(0.1 * scale, SpecialItemType.Money));
        var irrelevant = this.CreateGroup(0.3, SpecialItemType.None, 2);
        irrelevant.MinimumMonsterLevel = 61;
        map.DropItemGroups.Add(irrelevant);

        var chances = new DropChanceCalculator(this._configuration).CalculateKill(this._monster, map)!;
        var generator = new DefaultDropGenerator(this._configuration, new SeededRandomizer(42));
        var counts = this._configuration.Items.ToDictionary(item => item, _ => 0);
        for (var i = 0; i < Samples; i++)
        {
            var (items, _) = await generator.GenerateItemDropsAsync(this._monster, 1, this._player).ConfigureAwait(false);
            foreach (var item in items.Select(item => item.Definition!).Distinct())
            {
                counts[item]++;
            }
        }

        AssertMatches(chances, counts);
        Assert.That(chances.Ignored, Has.Count.EqualTo(Math.Max(0, guaranteedGroups - 3)));
        Assert.That(counts.Values.Count(count => count > 0), Is.GreaterThan(3));
    }

    /// <summary>
    /// The chance of each item of a box is the share of the boxes in which the generator drops it.
    /// </summary>
    /// <param name="scale">The factor for the chances; with 2 they add up to more than 100 %, so the last group is reached less often.</param>
    [TestCase(1.0)]
    [TestCase(2.0)]
    public void BoxMatchesGenerator(double scale)
    {
        var groups = new List<ItemDropItemGroup>
        {
            this.CreateBoxGroup(0.4 * scale, SpecialItemType.None, 1, 2),
            this.CreateBoxGroup(0.1 * scale, SpecialItemType.Excellent, 3, 10),
            this.CreateBoxGroup(0.3 * scale, SpecialItemType.RandomItem, 4, 8),
        };
        var chances = new DropChanceCalculator(this._configuration).CalculateBox(groups)!;
        var generator = new DefaultDropGenerator(this._configuration, new SeededRandomizer(42));
        var counts = this._configuration.Items.ToDictionary(item => item, _ => 0);
        for (var i = 0; i < Samples; i++)
        {
            if (generator.GenerateItemDrop(groups).Item?.Definition is { } item)
            {
                counts[item]++;
            }
        }

        AssertMatches(chances, counts);
    }

    /// <summary>
    /// The level of a dropped item is random within the range of the group, and never above the maximum level of the item.
    /// </summary>
    /// <param name="minimum">The item level.</param>
    /// <param name="maximum">The maximum item level.</param>
    /// <param name="expected">The expected levels.</param>
    [TestCase(2, 4, new[] { 2, 3, 4 })]
    [TestCase(2, null, new[] { 2 })]
    [TestCase(2, 1, new[] { 2 })]
    [TestCase(5, 9, new[] { 5, 6 })]
    public async Task ItemLevelIsWithinRangeAsync(byte minimum, byte? maximum, int[] expected)
    {
        this._configuration.Items.Single(item => item.Number == 1).MaximumItemLevel = 6;
        var group = this.CreateGroup(1.0, SpecialItemType.None, 1);
        group.ItemLevel = minimum;
        group.MaximumItemLevel = maximum;
        this._monster.DropItemGroups.Add(group);
        var generator = new DefaultDropGenerator(this._configuration, new SeededRandomizer(42));
        var levels = new HashSet<int>();
        for (var i = 0; i < 500; i++)
        {
            var (items, _) = await generator.GenerateItemDropsAsync(this._monster, 1, this._player).ConfigureAwait(false);
            levels.Add(items.Single().Level);
        }

        Assert.That(levels, Is.EquivalentTo(expected));
    }

    /// <summary>
    /// A quest only accepts items of the exact level, so the range doesn't apply to its group.
    /// </summary>
    [Test]
    public async Task ItemLevelOfQuestGroupIsFixedAsync()
    {
        this._configuration.Items.Single(item => item.Number == 1).MaximumItemLevel = 6;
        var group = this.CreateGroup(1.0, SpecialItemType.None, 1);
        group.ItemLevel = 2;
        group.MaximumItemLevel = 6;
        this._monster.DropItemGroups.Add(group);
        var quest = new BasicModel.QuestDefinition();
        quest.RequiredItems.Add(new BasicModel.QuestItemRequirement { DropItemGroup = group });
        var npc = new BasicModel.MonsterDefinition();
        npc.Quests.Add(quest);
        this._configuration.Monsters.Add(npc);
        var generator = new DefaultDropGenerator(this._configuration, new SeededRandomizer(42));
        for (var i = 0; i < 100; i++)
        {
            var (items, _) = await generator.GenerateItemDropsAsync(this._monster, 1, this._player).ConfigureAwait(false);
            Assert.That(items.Single().Level, Is.EqualTo(2));
        }
    }

    /// <summary>
    /// An invalid chance can't be calculated, so there is no value for it.
    /// </summary>
    /// <param name="chance">The chance.</param>
    [TestCase(double.NaN)]
    [TestCase(-0.1)]
    public void InvalidChanceHasNoResult(double chance)
    {
        this._monster.DropItemGroups.Add(this.CreateGroup(chance, SpecialItemType.None, 1));
        Assert.That(new DropChanceCalculator(this._configuration).CalculateKill(this._monster, null), Is.Null);
    }

    private static void AssertMatches(DropChances chances, Dictionary<ItemDefinition, int> counts)
    {
        Assert.Multiple(() =>
        {
            foreach (var (item, count) in counts)
            {
                // Six standard deviations, so that it practically never fails by chance.
                var expected = chances.GetItemChance(item);
                var tolerance = (6 * Math.Sqrt(expected * (1 - expected) / Samples)) + 1e-9;
                Assert.That((double)count / Samples, Is.EqualTo(expected).Within(tolerance), $"Item {item.Number}");
            }
        });
    }

    private DropItemGroup CreateGroup(double chance, SpecialItemType type, params int[] items)
    {
        var group = new BasicModel.DropItemGroup { Chance = chance, ItemType = type };
        this.AddItems(group, items);
        return group;
    }

    private ItemDropItemGroup CreateBoxGroup(double chance, SpecialItemType type, params int[] items)
    {
        var group = new BasicModel.ItemDropItemGroup { Chance = chance, ItemType = type };
        this.AddItems(group, items);
        return group;
    }

    private void AddItems(DropItemGroup group, int[] items)
    {
        foreach (var number in items)
        {
            group.PossibleItems.Add(this._configuration.Items.Single(item => item.Number == number));
        }
    }
}
