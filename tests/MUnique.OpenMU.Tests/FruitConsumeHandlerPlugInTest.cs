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
