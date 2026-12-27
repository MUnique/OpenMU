// <copyright file="FruitConsumeHandlerPlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;

/// <summary>
/// Tests the <see cref="FruitConsumeHandlerPlugIn"/>.
/// </summary>
[TestFixture]
public class FruitConsumeHandlerPlugInTest
{
    private const byte FruitSlot = 12;

    /// <summary>
    /// The item level of the fruit of strength.
    /// </summary>
    private const byte StrengthFruitLevel = 3;

    private const float MaximumStrength = 100;

    /// <summary>
    /// Tests that the points which a fruit removes are returned as level up points, like the client shows it.
    /// The first ten removed points always succeed.
    /// </summary>
    [Test]
    public async Task RemovedPointsAreReturnedAsLevelUpPointsAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.Level] = 100;
        player.Attributes[Stats.BaseStrength] = 100;
        var fruit = new Item
        {
            Definition = new ItemDefinition { Group = 13, Number = 15, Width = 1, Height = 1, Durability = 1 },
            Durability = 1,
            Level = StrengthFruitLevel,
            ItemSlot = FruitSlot,
        };
        await player.Inventory!.AddItemAsync(FruitSlot, fruit).ConfigureAwait(false);

        var consumed = await new FruitConsumeHandlerPlugIn().ConsumeItemAsync(player, fruit, null, FruitUsage.RemovePoints).ConfigureAwait(false);

        var removedPoints = 100 - (int)player.Attributes[Stats.BaseStrength];
        Assert.That(consumed, Is.True);
        Assert.That(removedPoints, Is.InRange(1, 9));
        Assert.That(player.SelectedCharacter!.UsedNegFruitPoints, Is.EqualTo(removedPoints));
        Assert.That(player.SelectedCharacter.LevelUpPoints, Is.EqualTo(removedPoints));
    }

    /// <summary>
    /// Tests that a fruit isn't used up on a stat which is at its maximum, and its allowance isn't spent.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async ValueTask FruitIsNotConsumedAtTheMaximumAsync()
    {
        var (player, fruit) = await CreatePlayerWithFruitAsync(MaximumStrength).ConfigureAwait(false);

        var consumed = await new FruitConsumeHandlerPlugIn().ConsumeItemAsync(player, fruit, null, FruitUsage.AddPoints).ConfigureAwait(false);

        Assert.That(consumed, Is.False);
        Assert.That(player.Inventory!.GetItem(FruitSlot), Is.SameAs(fruit));
        Assert.That(player.Attributes![Stats.BaseStrength], Is.EqualTo(MaximumStrength));
        Assert.That(player.SelectedCharacter!.UsedFruitPoints, Is.Zero);
    }

    /// <summary>
    /// Tests that a fruit adds at most the points up to the maximum, and only those are charged.
    /// The first ten added points always succeed.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async ValueTask FruitAddsOnlyUpToTheMaximumAsync()
    {
        var (player, fruit) = await CreatePlayerWithFruitAsync(MaximumStrength - 1).ConfigureAwait(false);

        var consumed = await new FruitConsumeHandlerPlugIn().ConsumeItemAsync(player, fruit, null, FruitUsage.AddPoints).ConfigureAwait(false);

        Assert.That(consumed, Is.True);
        Assert.That(player.Attributes![Stats.BaseStrength], Is.EqualTo(MaximumStrength));
        Assert.That(player.SelectedCharacter!.UsedFruitPoints, Is.EqualTo(1));
    }

    /// <summary>
    /// Tests the default success rates of a character with 100 possible fruit points. The first ten points always succeed.
    /// </summary>
    /// <param name="usedPoints">The used points.</param>
    /// <param name="expected">The expected success rate.</param>
    [TestCase(0, 100)]
    [TestCase(10, 100)]
    [TestCase(11, 90)]
    [TestCase(19, 90)]
    [TestCase(20, 80)]
    [TestCase(39, 80)]
    [TestCase(40, 70)]
    [TestCase(59, 70)]
    [TestCase(60, 60)]
    [TestCase(89, 60)]
    [TestCase(90, 50)]
    public void DefaultSuccessRates(int usedPoints, int expected)
    {
        Assert.That(new FruitConsumeHandlerConfiguration().GetSuccessPercent(usedPoints, 100), Is.EqualTo(expected));
    }

    /// <summary>
    /// Tests the default chances of the points, each in 101 parts.
    /// </summary>
    [Test]
    public void DefaultPointChances()
    {
        var configuration = new FruitConsumeHandlerConfiguration();

        Assert.That(CountPoints(configuration.AddedPoints), Is.EqualTo(new Dictionary<byte, int> { [1] = 70, [2] = 25, [3] = 6 }));
        Assert.That(CountPoints(configuration.RemovedPoints), Is.EqualTo(new Dictionary<byte, int> { [1] = 50, [3] = 25, [5] = 16, [7] = 7, [9] = 3 }));
    }

    /// <summary>
    /// Tests that a configuration without possible points still adds one point.
    /// </summary>
    [Test]
    public void NoPossiblePointsResultInOnePoint()
    {
        Assert.That(FruitConsumeHandlerConfiguration.SelectPoints([], _ => 0), Is.EqualTo(1));
        Assert.That(FruitConsumeHandlerConfiguration.SelectPoints([new() { Points = 5, Weight = 0 }], _ => 0), Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that the configured level and points are used.
    /// </summary>
    /// <param name="minimumLevel">The configured minimum level. The character has level 100.</param>
    /// <param name="expectedPoints">The expected number of added points.</param>
    /// <returns>The async task.</returns>
    [TestCase(100, 4)]
    [TestCase(101, 0)]
    public async ValueTask ConfigurationIsUsedAsync(int minimumLevel, int expectedPoints)
    {
        var (player, fruit) = await CreatePlayerWithFruitAsync(50).ConfigureAwait(false);
        var plugIn = new FruitConsumeHandlerPlugIn
        {
            Configuration = new FruitConsumeHandlerConfiguration { MinimumLevel = minimumLevel, AddedPoints = [new() { Points = 4, Weight = 1 }] },
        };

        var consumed = await plugIn.ConsumeItemAsync(player, fruit, null, FruitUsage.AddPoints).ConfigureAwait(false);

        Assert.That(consumed, Is.EqualTo(expectedPoints > 0));
        Assert.That(player.Attributes![Stats.BaseStrength], Is.EqualTo(50 + expectedPoints));
    }

    private static Dictionary<byte, int> CountPoints(ICollection<FruitConsumeHandlerConfiguration.PointsChance> chances)
    {
        return Enumerable.Range(0, chances.Sum(c => c.Weight))
            .GroupBy(random => FruitConsumeHandlerConfiguration.SelectPoints(chances, _ => random))
            .ToDictionary(group => group.Key, group => group.Count());
    }

    private static async ValueTask<(Player Player, Item Fruit)> CreatePlayerWithFruitAsync(float strength)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);

        // A copy of the definition, so that the maximum doesn't change the shared Stats.BaseStrength of other tests.
        var limitedStrength = new AttributeDefinition(Stats.BaseStrength.Id, "Base Strength", "The base strength of the character.")
        {
            MaximumValue = MaximumStrength,
        };
        player.SelectedCharacter!.CharacterClass!.StatAttributes.Single(a => a.Attribute == Stats.BaseStrength).Attribute = limitedStrength;
        player.Attributes![Stats.Level] = 100;
        player.Attributes[Stats.BaseStrength] = strength;
        var fruit = new Item
        {
            Definition = new ItemDefinition { Group = 13, Number = 15, Width = 1, Height = 1, Durability = 1 },
            Durability = 1,
            Level = StrengthFruitLevel,
            ItemSlot = FruitSlot,
        };
        await player.Inventory!.AddItemAsync(FruitSlot, fruit).ConfigureAwait(false);
        return (player, fruit);
    }
}
