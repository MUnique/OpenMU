// <copyright file="InitialItemsPlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests for the <see cref="InitialItemsPlugIn"/>.
/// </summary>
[TestFixture]
public class InitialItemsPlugInTest
{
    private const byte DarkKnightNumber = 4;
    private const byte FairyElfNumber = 8;

    private IContext _context = null!;
    private GameConfiguration _gameConfiguration = null!;
    private Account _account = null!;
    private ItemDefinition _axe = null!;
    private ItemDefinition _potion = null!;

    /// <summary>
    /// Sets up a game configuration with two character classes and two items.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._context = new InMemoryPersistenceContextProvider().CreateNewContext();
        this._gameConfiguration = this._context.CreateNew<GameConfiguration>();
        this.AddCharacterClass(DarkKnightNumber);
        this.AddCharacterClass(FairyElfNumber);
        this._axe = this.AddItemDefinition(group: 1, number: 0, width: 1, height: 3, durability: 20);
        this._potion = this.AddItemDefinition(group: 14, number: 3, width: 1, height: 1, durability: 1);
        this._account = this._context.CreateNew<Account>();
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
    /// Tests that an item of a character class is only added to characters of this class, at the configured slot and level.
    /// </summary>
    [Test]
    public void ItemOfCharacterClassIsAddedToThisClassOnly()
    {
        var plugIn = this.CreatePlugIn(new InitialItem { CharacterClass = this.GetClass(DarkKnightNumber), Item = this._axe, ItemSlot = 0, Level = 3 });
        var knight = this.CreateCharacter(DarkKnightNumber);
        var elf = this.CreateCharacter(FairyElfNumber);

        this.Invoke(plugIn, knight);
        this.Invoke(plugIn, elf);

        var axe = knight.Inventory!.Items.Single();
        Assert.That(axe.Definition, Is.SameAs(this._axe));
        Assert.That(axe.ItemSlot, Is.EqualTo(0));
        Assert.That(axe.Level, Is.EqualTo(3));
        Assert.That(elf.Inventory!.Items, Is.Empty);
    }

    /// <summary>
    /// Tests that an item with a duration expires after this duration, counted from the creation of the character,
    /// and that an item without duration doesn't expire.
    /// </summary>
    [Test]
    public void ItemWithDurationExpires()
    {
        this.MakeEquippable(this._axe);
        var plugIn = this.CreatePlugIn(
            new InitialItem { Item = this._axe, ItemSlot = 0, Duration = TimeSpan.FromDays(7) },
            new InitialItem { Item = this._potion });
        var knight = this.CreateCharacter(DarkKnightNumber);

        var before = DateTime.UtcNow;
        this.Invoke(plugIn, knight);
        var after = DateTime.UtcNow;

        var axe = knight.Inventory!.Items.Single(i => i.Definition == this._axe);
        var potion = knight.Inventory.Items.Single(i => i.Definition == this._potion);
        Assert.That(axe.ExpiresAt, Is.InRange(before + TimeSpan.FromDays(7), after + TimeSpan.FromDays(7)));
        Assert.That(potion.ExpiresAt, Is.Null);
    }

    /// <summary>
    /// Tests that the duration of an item which can't expire, like in the cash shop, is ignored:
    /// the item is given without expiration.
    /// </summary>
    [Test]
    public void DurationOfItemWhichCantExpireIsIgnored()
    {
        var plugIn = this.CreatePlugIn(new InitialItem { Item = this._potion, Duration = TimeSpan.FromDays(7) });
        var knight = this.CreateCharacter(DarkKnightNumber);

        this.Invoke(plugIn, knight);

        Assert.That(knight.Inventory!.Items.Single().ExpiresAt, Is.Null);
    }

    /// <summary>
    /// Tests that items without class and slot are added to every class, each at the next free place of the inventory,
    /// with the configured durability.
    /// </summary>
    [Test]
    public void ItemsWithoutClassAndSlotAreAddedToFreePlaces()
    {
        var plugIn = this.CreatePlugIn(
            new InitialItem { Item = this._potion, Durability = 3 },
            new InitialItem { Item = this._potion, Durability = 5 });
        var elf = this.CreateCharacter(FairyElfNumber);

        this.Invoke(plugIn, elf);

        var potions = elf.Inventory!.Items.OrderBy(i => i.ItemSlot).ToList();
        Assert.That(potions.Select(p => p.ItemSlot), Is.EqualTo(new[] { InventoryConstants.EquippableSlotsCount, InventoryConstants.EquippableSlotsCount + 1 }));
        Assert.That(potions.Select(p => p.Durability), Is.EqualTo(new[] { 3.0, 5.0 }));
    }

    /// <summary>
    /// Tests that an item without slot doesn't take the place of an item with a slot which is configured after it.
    /// </summary>
    [Test]
    public void ItemWithoutSlotDoesntTakeConfiguredSlot()
    {
        var plugIn = this.CreatePlugIn(
            new InitialItem { Item = this._potion, Durability = 3 },
            new InitialItem { Item = this._potion, Durability = 5, ItemSlot = InventoryConstants.EquippableSlotsCount });
        var elf = this.CreateCharacter(FairyElfNumber);

        this.Invoke(plugIn, elf);

        var potions = elf.Inventory!.Items.OrderBy(i => i.ItemSlot).ToList();
        Assert.That(potions.Select(p => p.Durability), Is.EqualTo(new[] { 5.0, 3.0 }));
    }

    /// <summary>
    /// Tests that an item for an occupied slot, and an item with options its definition doesn't have, are skipped.
    /// </summary>
    [Test]
    public void ItemsForOccupiedSlotOrWithInvalidOptionsAreSkipped()
    {
        var plugIn = this.CreatePlugIn(
            new InitialItem { Item = this._axe, ItemSlot = 0 },
            new InitialItem { Item = this._potion, ItemSlot = 0 },
            new InitialItem { Item = this._axe, Luck = true });
        var knight = this.CreateCharacter(DarkKnightNumber);

        this.Invoke(plugIn, knight);

        Assert.That(knight.Inventory!.Items.Single().Definition, Is.SameAs(this._axe));
    }

    /// <summary>
    /// Tests that the default configuration adds nothing.
    /// </summary>
    [Test]
    public void DefaultConfigurationAddsNothing()
    {
        var plugIn = new InitialItemsPlugIn();
        plugIn.Configuration = (InitialItemsConfiguration)plugIn.CreateDefaultConfig();
        var knight = this.CreateCharacter(DarkKnightNumber);

        this.Invoke(plugIn, knight);

        Assert.That(knight.Inventory!.Items, Is.Empty);
    }

    private void MakeEquippable(ItemDefinition definition)
    {
        var slotType = this._context.CreateNew<ItemSlotType>();
        slotType.ItemSlots.Add(0);
        definition.ItemSlot = slotType;
    }

    private InitialItemsPlugIn CreatePlugIn(params InitialItem[] items)
    {
        return new InitialItemsPlugIn { Configuration = new InitialItemsConfiguration { Items = items.ToList() } };
    }

    private void Invoke(InitialItemsPlugIn plugIn, Character character)
    {
        plugIn.CharacterCreated(this._account, character, this._context, this._gameConfiguration, NullLogger.Instance);
    }

    private CharacterClass GetClass(byte number) => this._gameConfiguration.CharacterClasses.Single(c => c.Number == number);

    private Character CreateCharacter(byte characterClassNumber)
    {
        var character = this._context.CreateNew<Character>();
        character.CharacterClass = this.GetClass(characterClassNumber);
        character.Inventory = this._context.CreateNew<ItemStorage>();
        this._account.Characters.Add(character);
        return character;
    }

    private void AddCharacterClass(byte number)
    {
        var characterClass = this._context.CreateNew<CharacterClass>();
        characterClass.Number = number;
        this._gameConfiguration.CharacterClasses.Add(characterClass);
    }

    private ItemDefinition AddItemDefinition(byte group, short number, byte width, byte height, byte durability)
    {
        var itemDefinition = this._context.CreateNew<ItemDefinition>();
        itemDefinition.Group = group;
        itemDefinition.Number = number;
        itemDefinition.Width = width;
        itemDefinition.Height = height;
        itemDefinition.Durability = durability;
        itemDefinition.MaximumItemLevel = 15;
        this._gameConfiguration.Items.Add(itemDefinition);
        return itemDefinition;
    }
}
