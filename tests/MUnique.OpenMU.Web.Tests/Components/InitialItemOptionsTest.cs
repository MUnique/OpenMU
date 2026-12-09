// <copyright file="InitialItemOptionsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Components.InitialItems;

/// <summary>
/// Tests for the <see cref="InitialItemOptions"/>.
/// </summary>
[TestFixture]
public class InitialItemOptionsTest
{
    private IContext _context = null!;

    /// <summary>
    /// Creates the persistence context.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._context = new InMemoryPersistenceContextProvider().CreateNewContext();
    }

    /// <summary>
    /// Disposes the persistence context.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        this._context.Dispose();
    }

    /// <summary>
    /// Tests that the excellent options are ordered by their number and only contain the ones which can be selected by a bit.
    /// </summary>
    [Test]
    public void ExcellentOptionsAreOrderedAndSelectable()
    {
        var definition = this.CreateDefinition(excellentNumbers: [3, 1, 2, 9]);

        var numbers = InitialItemOptions.GetExcellentOptions(definition).Select(o => o.Number);

        Assert.That(numbers, Is.EqualTo(new[] { 1, 2, 3 }));
    }

    /// <summary>
    /// Tests that the option levels go up to the highest level dependent option.
    /// </summary>
    [Test]
    public void OptionLevelsGoUpToTheHighestLevel()
    {
        var definition = this.CreateDefinition(optionLevels: 4);

        var levels = InitialItemOptions.GetOptionLevels(definition).Select(l => l.Level);

        Assert.That(levels, Is.EqualTo(new byte[] { 1, 2, 3, 4 }));
        Assert.That(InitialItemOptions.GetFixedOptions(definition), Is.Empty);
    }

    /// <summary>
    /// Tests that the options which don't fit to another item definition are removed, so that the item is valid again.
    /// </summary>
    [Test]
    public void UnfittingOptionsAreRemoved()
    {
        var item = new InitialItem
        {
            Item = this.CreateDefinition(excellentNumbers: [1, 2], optionLevels: 2, hasLuck: false),
            Level = 15,
            Luck = true,
            OptionLevel = 4,
            ExcellentOptions = 0b0111,
            Duration = TimeSpan.FromDays(1),
        };
        Assert.That(InitialItemOptions.IsValid(item), Is.False);

        InitialItemOptions.RemoveUnfittingOptions(item);

        Assert.That(item.Level, Is.EqualTo(11));
        Assert.That(item.Luck, Is.False);
        Assert.That(item.OptionLevel, Is.Zero);
        Assert.That(item.ExcellentOptions, Is.EqualTo(0b0011));
        Assert.That(item.Duration, Is.EqualTo(TimeSpan.Zero), "The item has no slot, so it can't expire.");
        Assert.That(InitialItemOptions.IsValid(item), Is.True);
    }

    /// <summary>
    /// Tests that the duration of an item which isn't equipped is ignored, while the one of an equippable item isn't.
    /// </summary>
    [Test]
    public void DurationIsOnlyKeptForEquippableItems()
    {
        var potion = new InitialItem { Item = this.CreateDefinition(), Duration = TimeSpan.FromDays(1) };
        var ring = new InitialItem { Item = this.CreateDefinition(), Duration = TimeSpan.FromDays(1) };
        ring.Item.ItemSlot = this._context.CreateNew<ItemSlotType>();

        Assert.That(InitialItemOptions.HasIgnoredDuration(potion), Is.True);
        Assert.That(InitialItemOptions.HasIgnoredDuration(ring), Is.False);
    }

    /// <summary>
    /// Tests that the captions of the selected excellent options are returned.
    /// </summary>
    [Test]
    public void SelectedExcellentCaptionsAreReturned()
    {
        var item = new InitialItem { Item = this.CreateDefinition(excellentNumbers: [1, 2, 3]), ExcellentOptions = 0b0101 };

        var captions = InitialItemOptions.GetSelectedExcellentCaptions(item);

        Assert.That(captions, Is.EqualTo(new[] { "#1", "#3" }));
    }

    private ItemDefinition CreateDefinition(int[]? excellentNumbers = null, int optionLevels = 0, bool hasLuck = true)
    {
        var definition = this._context.CreateNew<ItemDefinition>();
        definition.MaximumItemLevel = 11;
        var optionDefinition = this._context.CreateNew<ItemOptionDefinition>();
        definition.PossibleItemOptions.Add(optionDefinition);

        foreach (var number in excellentNumbers ?? [])
        {
            optionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.Excellent, number));
        }

        if (optionLevels > 0)
        {
            var option = this.CreateOption(ItemOptionTypes.Option, 0);
            for (var level = 1; level <= optionLevels; level++)
            {
                var optionOfLevel = this._context.CreateNew<ItemOptionOfLevel>();
                optionOfLevel.Level = level;
                option.LevelDependentOptions.Add(optionOfLevel);
            }

            optionDefinition.PossibleOptions.Add(option);
        }

        if (hasLuck)
        {
            optionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.Luck, 0));
        }

        return definition;
    }

    private IncreasableItemOption CreateOption(ItemOptionType type, int number)
    {
        var option = this._context.CreateNew<IncreasableItemOption>();
        option.OptionType = type;
        option.Number = number;
        return option;
    }
}
