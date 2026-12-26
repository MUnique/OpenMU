// <copyright file="ItemPriceExcellentBonusTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that the prices of excellent items follow the <see cref="GameConfiguration.ExcellentDropLevelBonus"/>.
/// </summary>
[TestFixture]
public class ItemPriceExcellentBonusTest
{
    private const byte DropLevel = 50;
    private const byte ItemSlot = 20;
    private const byte ConfiguredBonus = 40;
    private const int InitialMoney = 10_000_000;

    /// <summary>
    /// Tests that the automatic price of an excellent item uses the configured bonus.
    /// </summary>
    /// <param name="bonus">The configured bonus.</param>
    /// <param name="expectedPrice">The expected price: (drop level + 40) * drop level² / 8 + 100, doubled by the excellent option.</param>
    [TestCase(0, 56_400)]
    [TestCase(10, 90_200)]
    [TestCase(25, 161_900)]
    [TestCase(40, 263_400)]
    public void AutomaticPriceUsesConfiguredBonus(byte bonus, long expectedPrice)
    {
        var calculator = new ItemPriceCalculator(new GameConfiguration { ExcellentDropLevelBonus = bonus });

        Assert.That(calculator.CalculateFinalBuyingPrice(CreateItem(true)), Is.EqualTo(expectedPrice));
    }

    /// <summary>
    /// Tests that the drop level variable of a price formula contains the configured bonus.
    /// </summary>
    /// <param name="bonus">The configured bonus.</param>
    [TestCase(0)]
    [TestCase(10)]
    [TestCase(40)]
    public void FormulaVariableUsesConfiguredBonus(byte bonus)
    {
        var calculator = new ItemPriceCalculator(new GameConfiguration { ExcellentDropLevelBonus = bonus });
        var item = CreateItem(true);
        item.Definition!.PriceDefinition = new BasicModel.ItemPriceDefinition { BasePriceFormula = "dropLevel", Modifiers = ItemPriceModifiers.None };

        Assert.That(calculator.CalculateFinalBuyingPrice(item), Is.EqualTo(DropLevel + bonus));
    }

    /// <summary>
    /// Tests that the bonus doesn't change the price of an item which isn't excellent.
    /// </summary>
    [Test]
    public void NormalItemIgnoresBonus()
    {
        var item = CreateItem(false);
        var defaultPrice = new ItemPriceCalculator(new GameConfiguration()).CalculateFinalBuyingPrice(item);
        var price = new ItemPriceCalculator(new GameConfiguration { ExcellentDropLevelBonus = ConfiguredBonus }).CalculateFinalBuyingPrice(item);

        Assert.That(price, Is.EqualTo(defaultPrice));
    }

    /// <summary>
    /// Tests that a player buys, repairs and sells an excellent item for the prices with the bonus of the game's
    /// configuration, also when the bonus was changed after the actions were created.
    /// </summary>
    [Test]
    public async ValueTask ActionsUseBonusOfGameConfigurationAsync()
    {
        var buyAction = new BuyNpcItemAction();
        var repairAction = new ItemRepairAction();
        var sellAction = new SellItemToNpcAction();
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.GameContext.Configuration.ExcellentDropLevelBonus = ConfiguredBonus;
        player.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        var calculator = new ItemPriceCalculator(new GameConfiguration { ExcellentDropLevelBonus = ConfiguredBonus });

        var storeItem = CreateItem(true);
        storeItem.ItemSlot = ItemSlot;
        player.OpenedNpc = CreateMerchant(storeItem);
        player.Money = InitialMoney;
        await buyAction.BuyItemAsync(player, ItemSlot).ConfigureAwait(false);
        Assert.That(InitialMoney - player.Money, Is.EqualTo(calculator.CalculateFinalBuyingPrice(storeItem)));

        var item = CreateItem(true);
        item.Durability = 10;
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var repairPrice = calculator.CalculateRepairPrice(item, true);
        player.Money = InitialMoney;
        await repairAction.RepairItemAsync(player, ItemSlot).ConfigureAwait(false);
        Assert.That(InitialMoney - player.Money, Is.EqualTo(repairPrice));

        var sellingPrice = calculator.CalculateSellingPrice(item, (byte)item.Durability);
        player.Money = InitialMoney;
        await sellAction.SellItemAsync(player, ItemSlot).ConfigureAwait(false);
        Assert.That(player.Money - InitialMoney, Is.EqualTo(sellingPrice));
    }

    private static Item CreateItem(bool isExcellent)
    {
        var item = new BasicModel.Item
        {
            Definition = new BasicModel.ItemDefinition
            {
                Name = "Test Armor",
                Group = 8,
                Number = 200,
                Width = 1,
                Height = 1,
                DropLevel = DropLevel,
                Durability = 50,
                IsActive = true,
                IsSellableToNpc = true,
                ItemSlot = new BasicModel.ItemSlotType(),
            },
        };
        if (isExcellent)
        {
            item.ItemOptions.Add(new BasicModel.ItemOptionLink { ItemOption = new BasicModel.IncreasableItemOption { OptionType = ItemOptionTypes.Excellent } });
        }

        item.Durability = item.GetMaximumDurabilityOfOnePiece();
        return item;
    }

    private static NonPlayerCharacter CreateMerchant(Item storeItem)
    {
        var store = new BasicModel.ItemStorage();
        store.Items.Add(storeItem);
        return new NonPlayerCharacter(null!, new BasicModel.MonsterDefinition { MerchantStore = store }, null!);
    }
}
