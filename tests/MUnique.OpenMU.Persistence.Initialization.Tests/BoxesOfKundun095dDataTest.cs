// <copyright file="BoxesOfKundun095dDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the Boxes of Kundun of the 0.95d data, which the Golden Titan drops.
/// </summary>
[TestFixture]
internal class BoxesOfKundun095dDataTest
{
    private const short GoldenTitanNumber = 53;

    /// <summary>
    /// Tests that every level of the Box of Luck which a monster drops has drops, like the Box of Kundun +2 of the Golden Titan.
    /// </summary>
    [Test]
    public async Task DroppedBoxesHaveContentsAsync()
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync().ConfigureAwait(false);
        using (context)
        {
            AssertDroppedBoxesHaveContents(gameConfiguration);
        }
    }

    /// <summary>
    /// Tests that the update adds the Boxes of Kundun to a configuration which was created before they existed,
    /// and that applying it again changes nothing.
    /// </summary>
    [Test]
    public async Task UpdateAddsBoxesOfKundunAsync()
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync().ConfigureAwait(false);
        using (context)
        {
            var box = GetBox(gameConfiguration);
            var expectedDropCount = box.DropItems.Count;
            foreach (var drop in box.DropItems.Where(drop => drop.SourceItemLevel > 0).ToList())
            {
                box.DropItems.Remove(drop);
            }

            box.MaximumItemLevel = 1;

            var update = new AddBoxesOfKundunUpdatePlugIn095D();
            await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
            AssertDroppedBoxesHaveContents(gameConfiguration);
            Assert.That(box.DropItems, Has.Count.EqualTo(expectedDropCount));

            await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
            Assert.That(box.DropItems, Has.Count.EqualTo(expectedDropCount));
        }
    }

    private static void AssertDroppedBoxesHaveContents(GameConfiguration gameConfiguration)
    {
        var box = GetBox(gameConfiguration);
        var droppedLevels = gameConfiguration.Monsters
            .SelectMany(m => m.DropItemGroups)
            .Where(group => group.PossibleItems.Contains(box))
            .Select(group => group.ItemLevel ?? (byte)0)
            .Distinct()
            .ToList();
        var goldenTitan = gameConfiguration.Monsters.Single(m => m.Number == GoldenTitanNumber);
        Assert.That(goldenTitan.DropItemGroups.Where(group => group.PossibleItems.Contains(box)).Select(group => group.ItemLevel), Is.EquivalentTo(new byte?[] { 9 }));
        foreach (var level in droppedLevels)
        {
            Assert.That(level, Is.LessThanOrEqualTo(box.MaximumItemLevel), $"level {level}");
            var contents = box.DropItems.Where(drop => drop.SourceItemLevel == level && drop.ItemType != SpecialItemType.Money);
            Assert.That(contents.SelectMany(drop => drop.PossibleItems), Is.Not.Empty, $"level {level}");
        }
    }

    private static ItemDefinition GetBox(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Items.Single(item => item is { Group: 14, Number: 11 });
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
