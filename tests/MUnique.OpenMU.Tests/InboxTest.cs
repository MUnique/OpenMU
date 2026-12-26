// <copyright file="InboxTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Globalization;
using Moq;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Inbox;
using MUnique.OpenMU.GameLogic.PlayerActions.Character;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Tests the inbox and the chat command which moves its content to the inventory.
/// </summary>
[TestFixture]
public class InboxTest
{
    /// <summary>The cells of an inventory without extensions.</summary>
    private const int InventoryCells = 64;

    private const int MaximumMoney = 1_000_000;

    private Player _player = null!;

    /// <summary>
    /// Creates a player in the game with an empty inbox.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        gameContext.Configuration.MaximumInventoryMoney = MaximumMoney;
        this._player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var character = PlayerTestHelper.CreateCharacter(gameContext);
        character.Id = Guid.NewGuid();
        await PlayerTestHelper.EnterWorldAsync(this._player, character).ConfigureAwait(false);
        await this._player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that an entry is moved by its number, also when it's written as in the list, and that the others stay.
    /// </summary>
    /// <param name="argument">The argument of the command.</param>
    [TestCase("2")]
    [TestCase("#2")]
    public async Task ClaimsEntryByNumberAsync(string argument)
    {
        var first = await this.AddEntryAsync(1, 0, "Sword").ConfigureAwait(false);
        var second = await this.AddEntryAsync(2, 500, "Axe", "Bow").ConfigureAwait(false);

        await this.ClaimAsync(argument).ConfigureAwait(false);

        Assert.That(this.GetInventoryNames(), Is.EquivalentTo(new[] { "Axe", "Bow" }));
        Assert.That(this._player.Money, Is.EqualTo(500));
        Assert.That(second.ClaimedAt, Is.Not.Null);
        Assert.That(second.Attachments, Is.Null);
        Assert.That(first.ClaimedAt, Is.Null);
        this.VerifyMessage("Taken from #2: Axe, Bow, 500 Zen.");
        Mock.Get(this._player.ViewPlugIns.GetPlugIn<IItemAppearPlugIn>()!).Verify(p => p.ItemAppearAsync(It.IsAny<Item>()), Times.Exactly(2));
    }

    /// <summary>
    /// Tests that an entry can't be claimed twice, and that its number isn't used again.
    /// </summary>
    [Test]
    public async Task ClaimedEntryIsGoneButKeepsItsNumberAsync()
    {
        await this.AddEntryAsync(1, 0, "Sword").ConfigureAwait(false);
        await this.ClaimAsync("1").ConfigureAwait(false);
        await this.ClaimAsync("1").ConfigureAwait(false);

        Assert.That(this.GetInventoryNames(), Is.EqualTo(new[] { "Sword" }));
        this.VerifyMessage("There is no #1 in your inbox.");
        Assert.That(await this._player.PersistenceContext.GetNextInboxNumberAsync(this._player.SelectedCharacter!.Id).ConfigureAwait(false), Is.EqualTo(2));
        Assert.That(await this._player.PersistenceContext.GetInboxEntryNumberAsync("test:1").ConfigureAwait(false), Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that all entries are moved as far as they fit, and that the rest can be claimed later.
    /// </summary>
    [Test]
    public async Task ClaimingAllLeavesWhatDoesNotFitAsync()
    {
        await this.FillInventoryAsync(InventoryCells - 2).ConfigureAwait(false);
        var first = await this.AddEntryAsync(1, 0, "Sword").ConfigureAwait(false);
        var second = await this.AddEntryAsync(2, MaximumMoney + 1, "Axe", "Bow").ConfigureAwait(false);

        await this.ClaimAsync("ALL").ConfigureAwait(false);

        Assert.That(this.GetInventoryNames(), Is.EquivalentTo(new[] { "Sword", "Axe" }));
        Assert.That(first.ClaimedAt, Is.Not.Null);
        Assert.That(second.ClaimedAt, Is.Null);
        Assert.That(second.Attachments!.Items.Select(item => item.Definition!.Name.ToString()), Is.EqualTo(new[] { "Bow" }));
        Assert.That((this._player.Money, second.Attachments.Money), Is.EqualTo((0, MaximumMoney + 1)));
        this.VerifyMessage("No space in your inventory. This stays in your inbox as #2: Bow, 1,000,001 Zen.");

        await this._player.Inventory!.RemoveItemAsync(this._player.Inventory.Items.First()).ConfigureAwait(false);
        second.Attachments.Money = 1;
        await this.ClaimAsync("2").ConfigureAwait(false);
        Assert.That(this.GetInventoryNames(), Does.Contain("Bow"));
        Assert.That(second.ClaimedAt, Is.Not.Null);
    }

    /// <summary>
    /// Tests that the command without a number only lists what waits.
    /// </summary>
    [Test]
    public async Task ListsEntriesAsync()
    {
        await this.ClaimAsync(null).ConfigureAwait(false);
        this.VerifyMessage("Nothing waits in your inbox.");

        for (var number = 1; number <= 12; number++)
        {
            await this.AddEntryAsync(number, 1000, "Sword").ConfigureAwait(false);
        }

        await this.ClaimAsync(null).ConfigureAwait(false);
        this.VerifyMessage("Gifts in your inbox: 12. Take one with /claim and its number, or everything with /claim all.");
        this.VerifyMessage("#1 Sword, 1,000 Zen, from Admin");
        this.VerifyMessage("... and 2 more.");
        Assert.That(this._player.Inventory!.Items, Is.Empty);
    }

    /// <summary>
    /// Tests that nothing is moved while the inventory is used by something else, e.g. a trade.
    /// </summary>
    [Test]
    public async Task NothingIsClaimedDuringTradeAsync()
    {
        var entry = await this.AddEntryAsync(1, 5, "Sword").ConfigureAwait(false);
        await this._player.PlayerState.TryAdvanceToAsync(PlayerState.TradeRequested).ConfigureAwait(false);

        await this.ClaimAsync("1").ConfigureAwait(false);

        Assert.That(this._player.Inventory!.Items, Is.Empty);
        Assert.That((entry.ClaimedAt, entry.Attachments!.Items.Count), Is.EqualTo(((DateTime?)null, 1)));
        this.VerifyMessage("You can't take anything from your inbox now. Close open windows, e.g. a trade or the vault, and try again.");
    }

    /// <summary>
    /// Tests that nobody can claim the entry of another character.
    /// </summary>
    [Test]
    public async Task EntryOfOtherCharacterIsNotFoundAsync()
    {
        var entry = await this.AddEntryAsync(1, 0, "Sword").ConfigureAwait(false);
        entry.CharacterId = Guid.NewGuid();
        await this.ClaimAsync("1").ConfigureAwait(false);
        await this.ClaimAsync("all").ConfigureAwait(false);
        Assert.That(this._player.Inventory!.Items, Is.Empty);
        Assert.That(entry.ClaimedAt, Is.Null);
    }

    /// <summary>
    /// Tests that an unknown argument explains the command and doesn't move anything.
    /// </summary>
    /// <param name="argument">The argument.</param>
    [TestCase("sword")]
    [TestCase("-1")]
    [TestCase("99999999999")]
    public async Task InvalidArgumentShowsUsageAsync(string argument)
    {
        await this.AddEntryAsync(1, 0, "Sword").ConfigureAwait(false);
        await this.ClaimAsync(argument).ConfigureAwait(false);
        Assert.That(this._player.Inventory!.Items, Is.Empty);
        this.VerifyMessage("Use /claim to list your inbox, /claim 3 to take #3, or /claim all to take everything.");
    }

    /// <summary>
    /// Tests that money stays in the inbox when the sum would exceed the range of the money, which is also the default limit.
    /// </summary>
    [Test]
    public async Task MoneyOverTheRangeStaysAsync()
    {
        this._player.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        this._player.Money = 1_500_000_000;
        var first = await this.AddEntryAsync(1, 1_000_000_000).ConfigureAwait(false);
        var second = await this.AddEntryAsync(2, int.MaxValue - this._player.Money).ConfigureAwait(false);

        await this.ClaimAsync("all").ConfigureAwait(false);

        Assert.That(this._player.Money, Is.EqualTo(int.MaxValue));
        Assert.That((first.ClaimedAt, first.Attachments!.Money), Is.EqualTo(((DateTime?)null, 1_000_000_000)));
        Assert.That(second.ClaimedAt, Is.Not.Null);
    }

    /// <summary>
    /// Tests that a character can't be deleted while something waits in its inbox.
    /// </summary>
    [Test]
    public async Task CharacterWithInboxEntriesIsNotDeletedAsync()
    {
        await this.AddEntryAsync(1, 0, "Sword").ConfigureAwait(false);
        var character = this._player.SelectedCharacter!;
        character.Name = "Receiver";
        Mock.Get(this._player.Account!).Setup(account => account.Characters).Returns([character]);
        this._player.Account!.SecurityCode = "1234567";
        await this._player.PlayerState.TryAdvanceToAsync(PlayerState.CharacterSelection).ConfigureAwait(false);

        await new DeleteCharacterAction().DeleteCharacterAsync(this._player, character.Name, this._player.Account.SecurityCode).ConfigureAwait(false);

        Assert.That(this._player.Account.Characters, Does.Contain(character));
        this.VerifyMessage("Can't delete a character while gifts wait in its inbox. Enter the game with it and take them with /claim first.");
    }

    /// <summary>
    /// Tests that the name of an item contains its level, skill and the kinds of its options.
    /// </summary>
    [Test]
    public void ItemNameContainsLevelAndOptions()
    {
        var luck = new ItemOptionType { Name = "Luck" };
        var item = new TemporaryItem
        {
            Definition = new ItemDefinition { Name = "Dragon Armor", ItemSlot = new ItemSlotType(), Skill = new MUnique.OpenMU.DataModel.Configuration.Skill { Name = "Defense" }, Durability = 50 },
            Level = 13,
            HasSkill = true,
            Durability = 50,
        };
        item.ItemOptions.Add(new ItemOptionLink { ItemOption = new IncreasableItemOption { OptionType = luck } });
        item.ItemOptions.Add(new ItemOptionLink { ItemOption = new IncreasableItemOption { OptionType = luck } });
        Assert.That(item.GetInboxName(CultureInfo.InvariantCulture), Is.EqualTo("Dragon Armor +13 +Defense +Luck"));
    }

    private static ItemDefinition CreateDefinition(string name) => new() { Name = name, Width = 1, Height = 1, Durability = 1 };

    private ValueTask ClaimAsync(string? argument) => new ClaimChatCommandPlugIn().HandleCommandAsync(this._player, $"/claim {argument}".TrimEnd());

    private List<string> GetInventoryNames()
        => this._player.Inventory!.Items.Select(item => item.Definition!.Name.ToString()!).Where(name => name != "Filler").ToList();

    private void VerifyMessage(string message)
        => Mock.Get(this._player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!).Verify(p => p.ShowMessageAsync(message, MessageType.BlueNormal), Times.Once);

    private async Task FillInventoryAsync(int count)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.That(await this._player.Inventory!.AddItemAsync(this.CreateItem("Filler")).ConfigureAwait(false), Is.True);
        }
    }

    private Item CreateItem(string name)
    {
        var item = this._player.PersistenceContext.CreateNew<Item>();
        item.Definition = CreateDefinition(name);
        item.Durability = 1;
        return item;
    }

    private async Task<InboxEntry> AddEntryAsync(int number, int money, params string[] items)
    {
        var context = this._player.PersistenceContext;
        var entry = context.CreateNew<InboxEntry>();
        entry.CharacterId = this._player.SelectedCharacter!.Id;
        entry.Number = number;
        entry.SenderName = "Admin";
        entry.Subject = "Test";
        entry.Reference = $"test:{number}";
        entry.Attachments = context.CreateNew<ItemStorage>();
        entry.Attachments.Money = money;
        foreach (var item in items)
        {
            entry.Attachments.Items.Add(this.CreateItem(item));
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
        return entry;
    }
}
