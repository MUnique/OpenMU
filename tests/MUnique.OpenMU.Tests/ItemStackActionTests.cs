// <copyright file="ItemStackActionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Tests the <see cref="ItemStackAction"/>.
/// </summary>
[TestFixture]
public class ItemStackActionTests
{
    private const byte StackSlot = 12;
    private const int Fee = 1_000_000;

    /// <summary>
    /// Verifies that the fee isn't charged when the inventory has no space for the dismantled jewels.
    /// </summary>
    [Test]
    public async Task DismantlingWithoutSpaceIsFreeAsync()
    {
        var (player, stack, single) = await CreatePlayerWithStackAsync().ConfigureAwait(false);
        player.Money = Fee;
        foreach (var slot in player.Inventory!.FreeSlots.Skip(9).ToList())
        {
            await player.Inventory.AddItemAsync(slot, CreateItem(single)).ConfigureAwait(false);
        }

        await new ItemStackAction().UnstackItemsAsync(player, 0, StackSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(Fee));
        Assert.That(player.Inventory.GetItem(StackSlot), Is.SameAs(stack));
    }

    /// <summary>
    /// Verifies that nothing is dismantled when the player can't pay the fee.
    /// </summary>
    [Test]
    public async Task DismantlingWithoutMoneyIsRefusedAsync()
    {
        var (player, stack, _) = await CreatePlayerWithStackAsync().ConfigureAwait(false);
        player.Money = Fee - 1;

        await new ItemStackAction().UnstackItemsAsync(player, 0, StackSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(Fee - 1));
        Assert.That(player.Inventory!.Items.Single(), Is.SameAs(stack));
    }

    /// <summary>
    /// Verifies that the fee is charged when the stack is dismantled into its jewels.
    /// </summary>
    [Test]
    public async Task DismantlingCostsTheFeeAsync()
    {
        var (player, stack, single) = await CreatePlayerWithStackAsync().ConfigureAwait(false);
        player.Money = Fee + 1;

        await new ItemStackAction().UnstackItemsAsync(player, 0, StackSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(1));
        Assert.That(player.Inventory!.Items, Does.Not.Contain(stack));
        Assert.That(player.Inventory.Items.Count(item => item.Definition == single), Is.EqualTo(10));
    }

    /// <summary>
    /// Verifies that the fees of the jewel mix are used, and that the fee for combining depends on the stack size.
    /// </summary>
    [Test]
    public async Task ConfiguredFeesAreUsedAsync()
    {
        var (player, stack, single) = await CreatePlayerWithStackAsync().ConfigureAwait(false);
        var mix = player.GameContext.Configuration.JewelMixes.Single();
        mix.DismantleFee = 5;
        mix.CombineFeePerTenJewels = 7;
        player.Money = 100;

        await new ItemStackAction().UnstackItemsAsync(player, 0, StackSlot).ConfigureAwait(false);
        Assert.That(player.Money, Is.EqualTo(95));
        Assert.That(player.Inventory!.Items, Does.Not.Contain(stack));

        await new ItemStackAction().StackItemsAsync(player, 0, 10).ConfigureAwait(false);
        Assert.That(player.Money, Is.EqualTo(88));
        Assert.That(player.Inventory.Items.Any(item => item.Definition == single), Is.False);
    }

    /// <summary>
    /// Verifies the default fees.
    /// </summary>
    [Test]
    public void DefaultFees()
    {
        Assert.That(new JewelMix().CombineFeePerTenJewels, Is.EqualTo(500_000));
        Assert.That(new JewelMix().DismantleFee, Is.EqualTo(Fee));
    }

    private static async ValueTask<(Player Player, Item Stack, ItemDefinition Single)> CreatePlayerWithStackAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var single = new ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        var mixed = new ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        var mix = new JewelMix { Number = 0, SingleJewel = single, MixedJewel = mixed };
        Mock.Get(player.GameContext.Configuration).Setup(c => c.JewelMixes).Returns(new List<JewelMix> { mix });
        player.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        player.OpenedNpc = new Mock<NonPlayerCharacter>(new MonsterSpawnArea(), new MonsterDefinition { NpcWindow = NpcWindow.Lahap }, player.CurrentMap!).Object;

        var stack = CreateItem(mixed);
        await player.Inventory!.AddItemAsync(StackSlot, stack).ConfigureAwait(false);
        return (player, stack, single);
    }

    private static Item CreateItem(ItemDefinition definition)
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        item.Object.Definition = definition;
        item.Object.Durability = 1;
        return item.Object;
    }
}
