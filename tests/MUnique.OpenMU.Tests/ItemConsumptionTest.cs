// <copyright file="ItemConsumptionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the item consumption action.
/// </summary>
[TestFixture]
public class ItemConsumptionTest
{
    private const int ItemSlot = 12;

    /// <summary>
    /// Tests the jewel of bless consume.
    /// </summary>
    /// <param name="itemLevel">The item level.</param>
    /// <param name="consumptionExpectation">if set to <c>true</c>, the item consumption is expected.</param>
    [TestCase(0, true)]
    [TestCase(1, true)]
    [TestCase(2, true)]
    [TestCase(3, true)]
    [TestCase(4, true)]
    [TestCase(5, true)]
    [TestCase(6, false)]
    [TestCase(7, false)]
    public async ValueTask JewelOfBlessAsync(byte itemLevel, bool consumptionExpectation)
    {
        var consumeHandler = new BlessJewelConsumeHandlerPlugIn();

        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var upgradeableItem = this.GetItemWithPossibleOption();
        upgradeableItem.Level = itemLevel;
        var upgradableItemSlot = (byte)(ItemSlot + 1);
        await player.Inventory!.AddItemAsync(upgradableItemSlot, upgradeableItem).ConfigureAwait(false);
        var bless = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, bless).ConfigureAwait(false);
        bless.Durability = 1;

        var consumed = await consumeHandler.ConsumeItemAsync(player, bless, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(consumed, Is.EqualTo(consumptionExpectation));
        Assert.That(upgradeableItem.Level, consumed ? Is.EqualTo(itemLevel + 1) : Is.EqualTo(itemLevel));
    }

    /// <summary>
    /// Tests that the jewel of bless repairs its repair target items (the Horn of Fenrir in season 6),
    /// even when they can't be repaired the normal way (<see cref="DataModel.Configuration.Items.ItemDefinition.IsRepairable"/>).
    /// </summary>
    [Test]
    public async ValueTask JewelOfBlessRepairsItemWhichIsNotNormallyRepairableAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var fenrirMock = new Mock<Item>();
        fenrirMock.SetupAllProperties();
        fenrirMock.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        fenrirMock.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        var fenrir = fenrirMock.Object;
        fenrir.Definition = new DataModel.Configuration.Items.ItemDefinition
        {
            Width = 1,
            Height = 1,
            Durability = 255,
            ItemSlot = new DataModel.Configuration.Items.ItemSlotType(),
            IsRepairable = false,
        };
        fenrir.Durability = 100;
        var fenrirSlot = (byte)(ItemSlot + 1);
        await player.Inventory!.AddItemAsync(fenrirSlot, fenrir).ConfigureAwait(false);
        var bless = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, bless).ConfigureAwait(false);

        var consumeHandler = new BlessJewelConsumeHandlerPlugIn();
        var configuration = (BlessJewelConsumeHandlerPlugInConfiguration)consumeHandler.CreateDefaultConfig();
        configuration.RepairTargetItems.Add(fenrir.Definition);
        consumeHandler.Configuration = configuration;

        var consumed = await consumeHandler.ConsumeItemAsync(player, bless, fenrir, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(consumed, Is.True);
        Assert.That(fenrir.Durability, Is.EqualTo(255));
    }

    /// <summary>
    /// Tests the jewel of soul consumption.
    /// </summary>
    /// <param name="itemLevel">The item level before consuming the jewel of soul.</param>
    /// <param name="consumptionExpectation">If set to <c>true</c>, the consumption of the jewel of soul is expected.</param>
    /// <param name="success">If set to <c>true</c>, the randomizer returns <c>true</c> when asked about wether the item level should be increased. However, it doesn't have any effect if the item is already level 9 or higher.</param>
    /// <param name="expectedItemLevel">The expected item level after trying to consume the jewel of soul.</param>
    [TestCase(0, true, true, 1)]
    [TestCase(1, true, true, 2)]
    [TestCase(2, true, true, 3)]
    [TestCase(3, true, true, 4)]
    [TestCase(4, true, true, 5)]
    [TestCase(5, true, true, 6)]
    [TestCase(6, true, true, 7)]
    [TestCase(7, true, true, 8)]
    [TestCase(8, true, true, 9)]
    [TestCase(9, false, true, 9)]
    [TestCase(10, false, true, 10)]
    [TestCase(11, false, true, 11)]
    [TestCase(12, false, true, 12)]
    [TestCase(13, false, true, 13)]
    [TestCase(14, false, true, 14)]
    [TestCase(15, false, true, 15)]
    [TestCase(0, true, false, 0)]
    [TestCase(1, true, false, 0)]
    [TestCase(2, true, false, 1)]
    [TestCase(3, true, false, 2)]
    [TestCase(4, true, false, 3)]
    [TestCase(5, true, false, 4)]
    [TestCase(6, true, false, 5)]
    [TestCase(7, true, false, 0)]
    [TestCase(8, true, false, 0)]
    public async ValueTask JewelOfSoulAsync(byte itemLevel, bool consumptionExpectation, bool success, byte expectedItemLevel)
    {
        var randomizer = new Mock<IRandomizer>();
        randomizer.Setup(r => r.NextRandomBool(50)).Returns(success);
        var consumeHandler = new SoulJewelConsumeHandlerPlugIn(randomizer.Object);

        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var upgradeableItem = this.GetItemWithPossibleOption();
        upgradeableItem.Level = itemLevel;
        var upgradableItemSlot = (byte)(ItemSlot + 1);
        await player.Inventory!.AddItemAsync(upgradableItemSlot, upgradeableItem).ConfigureAwait(false);
        var soul = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, soul).ConfigureAwait(false);
        soul.Durability = 1;

        var consumed = await consumeHandler.ConsumeItemAsync(player, soul, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(consumed, Is.EqualTo(consumptionExpectation));
        Assert.That(upgradeableItem.Level, Is.EqualTo(expectedItemLevel));
    }

    /// <summary>
    /// Test if the jewel of life consumption increases the item option level by 1 until the maximum level is reached.
    /// </summary>
    /// <param name="numberOfOptions">The number of options.</param>
    /// <param name="consumptionExpectation">If set to <c>true</c>, the item consumption is expected; Otherwise, not.</param>
    [TestCase(1, true)]
    [TestCase(2, true)]
    [TestCase(3, true)]
    [TestCase(4, true)]
    [TestCase(5, false)]
    public async ValueTask JewelOfLifeAsync(int numberOfOptions, bool consumptionExpectation)
    {
        var consumeHandler = CreateLifeJewelHandler(1);
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var upgradeableItem = this.GetItemWithPossibleOption();
        var upgradableItemSlot = (byte)(ItemSlot + 1);
        await player.Inventory!.AddItemAsync(upgradableItemSlot, upgradeableItem).ConfigureAwait(false);
        bool jolConsumed = false;
        for (int i = 0; i < numberOfOptions; i++)
        {
            var item = this.GetItem();
            await player.Inventory.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
            item.Durability = 1;

            jolConsumed = await consumeHandler.ConsumeItemAsync(player, item, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);
        }

        Assert.That(jolConsumed, Is.EqualTo(consumptionExpectation));
        if (jolConsumed)
        {
            Assert.That(upgradeableItem.ItemOptions.Count, Is.EqualTo(1));
            Assert.That(upgradeableItem.ItemOptions.First().Level, Is.EqualTo(numberOfOptions));
        }
    }

    /// <summary>
    /// Tests if a failed Jewel of life removes the option at any level.
    /// </summary>
    /// <param name="numberOfOptions">The number of options.</param>
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public async ValueTask JewelOfLifeFailRemovesOptionAsync(int numberOfOptions)
    {
        var consumeHandler = CreateLifeJewelHandler(1);
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var upgradeableItem = this.GetItemWithPossibleOption();
        var upgradableItemSlot = (byte)(ItemSlot + 1);
        await player.Inventory!.AddItemAsync(upgradableItemSlot, upgradeableItem).ConfigureAwait(false);

        for (int i = 0; i < numberOfOptions; i++)
        {
            var jol1 = this.GetItem();
            await player.Inventory.AddItemAsync(ItemSlot, jol1).ConfigureAwait(false);
            jol1.Durability = 1;

            await consumeHandler.ConsumeItemAsync(player, jol1, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);
        }

        Assert.That(upgradeableItem.ItemOptions.Count, Is.EqualTo(1));

        // then adding fails, so option needs to be removed
        consumeHandler.Configuration = new ItemUpgradeConfiguration
        {
            SuccessChance = 0,
            FailResult = ItemUpgradeConsumeHandlerPlugIn.ItemFailResult.RemoveOption,
        };
        var jol2 = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, jol2).ConfigureAwait(false);
        jol2.Durability = 1;
        var jolConsumed = await consumeHandler.ConsumeItemAsync(player, jol2, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(jolConsumed, Is.True);
        Assert.That(upgradeableItem.ItemOptions.Count, Is.EqualTo(0));
    }

    /// <summary>
    /// Tests that the Jewel of Life provides a default configuration which matches the
    /// behaviour it had before it became configurable.
    /// </summary>
    [Test]
    public void JewelOfLifeHasDefaultConfiguration()
    {
        var consumeHandler = new LifeJewelConsumeHandlerPlugIn();

        var configuration = consumeHandler.CreateDefaultConfig() as ItemUpgradeConfiguration;

        Assert.That(configuration, Is.Not.Null);
        Assert.That(configuration!.SuccessChance, Is.EqualTo(0.5));
        Assert.That(configuration.FailResult, Is.EqualTo(ItemUpgradeConsumeHandlerPlugIn.ItemFailResult.RemoveOption));
        Assert.That(configuration.AddsOption, Is.True);
        Assert.That(configuration.IncreasesOption, Is.True);
        Assert.That(configuration.OptionType, Is.EqualTo(ItemOptionTypes.Option));
    }

    /// <summary>
    /// Tests that a configured <see cref="ItemUpgradeConsumeHandlerPlugIn.ItemFailResult.None"/>
    /// keeps the option when the upgrade fails, so that server owners can soften the original behaviour.
    /// </summary>
    [Test]
    public async ValueTask JewelOfLifeKeepsOptionWhenConfiguredToNotRemoveAsync()
    {
        var consumeHandler = CreateLifeJewelHandler(1);
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var upgradeableItem = this.GetItemWithPossibleOption();
        await player.Inventory!.AddItemAsync((byte)(ItemSlot + 1), upgradeableItem).ConfigureAwait(false);

        var firstJewel = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, firstJewel).ConfigureAwait(false);
        await consumeHandler.ConsumeItemAsync(player, firstJewel, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(upgradeableItem.ItemOptions.Single().Level, Is.EqualTo(1));

        consumeHandler.Configuration = new ItemUpgradeConfiguration
        {
            SuccessChance = 0,
            FailResult = ItemUpgradeConsumeHandlerPlugIn.ItemFailResult.None,
        };
        var secondJewel = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, secondJewel).ConfigureAwait(false);
        var consumed = await consumeHandler.ConsumeItemAsync(player, secondJewel, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(consumed, Is.True);
        Assert.That(upgradeableItem.ItemOptions.Count, Is.EqualTo(1));
        Assert.That(upgradeableItem.ItemOptions.Single().Level, Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that a configured <see cref="ItemUpgradeConsumeHandlerPlugIn.ItemFailResult.SetOptionToBaseLevel"/>
    /// resets the option level when the upgrade fails.
    /// </summary>
    [Test]
    public async ValueTask JewelOfLifeSetsOptionToBaseLevelOnFailureAsync()
    {
        var consumeHandler = CreateLifeJewelHandler(1);
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var upgradeableItem = this.GetItemWithPossibleOption();
        await player.Inventory!.AddItemAsync((byte)(ItemSlot + 1), upgradeableItem).ConfigureAwait(false);

        for (int i = 0; i < 3; i++)
        {
            var jewel = this.GetItem();
            await player.Inventory.AddItemAsync(ItemSlot, jewel).ConfigureAwait(false);
            await consumeHandler.ConsumeItemAsync(player, jewel, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);
        }

        Assert.That(upgradeableItem.ItemOptions.Single().Level, Is.EqualTo(3));

        consumeHandler.Configuration = new ItemUpgradeConfiguration
        {
            SuccessChance = 0,
            FailResult = ItemUpgradeConsumeHandlerPlugIn.ItemFailResult.SetOptionToBaseLevel,
        };
        var failingJewel = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, failingJewel).ConfigureAwait(false);
        await consumeHandler.ConsumeItemAsync(player, failingJewel, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(upgradeableItem.ItemOptions.Single().Level, Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that the configuration of the Jewel of Life survives the JSON round trip through
    /// <see cref="PlugInConfiguration"/>, which is how it is stored in the database and edited
    /// in the admin panel.
    /// </summary>
    [Test]
    public void JewelOfLifeConfigurationRoundTripsThroughPlugInConfiguration()
    {
        var consumeHandler = new LifeJewelConsumeHandlerPlugIn();
        var plugInConfiguration = new PlugInConfiguration { TypeId = typeof(LifeJewelConsumeHandlerPlugIn).GUID };
        plugInConfiguration.SetConfiguration(consumeHandler.CreateDefaultConfig(), referenceHandler: null);

        var restored = plugInConfiguration.GetConfiguration<ItemUpgradeConfiguration>(referenceHandler: null);

        Assert.That(restored, Is.Not.Null);
        Assert.That(restored!.SuccessChance, Is.EqualTo(0.5));
        Assert.That(restored.FailResult, Is.EqualTo(ItemUpgradeConsumeHandlerPlugIn.ItemFailResult.RemoveOption));
        Assert.That(restored.AddsOption, Is.True);
        Assert.That(restored.IncreasesOption, Is.True);
        Assert.That(restored.OptionType, Is.EqualTo(ItemOptionTypes.Option));
    }

    /// <summary>
    /// Tests that a Jewel of Life doesn't add an option without level-dependent values, like the options of the Horn of Dinorant.
    /// </summary>
    /// <param name="successChance">The success chance of the jewel.</param>
    [TestCase(1.0)]
    [TestCase(0.0)]
    public async ValueTask JewelOfLifeDoesNotAddFixedOptionAsync(double successChance)
    {
        var consumeHandler = CreateLifeJewelHandler(successChance);
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var upgradeableItem = this.GetItemWithPossibleOption(false);
        await player.Inventory!.AddItemAsync((byte)(ItemSlot + 1), upgradeableItem).ConfigureAwait(false);
        var jewel = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, jewel).ConfigureAwait(false);

        var jewelConsumed = await consumeHandler.ConsumeItemAsync(player, jewel, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(jewelConsumed, Is.False);
        Assert.That(upgradeableItem.ItemOptions, Is.Empty);
    }

    /// <summary>
    /// Tests that a Jewel of Life neither increases nor removes an option without level-dependent values,
    /// like the options of the Horn of Dinorant.
    /// </summary>
    /// <param name="successChance">The success chance of the jewel.</param>
    [TestCase(1.0)]
    [TestCase(0.0)]
    public async ValueTask JewelOfLifeDoesNotChangeFixedOptionAsync(double successChance)
    {
        const int optionLevel = 2;
        var consumeHandler = CreateLifeJewelHandler(successChance);
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var upgradeableItem = this.GetItemWithPossibleOption(false);
        var fixedOption = upgradeableItem.Definition!.PossibleItemOptions.Single().PossibleOptions.Single();
        upgradeableItem.ItemOptions.Add(new ItemOptionLink { ItemOption = fixedOption, Level = optionLevel });
        await player.Inventory!.AddItemAsync((byte)(ItemSlot + 1), upgradeableItem).ConfigureAwait(false);
        var jewel = this.GetItem();
        await player.Inventory.AddItemAsync(ItemSlot, jewel).ConfigureAwait(false);

        var jewelConsumed = await consumeHandler.ConsumeItemAsync(player, jewel, upgradeableItem, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(jewelConsumed, Is.False);
        Assert.That(upgradeableItem.ItemOptions.Single().Level, Is.EqualTo(optionLevel));
    }

    /// <summary>
    /// Tests the jewel of harmony consume.
    /// </summary>
    public void JewelOfHarmony()
    {
        Assert.That(true, Is.False);
    }

    /// <summary>
    /// Tests the refine stone consume.
    /// </summary>
    public void RefineStone()
    {
        // refine stone consume handler is not implemented yet
        Assert.That(true, Is.False);
    }

    /// <summary>
    /// Tests the complex potion consume.
    /// </summary>
    [Test]
    public async ValueTask ComplexPotionAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var maximumHealth = player.Attributes![Stats.MaximumHealth];
        var maximumShield = player.Attributes[Stats.MaximumShield];
        player.Attributes[Stats.CurrentHealth] = 0;
        player.Attributes[Stats.CurrentShield] = 0;
        var item = this.GetItem();
        item.Definition!.Group = 14;
        item.Definition.Number = 40;
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var consumeHandler = new LargeComplexPotionConsumeHandlerPlugIn();

        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromMilliseconds(4200)).ConfigureAwait(false);

        Assert.That(success, Is.True);
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(4 * (uint)(maximumHealth * 45 / 100.0 * 0.25)));
        Assert.That(player.Attributes[Stats.CurrentShield], Is.EqualTo(4 * (uint)(maximumShield * 20 / 100.0 * 0.25)));
    }

    /// <summary>
    /// Tests the shield potion consume.
    /// </summary>
    [Test]
    public async ValueTask ShieldPotionAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var consumeHandler = new LargeShieldPotionConsumeHandlerPlugIn();
        consumeHandler.Configuration = (RecoverConsumeHandlerConfiguration)consumeHandler.CreateDefaultConfig();
        consumeHandler.Configuration.RecoverSteps.Clear();
        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        Assert.That(success, Is.True);
        Assert.That(player.Attributes!.GetValueOfAttribute(Stats.CurrentShield), Is.GreaterThan(0.0f));
    }

    /// <summary>
    /// Tests if the consumption fails because of the player state.
    /// </summary>
    [Test]
    public async ValueTask FailByWrongPlayerStateAsync()
    {
        var consumeHandler = new AlcoholConsumeHandlerPlugIn();
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.TradeRequested).ConfigureAwait(false);
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        Assert.That(success, Is.False);
    }

    /// <summary>
    /// Tests if the consumption of the item decreases its durability by one.
    /// </summary>
    [Test]
    public async ValueTask ItemDurabilityDecreaseAsync()
    {
        var consumeHandler = new LargeShieldPotionConsumeHandlerPlugIn();
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        item.Durability = 3;
        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        Assert.That(success, Is.True);
        Assert.That(item.Durability, Is.EqualTo(2));
        Assert.That(player.Inventory.Items.Any(), Is.True);
    }

    /// <summary>
    /// Tests if the consumption of the item not causes the removal of the item, when the durability reaches 0.
    /// The removal is handled in the <see cref="ItemConsumeAction"/>.
    /// </summary>
    [Test]
    public async ValueTask ItemRemovalAsync()
    {
        var consumeHandler = new LargeShieldPotionConsumeHandlerPlugIn();
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        Assert.That(success, Is.True);
        Assert.That(item.Durability, Is.EqualTo(0));
        Assert.That(player.Inventory.Items.Any(), Is.True);
    }

    /// <summary>
    /// Tests if the consumption of the alcohol fails when the item has no durability anymore.
    /// </summary>
    [Test]
    public async ValueTask DrinkAlcoholFailAsync()
    {
        var consumeHandler = new AlcoholConsumeHandlerPlugIn();
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var item = this.GetItem();
        item.Durability = 0;
        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(success, Is.False);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IConsumeSpecialItemPlugIn>()!).Verify(view => view!.ConsumeSpecialItemAsync(item, 80), Times.Never);
    }

    /// <summary>
    /// Tests if the consumption of alcohol works and is forwarded to the player view.
    /// </summary>
    [Test]
    public async ValueTask DrinkAlcoholSuccessAsync()
    {
        var consumeHandler = new AlcoholConsumeHandlerPlugIn();
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var item = this.GetItem();
        item.Definition!.ConsumeEffect = new Persistence.BasicModel.MagicEffectDefinition
        {
            Duration = new Persistence.BasicModel.PowerUpDefinitionValue
            {
                ConstantValue = { Value = 80 }
            },
            PowerUpDefinitions =
            {
                new Persistence.BasicModel.PowerUpDefinition
                {
                    TargetAttribute = Stats.AttackSpeedAny,
                    Boost = new Persistence.BasicModel.PowerUpDefinitionValue
                    {
                        ConstantValue = { Value = 20 }
                    }
                }
            }
        };

        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(success, Is.True);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IConsumeSpecialItemPlugIn>()!).Verify(view => view!.ConsumeSpecialItemAsync(item, 80), Times.Once);
    }

    /// <summary>
    /// Tests the health recover by drinking a health potion.
    /// </summary>
    [Test]
    public async ValueTask HealthRecoverAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var consumeHandler = new LargeHealthPotionConsumeHandlerPlugIn();
        consumeHandler.Configuration = consumeHandler.CreateDefaultConfig() as RecoverConsumeHandlerConfiguration;
        consumeHandler.Configuration!.RecoverSteps.Clear(); // When there are no steps, we recover all immediately.
        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        Assert.That(success, Is.True);
        Assert.That(player.Attributes!.GetValueOfAttribute(Stats.CurrentHealth), Is.GreaterThan(0.0f));
    }

    /// <summary>
    /// Tests that recovery steps stop when a potion fills the attribute to its maximum.
    /// </summary>
    [Test]
    public async ValueTask RecoveryStepsStopAtMaximumAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var maximumHealth = player.Attributes![Stats.MaximumHealth];
        player.Attributes[Stats.CurrentHealth] = maximumHealth - 10;
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var handler = new LargeHealthPotionConsumeHandlerPlugIn();
        var configuration = (RecoverConsumeHandlerConfiguration)handler.CreateDefaultConfig();
        configuration.TotalRecoverPercentage = 100;
        configuration.RecoverSteps.Clear();
        configuration.RecoverStepsForItemLevelOne.Clear();
        configuration.RecoverSteps.Add(new RecoverStep { Delay = TimeSpan.FromMilliseconds(100), RecoverPercentage = 50 });
        configuration.RecoverSteps.Add(new RecoverStep { Delay = TimeSpan.FromMilliseconds(500), RecoverPercentage = 50 });
        handler.Configuration = configuration;

        var consumed = await handler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromMilliseconds(250)).ConfigureAwait(false);
        Assert.That(consumed, Is.True);
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(maximumHealth));

        player.Attributes[Stats.CurrentHealth] = maximumHealth / 2;
        await Task.Delay(TimeSpan.FromMilliseconds(500)).ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(maximumHealth / 2));
    }

    /// <summary>
    /// Tests the mana recover by drinking a mana potion.
    /// </summary>
    [Test]
    public async ValueTask ManaRecoverAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var consumeHandler = new LargeManaPotionConsumeHandler();
        consumeHandler.Configuration = (RecoverConsumeHandlerConfiguration)consumeHandler.CreateDefaultConfig();
        consumeHandler.Configuration.RecoverSteps.Clear();
        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        Assert.That(success, Is.True);
        Assert.That(player.Attributes!.GetValueOfAttribute(Stats.CurrentMana), Is.GreaterThan(0.0f));
    }

    /// <summary>
    /// Tests that a recovery potion without an item definition isn't consumed.
    /// </summary>
    [Test]
    public async ValueTask PotionWithoutDefinitionIsNotConsumedAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var item = new Item { Durability = 1 };
        var consumeHandler = new LargeHealthPotionConsumeHandlerPlugIn();

        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(success, Is.False);
        Assert.That(item.Durability, Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that health recovery includes item value, character level, and potion level.
    /// </summary>
    [Test]
    public async ValueTask HealthPotionRecoveryAmountAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var maximumHealth = player.Attributes![Stats.MaximumHealth];
        var level = player.Attributes[Stats.Level];
        var item = this.GetItem();
        item.Definition!.Group = 14;
        item.Definition.Number = 3;
        item.Definition.Value = 1;
        item.Level = 2;
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var consumeHandler = new LargeHealthPotionConsumeHandlerPlugIn();
        var configuration = (RecoverConsumeHandlerConfiguration)consumeHandler.CreateDefaultConfig();
        configuration.RecoverSteps.Clear();
        configuration.RecoverStepsForItemLevelOne.Clear();
        consumeHandler.Configuration = configuration;

        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(success, Is.True);
        var baseRecovery = Math.Max(0, (item.Definition.Value * 10) - (level * 2));
        var percentageRecovery = maximumHealth * (configuration.TotalRecoverPercentage + (item.Level * configuration.RecoverPercentageIncreaseByPotionLevel)) / 100.0;
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo((uint)(baseRecovery + percentageRecovery)));
    }

    /// <summary>
    /// Tests that mana recovery includes item value, character level, and potion level.
    /// </summary>
    [Test]
    public async ValueTask ManaPotionRecoveryAmountAsync()
    {
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var maximumMana = player.Attributes![Stats.MaximumMana];
        var level = player.Attributes[Stats.Level];
        player.Attributes[Stats.CurrentMana] = 0;
        var item = this.GetItem();
        item.Definition!.Group = 14;
        item.Definition.Number = 5;
        item.Definition.Value = 1;
        item.Level = 1;
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var consumeHandler = new LargeManaPotionConsumeHandler();
        var configuration = (RecoverConsumeHandlerConfiguration)consumeHandler.CreateDefaultConfig();
        configuration.RecoverSteps.Clear();
        configuration.RecoverStepsForItemLevelOne.Clear();
        consumeHandler.Configuration = configuration;

        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(success, Is.True);
        var baseRecovery = Math.Max(0, (item.Definition.Value * 10) - level);
        var percentageRecovery = maximumMana * (configuration.TotalRecoverPercentage + (item.Level * configuration.RecoverPercentageIncreaseByPotionLevel)) / 100.0;
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo((uint)(baseRecovery + percentageRecovery)));
    }

    /// <summary>
    /// Tests that the Potion of Bless applies the magic effect with the default number when the plugin isn't configured.
    /// </summary>
    [Test]
    public async ValueTask SiegePotionUsesDefaultBlessEffectAsync()
    {
        var consumeHandler = new SiegePotionConsumeHandlerPlugIn();
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        SetupMagicEffects(player, CreateConsumableEffect(SiegePotionConsumeHandlerConfiguration.DefaultBlessEffectNumber));
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);

        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(success, Is.True);
    }

    /// <summary>
    /// Tests that the Potion of Bless applies the magic effect with the configured number instead of the default one.
    /// </summary>
    [Test]
    public async ValueTask SiegePotionUsesConfiguredBlessEffectAsync()
    {
        const short configuredEffectNumber = 42;
        var consumeHandler = new SiegePotionConsumeHandlerPlugIn
        {
            Configuration = new SiegePotionConsumeHandlerConfiguration { BlessEffectNumber = configuredEffectNumber },
        };
        var player = await this.GetPlayerAsync().ConfigureAwait(false);
        var defaultEffect = new Persistence.BasicModel.MagicEffectDefinition { Number = SiegePotionConsumeHandlerConfiguration.DefaultBlessEffectNumber };
        SetupMagicEffects(player, defaultEffect, CreateConsumableEffect(configuredEffectNumber));
        var item = this.GetItem();
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);

        var success = await consumeHandler.ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);

        // The default effect has no power-ups, so the consumption only succeeds with the configured effect.
        Assert.That(success, Is.True);
    }

    private static void SetupMagicEffects(Player player, params MagicEffectDefinition[] effects)
    {
        Mock.Get(player.GameContext.Configuration).Setup(c => c.MagicEffects).Returns(effects.ToList());
    }

    private static MagicEffectDefinition CreateConsumableEffect(short number)
    {
        return new Persistence.BasicModel.MagicEffectDefinition
        {
            Number = number,
            Duration = new Persistence.BasicModel.PowerUpDefinitionValue
            {
                ConstantValue = { Value = 60 },
            },
            PowerUpDefinitions =
            {
                new Persistence.BasicModel.PowerUpDefinition
                {
                    TargetAttribute = Stats.DefenseBase,
                    Boost = new Persistence.BasicModel.PowerUpDefinitionValue
                    {
                        ConstantValue = { Value = 20 },
                    },
                },
            },
        };
    }

    private static LifeJewelConsumeHandlerPlugIn CreateLifeJewelHandler(
        double successChance,
        ItemUpgradeConsumeHandlerPlugIn.ItemFailResult failResult = ItemUpgradeConsumeHandlerPlugIn.ItemFailResult.RemoveOption)
    {
        return new LifeJewelConsumeHandlerPlugIn
        {
            Configuration = new ItemUpgradeConfiguration
            {
                SuccessChance = successChance,
                FailResult = failResult,
            },
        };
    }

    private Item GetItem()
    {
        return new()
        {
            Definition = new DataModel.Configuration.Items.ItemDefinition { Width = 1, Height = 1 },
            Durability = 1,
        };
    }

    private async ValueTask<Player> GetPlayerAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);

        player.SelectedCharacter!.Attributes.Add(new StatAttribute(Stats.Level, 100));
        player.SelectedCharacter.Attributes.Add(new StatAttribute(Stats.CurrentHealth, 0));
        player.SelectedCharacter.Attributes.Add(new StatAttribute(Stats.CurrentMana, 0));
        player.SelectedCharacter.Attributes.Add(new StatAttribute(Stats.CurrentShield, 0));

        return player;
    }

    private Item GetItemWithPossibleOption(bool hasLevelDependentOptions = true)
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        var definition = new Mock<ItemDefinition>();
        definition.SetupAllProperties();
        definition.Setup(d => d.PossibleItemOptions).Returns(new List<ItemOptionDefinition>());
        definition.Setup(d => d.BasePowerUpAttributes).Returns(new List<ItemBasePowerUpDefinition>());
        definition.Object.MaximumItemLevel = 15;
        var itemSlot = new Mock<ItemSlotType>();
        itemSlot.Setup(s => s.ItemSlots).Returns(new List<int> { InventoryConstants.LeftHandSlot });
        definition.Setup(d => d.ItemSlot).Returns(itemSlot.Object);
        item.Object.Definition = definition.Object;
        item.Object.Durability = 1;
        item.Object.Definition.Width = 1;
        item.Object.Definition.Height = 2;
        var option = new Mock<ItemOptionDefinition>();
        option.SetupAllProperties();
        option.Setup(o => o.PossibleOptions).Returns(new List<IncreasableItemOption>());
        option.Object.MaximumOptionsPerItem = 4;
        option.Object.AddsRandomly = true;
        option.Name = "Damage Option";

        var possibleOption = new Mock<IncreasableItemOption>();
        possibleOption.SetupAllProperties();
        possibleOption.Setup(o => o.LevelDependentOptions).Returns(new List<ItemOptionOfLevel>());
        possibleOption.Object.OptionType = ItemOptionTypes.Option;
        option.Object.PossibleOptions.Add(possibleOption.Object);
        for (int level = 1; hasLevelDependentOptions && level <= 4; level++)
        {
            var levelDependentOption = new ItemOptionOfLevel();
            levelDependentOption.Level = level;
            possibleOption.Object.LevelDependentOptions.Add(levelDependentOption);
        }

        item.Object.Definition.PossibleItemOptions.Add(option.Object);
        return item.Object;
    }
}