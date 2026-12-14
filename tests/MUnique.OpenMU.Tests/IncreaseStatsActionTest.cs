// <copyright file="IncreaseStatsActionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Character;

/// <summary>
/// Tests the <see cref="IncreaseStatsAction"/> with a maximum value of the stat.
/// </summary>
[TestFixture]
public class IncreaseStatsActionTest
{
    private const float MaximumStrength = 100;

    /// <summary>
    /// Tests that a stat is increased up to its maximum value, and only the used points are taken.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async ValueTask IncreasesUpToTheMaximumAsync()
    {
        var player = await CreatePlayerAsync(95, 10).ConfigureAwait(false);

        await new IncreaseStatsAction().IncreaseStatsAsync(player, Stats.BaseStrength, 10).ConfigureAwait(false);

        Assert.That(player.Attributes![Stats.BaseStrength], Is.EqualTo(MaximumStrength));
        Assert.That(player.SelectedCharacter!.LevelUpPoints, Is.EqualTo(5));
    }

    /// <summary>
    /// Tests that a stat which is already above a maximum which was lowered later isn't increased,
    /// and no points are taken.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async ValueTask DoesNotIncreaseAStatAboveTheMaximumAsync()
    {
        var player = await CreatePlayerAsync(120, 10).ConfigureAwait(false);

        await new IncreaseStatsAction().IncreaseStatsAsync(player, Stats.BaseStrength, 1).ConfigureAwait(false);

        Assert.That(player.Attributes![Stats.BaseStrength], Is.EqualTo(120));
        Assert.That(player.SelectedCharacter!.LevelUpPoints, Is.EqualTo(10));
    }

    private static async ValueTask<Player> CreatePlayerAsync(float strength, int levelUpPoints)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var character = player.SelectedCharacter!;

        // A copy of the definition, so that the maximum doesn't change the shared Stats.BaseStrength of other tests.
        var limitedStrength = new AttributeDefinition(Stats.BaseStrength.Id, "Base Strength", "The base strength of the character.")
        {
            MaximumValue = MaximumStrength,
        };
        character.CharacterClass!.StatAttributes.Single(a => a.Attribute == Stats.BaseStrength).Attribute = limitedStrength;
        character.LevelUpPoints = levelUpPoints;
        player.Attributes![Stats.BaseStrength] = strength;
        return player;
    }
}
