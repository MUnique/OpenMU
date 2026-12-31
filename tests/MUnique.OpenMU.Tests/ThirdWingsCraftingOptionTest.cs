// <copyright file="ThirdWingsCraftingOptionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;

/// <summary>
/// Tests the item option of the wings which are created by the <see cref="ThirdWingsCrafting"/>.
/// </summary>
[TestFixture]
public class ThirdWingsCraftingOptionTest
{
    private const int ItemOptionChanceLevel1 = 12;
    private const int ItemOptionChanceLevel2 = 6;
    private const int ItemOptionChanceLevel3 = 3;

    /// <summary>
    /// The roll <c>0</c> never gives an item option, and doesn't consume a random number for the chance.
    /// </summary>
    [Test]
    public async ValueTask RollZeroGivesNoItemOptionAsync()
    {
        var randomizer = new ScriptedRandomizer().EnqueueIntegers(0);
        var (player, item) = await CreateItemAsync(CreateWingsWithItemOption()).ConfigureAwait(false);

        CreateHandler(randomizer).AddItemOption(item, player);

        Assert.That(item.ItemOptions, Is.Empty);
        Assert.That(randomizer.PercentChances, Is.EqualTo(new[] { 0 }));
    }

    /// <summary>
    /// Each roll <c>1</c> to <c>3</c> gives the wings the level of its branch, when the chance passes.
    /// </summary>
    /// <param name="roll">The rolled value between 0 and 3.</param>
    /// <param name="expectedChance">The expected chance of the item option.</param>
    /// <param name="expectedLevel">The expected level of the item option.</param>
    /// <returns>The task.</returns>
    [TestCase(1, ItemOptionChanceLevel1, 1)]
    [TestCase(2, ItemOptionChanceLevel2, 2)]
    [TestCase(3, ItemOptionChanceLevel3, 3)]
    public async ValueTask ItemOptionGetsLevelOfRolledBranchAsync(int roll, int expectedChance, int expectedLevel)
    {
        var randomizer = new ScriptedRandomizer()
            .EnqueueIntegers(roll)
            .EnqueueBooleans(true, true, true);
        var (player, item) = await CreateItemAsync(CreateWingsWithItemOption()).ConfigureAwait(false);

        CreateHandler(randomizer).AddItemOption(item, player);

        var link = item.ItemOptions.Single();
        Assert.That(link.Level, Is.EqualTo(expectedLevel));
        Assert.That(link.ItemOption!.Number, Is.EqualTo(3));
        Assert.That(randomizer.PercentChances, Is.EqualTo(new[] { expectedChance, 40 }));
    }

    /// <summary>
    /// A failed item option chance adds no option.
    /// </summary>
    /// <param name="roll">The rolled value between 0 and 3.</param>
    /// <param name="expectedChance">The expected chance of the item option.</param>
    /// <returns>The task.</returns>
    [TestCase(1, ItemOptionChanceLevel1)]
    [TestCase(2, ItemOptionChanceLevel2)]
    [TestCase(3, ItemOptionChanceLevel3)]
    public async ValueTask FailedItemOptionChanceAddsNoOptionAsync(int roll, int expectedChance)
    {
        var randomizer = new ScriptedRandomizer()
            .EnqueueIntegers(roll)
            .EnqueueBooleans(false);
        var (player, item) = await CreateItemAsync(CreateWingsWithItemOption()).ConfigureAwait(false);

        CreateHandler(randomizer).AddItemOption(item, player);

        Assert.That(item.ItemOptions, Is.Empty);
        Assert.That(randomizer.PercentChances, Is.EqualTo(new[] { expectedChance }));
    }

    /// <summary>
    /// The item option is looked up by its number within the only option definition of the wings.
    /// </summary>
    /// <param name="additionalDamage">Whether the first roll selected the additional damage options.</param>
    /// <param name="secondChancePassed">Whether the second chance passed.</param>
    /// <param name="expectedSecondChance">The expected chance of the second roll.</param>
    /// <param name="expectedNumber">The expected number of the resulting option.</param>
    /// <returns>The task.</returns>
    [TestCase(true, true, 40, 3)]
    [TestCase(true, false, 40, 0)]
    [TestCase(false, true, 30, 2)]
    [TestCase(false, false, 30, 0)]
    public async ValueTask ItemOptionIsSelectedByItsNumberAsync(bool additionalDamage, bool secondChancePassed, int expectedSecondChance, int expectedNumber)
    {
        var randomizer = new ScriptedRandomizer()
            .EnqueueIntegers(1)
            .EnqueueBooleans(true, additionalDamage, secondChancePassed);
        var (player, item) = await CreateItemAsync(CreateWingsWithItemOption()).ConfigureAwait(false);

        CreateHandler(randomizer).AddItemOption(item, player);

        var link = item.ItemOptions.Single();
        Assert.That(link.ItemOption!.Number, Is.EqualTo(expectedNumber));
        Assert.That(randomizer.PercentChances, Is.EqualTo(new[] { ItemOptionChanceLevel1, expectedSecondChance }));
    }

    /// <summary>
    /// Each roll <c>0</c> to <c>3</c> selects its wing option, when the chance passes.
    /// </summary>
    /// <param name="roll">The rolled value between 0 and 3.</param>
    /// <param name="expectedChance">The expected chance of the wing option.</param>
    /// <param name="expectedType">The expected index of the wing option in the definition.</param>
    /// <returns>The task.</returns>
    [TestCase(0, 4, 0)]
    [TestCase(1, 2, 1)]
    [TestCase(2, 7, 2)]
    [TestCase(3, 7, 3)]
    public async ValueTask WingOptionIsSelectedByRolledTypeAsync(int roll, int expectedChance, int expectedType)
    {
        var randomizer = new ScriptedRandomizer()
            .EnqueueIntegers(roll)
            .EnqueueBooleans(true);
        var (player, item) = await CreateItemAsync(CreateWingsWithWingOptions()).ConfigureAwait(false);

        CreateHandler(randomizer).AddExcellentOption(item, player);

        var link = item.ItemOptions.Single();
        Assert.That(link.ItemOption!.Number, Is.EqualTo(10 + expectedType));
        Assert.That(randomizer.PercentChances, Is.EqualTo(new[] { expectedChance }));
    }

    /// <summary>
    /// A failed wing option chance adds no wing option.
    /// </summary>
    /// <param name="roll">The rolled value between 0 and 3.</param>
    /// <param name="expectedChance">The expected chance of the wing option.</param>
    /// <returns>The task.</returns>
    [TestCase(0, 4)]
    [TestCase(1, 2)]
    [TestCase(2, 7)]
    [TestCase(3, 7)]
    public async ValueTask FailedWingOptionChanceAddsNoWingOptionAsync(int roll, int expectedChance)
    {
        var randomizer = new ScriptedRandomizer()
            .EnqueueIntegers(roll)
            .EnqueueBooleans(false);
        var (player, item) = await CreateItemAsync(CreateWingsWithWingOptions()).ConfigureAwait(false);

        CreateHandler(randomizer).AddExcellentOption(item, player);

        Assert.That(item.ItemOptions, Is.Empty);
        Assert.That(randomizer.PercentChances, Is.EqualTo(new[] { expectedChance }));
    }

    private static TestThirdWingsCrafting CreateHandler(IRandomizer randomizer)
    {
        return new TestThirdWingsCrafting(new Persistence.BasicModel.SimpleCraftingSettings(), randomizer);
    }

    private static async ValueTask<(Player Player, Item Item)> CreateItemAsync(ItemDefinition wings)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var item = player.PersistenceContext.CreateNew<Item>();
        item.Definition = wings;
        return (player, item);
    }

    /// <summary>
    /// Creates wings with the item options like the ones of the season 6 data: one definition with three possible options.
    /// </summary>
    private static ItemDefinition CreateWingsWithItemOption()
    {
        var options = new Persistence.BasicModel.ItemOptionDefinition();
        foreach (var number in new[] { 2, 0, 3 })
        {
            options.PossibleOptions.Add(new Persistence.BasicModel.IncreasableItemOption { Number = number, OptionType = ItemOptionTypes.Option });
        }

        var wings = new Persistence.BasicModel.ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        wings.PossibleItemOptions.Add(options);
        return wings;
    }

    /// <summary>
    /// Creates wings with four wing options, whose numbers identify their position.
    /// </summary>
    private static ItemDefinition CreateWingsWithWingOptions()
    {
        var options = new Persistence.BasicModel.ItemOptionDefinition();
        for (var number = 10; number < 14; number++)
        {
            options.PossibleOptions.Add(new Persistence.BasicModel.IncreasableItemOption { Number = number, OptionType = ItemOptionTypes.Wing });
        }

        var wings = new Persistence.BasicModel.ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        wings.PossibleItemOptions.Add(options);
        return wings;
    }

    /// <summary>
    /// A <see cref="ThirdWingsCrafting"/> which exposes its random option methods for the tests.
    /// </summary>
    private sealed class TestThirdWingsCrafting(SimpleCraftingSettings settings, IRandomizer randomizer)
        : ThirdWingsCrafting(settings, randomizer)
    {
        public void AddItemOption(Item resultItem, Player player)
        {
            this.AddRandomItemOption(resultItem, player, 100);
        }

        public void AddExcellentOption(Item resultItem, Player player)
        {
            this.AddRandomExcellentOptions(resultItem, player);
        }
    }
}
