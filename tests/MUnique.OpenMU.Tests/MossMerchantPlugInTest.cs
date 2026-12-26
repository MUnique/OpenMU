// <copyright file="MossMerchantPlugInTest.cs" company="MUnique">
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
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the <see cref="MossMerchantPlugIn"/>, together with the <see cref="BuyNpcItemAction"/>.
/// </summary>
[TestFixture]
public class MossMerchantPlugInTest
{
    private const byte StoreSlot = 5;
    private const byte InventorySlot = 20;
    private const long PlayerMoney = 5_000_000;
    private const int NormalStorePrice = 500;
    private const byte RewardGroup = 0;
    private const short RewardNumber = 1;
    private const int BigItemSize = 8;

    /// <summary>
    /// Tests that buying a moss item gives the generated reward instead of the moss item, for the default price
    /// of the default configuration.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask MossPurchaseGivesRewardForDefaultPriceAsync()
    {
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        RegisterPlugIn(player, configuration: null);
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(PlayerMoney - MossMerchantConfiguration.DefaultPrice));
        var bought = player.Inventory!.Items.Single();
        Assert.That((bought.Definition!.Group, bought.Definition.Number), Is.EqualTo((RewardGroup, RewardNumber)));
        Assert.That(player.Inventory.Items.Count(item => item.Definition!.Group == MossGroup), Is.Zero);
    }

    /// <summary>
    /// Tests that the configured price is charged instead of the default.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask ConfiguredPriceIsChargedAsync()
    {
        const long configuredPrice = 12_345;
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        RegisterPlugIn(player, CreateConfiguration(configuredPrice));
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(PlayerMoney - configuredPrice));
        Assert.That(player.Inventory!.Items.Single().Definition!.Number, Is.EqualTo(RewardNumber));
    }

    /// <summary>
    /// Tests that a moss item of a merchant with another window is purchased normally.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask NotMossPurchaseIsBoughtNormallyAsync()
    {
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        var configuration = CreateConfiguration(MossMerchantConfiguration.DefaultPrice);
        RegisterPlugIn(player, configuration);
        var mossDefinition = CreateMossDefinition();
        player.OpenedNpc = CreateMerchant(NpcWindow.Merchant, CreateStoreItem(mossDefinition));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(PlayerMoney - NormalStorePrice));
        Assert.That(player.Inventory!.Items.Single().Definition, Is.SameAs(mossDefinition));
    }

    /// <summary>
    /// Tests that an unconfigured shop item on the moss merchant cancels the purchase without spending money.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask UnconfiguredMossItemCancelsWithoutSpendingMoneyAsync()
    {
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        var configuration = CreateConfiguration(MossMerchantConfiguration.DefaultPrice);
        configuration.RewardGroups.Clear();
        RegisterPlugIn(player, configuration);
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(PlayerMoney));
        Assert.That(player.Inventory!.Items, Is.Empty);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IBuyNpcItemFailedPlugIn>()!).Verify(p => p.BuyNpcItemFailedAsync(), Times.Once);
    }

    /// <summary>
    /// Tests that a failed generation cancels the purchase without spending money.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask FailedGenerationCancelsWithoutSpendingMoneyAsync()
    {
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        var configuration = CreateConfiguration(MossMerchantConfiguration.DefaultPrice);
        configuration.RewardGroups.Single().Rewards.Single().ItemNumber = short.MaxValue;
        RegisterPlugIn(player, configuration);
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(PlayerMoney));
        Assert.That(player.Inventory!.Items, Is.Empty);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IBuyNpcItemFailedPlugIn>()!).Verify(p => p.BuyNpcItemFailedAsync(), Times.Once);
    }

    /// <summary>
    /// Tests that a rare reward is announced to the whole server and gets the fireworks effect.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask RareRewardIsAnnouncedAsync()
    {
        var player = await CreatePlayerInWorldAsync().ConfigureAwait(false);
        RegisterPlugIn(player, CreateConfiguration(MossMerchantConfiguration.DefaultPrice, announce: true));
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        var message = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!);
        message.Verify(
            p => p.ShowMessageAsync(It.Is<string>(text => text.Contains(player.Name) && text.Contains("rare item")), MessageType.GoldenCenter),
            Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemDropEffectPlugIn>()!)
            .Verify(p => p.ShowEffectAsync(ItemDropEffect.Fireworks, It.IsAny<Point>()), Times.Once);
    }

    /// <summary>
    /// Tests that a common reward is not announced.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask CommonRewardIsNotAnnouncedAsync()
    {
        var player = await CreatePlayerInWorldAsync().ConfigureAwait(false);
        RegisterPlugIn(player, CreateConfiguration(MossMerchantConfiguration.DefaultPrice));
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(p => p.ShowMessageAsync(It.IsAny<string>(), It.IsAny<MessageType>()), Times.Never);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemDropEffectPlugIn>()!)
            .Verify(p => p.ShowEffectAsync(It.IsAny<ItemDropEffect>(), It.IsAny<Point>()), Times.Never);
    }

    /// <summary>
    /// Tests that a rare reward which couldn't be generated is not announced.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask FailedPurchaseIsNotAnnouncedAsync()
    {
        var player = await CreatePlayerInWorldAsync().ConfigureAwait(false);
        var configuration = CreateConfiguration(MossMerchantConfiguration.DefaultPrice, announce: true);
        configuration.RewardGroups.Single().Rewards.Single().ItemNumber = short.MaxValue;
        RegisterPlugIn(player, configuration);
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowItemDropEffectPlugIn>()!)
            .Verify(p => p.ShowEffectAsync(It.IsAny<ItemDropEffect>(), It.IsAny<Point>()), Times.Never);
    }

    /// <summary>
    /// Tests that a purchase of a merchant which went away in the meantime is cancelled.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask DisposedMerchantCancelsPurchaseAsync()
    {
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        RegisterPlugIn(player, CreateConfiguration(MossMerchantConfiguration.DefaultPrice));
        var merchant = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));
        merchant.Dispose();
        player.OpenedNpc = merchant;

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(PlayerMoney));
        Assert.That(player.Inventory!.Items, Is.Empty);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IBuyNpcItemFailedPlugIn>()!).Verify(p => p.BuyNpcItemFailedAsync(), Times.Once);
    }

    /// <summary>
    /// Tests that a full inventory costs no money.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask FullInventoryDoesNotSpendMoneyAsync()
    {
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        var rewardDefinition = player.GameContext.Configuration.Items.Single(item => item.Group == RewardGroup);
        rewardDefinition.Width = BigItemSize;
        rewardDefinition.Height = BigItemSize;
        RegisterPlugIn(player, CreateConfiguration(MossMerchantConfiguration.DefaultPrice));
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));
        await player.Inventory!.AddItemAsync(InventorySlot, CreateItem(CreateNormalDefinition())).ConfigureAwait(false);

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(PlayerMoney));
        Assert.That(player.Inventory.Items.Count(), Is.EqualTo(1));
        Mock.Get(player.ViewPlugIns.GetPlugIn<IBuyNpcItemFailedPlugIn>()!).Verify(p => p.BuyNpcItemFailedAsync(), Times.Once);
    }

    /// <summary>
    /// Tests that a player without enough money doesn't get the reward.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask NotEnoughMoneyGivesNoRewardAsync()
    {
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        player.Money = (int)(MossMerchantConfiguration.DefaultPrice - 1);
        RegisterPlugIn(player, CreateConfiguration(MossMerchantConfiguration.DefaultPrice));
        player.OpenedNpc = CreateMerchant(NpcWindow.MossMerchant, CreateStoreItem(CreateMossDefinition()));

        await new BuyNpcItemAction().BuyItemAsync(player, StoreSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(MossMerchantConfiguration.DefaultPrice - 1));
        Assert.That(player.Inventory!.Items, Is.Empty);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IBuyNpcItemFailedPlugIn>()!).Verify(p => p.BuyNpcItemFailedAsync(), Times.Once);
    }

    /// <summary>
    /// Tests that the default configuration of the plug-in contains a reward group for each of the moss shop items.
    /// </summary>
    [Test]
    public void DefaultConfigurationContainsAllShopItems()
    {
        var configuration = (MossMerchantConfiguration)new MossMerchantPlugIn().CreateDefaultConfig();

        Assert.That(configuration.Price, Is.EqualTo(MossMerchantConfiguration.DefaultPrice));
        Assert.That(configuration.RewardGroups.Select(group => new ItemIdentifier(group.MossItemNumber, group.MossItemGroup)), Is.EqualTo(new[]
        {
            MossMerchantItemConstants.MossSwordMaceSpear,
            MossMerchantItemConstants.MossStaff,
            MossMerchantItemConstants.MossBowCrossbow,
            MossMerchantItemConstants.MossScepter,
            MossMerchantItemConstants.MossStick,
        }));
    }

    /// <summary>
    /// Tests that one plug-in does both, scheduling and replacing the purchase, and that its type id is unique.
    /// </summary>
    [Test]
    public void OnePlugInSchedulesAndHandlesPurchase()
    {
        var plugInType = typeof(MossMerchantPlugIn);

        Assert.That(plugInType.GetInterfaces(), Does.Contain(typeof(INpcItemPurchasePlugIn)));
        Assert.That(plugInType.GetInterfaces(), Does.Contain(typeof(IPeriodicTaskPlugIn)));
        Assert.That(plugInType.Assembly.GetTypes().Where(type => type.Namespace == plugInType.Namespace && typeof(IPeriodicTaskPlugIn).IsAssignableFrom(type) && !type.IsAbstract), Is.EqualTo(new[] { plugInType }));
    }

    /// <summary>
    /// Tests that the rewards, their defaults and the price are not shown in the generic form of the plug-in,
    /// because they are edited on the page of the moss merchant, and that the schedule is.
    /// </summary>
    [Test]
    public void OnlyScheduleIsShownInGenericPlugInForm()
    {
        bool IsBrowsable(string name) => typeof(MossMerchantConfiguration).GetProperty(name)!.GetCustomAttributes(typeof(System.ComponentModel.BrowsableAttribute), true)
            .Cast<System.ComponentModel.BrowsableAttribute>().All(attribute => attribute.Browsable);

        Assert.That(IsBrowsable(nameof(MossMerchantConfiguration.Price)), Is.False);
        Assert.That(IsBrowsable(nameof(MossMerchantConfiguration.Defaults)), Is.False);
        Assert.That(IsBrowsable(nameof(MossMerchantConfiguration.RewardGroups)), Is.False);
        Assert.That(IsBrowsable(nameof(MossMerchantConfiguration.Timetable)), Is.True);
        Assert.That(IsBrowsable(nameof(MossMerchantConfiguration.MerchantNumber)), Is.True);
    }

    /// <summary>
    /// Tests that a stored configuration without reward groups, e.g. one which was saved before the rewards
    /// were part of it, gets the default groups, while explicitly empty groups stay empty.
    /// </summary>
    [Test]
    public void MissingRewardGroupsGetDefaultsButEmptyGroupsStayEmpty()
    {
        var withoutGroups = System.Text.Json.JsonSerializer.Deserialize<MossMerchantConfiguration>("{\"MerchantNumber\":492}")!;
        var emptyGroups = System.Text.Json.JsonSerializer.Deserialize<MossMerchantConfiguration>("{\"RewardGroups\":[]}")!;

        Assert.That(withoutGroups.RewardGroups, Has.Count.EqualTo(5));
        Assert.That(withoutGroups.Price, Is.EqualTo(MossMerchantConfiguration.DefaultPrice));
        Assert.That(emptyGroups.RewardGroups, Is.Empty);
    }

    /// <summary>
    /// Tests that the configuration, including the overrides, survives serialization.
    /// </summary>
    [Test]
    public void ConfigurationSurvivesSerialization()
    {
        var configuration = (MossMerchantConfiguration)new MossMerchantPlugIn().CreateDefaultConfig();
        configuration.Price = 123;
        configuration.Defaults.SkillChancePercentage = 77;

        var copy = System.Text.Json.JsonSerializer.Deserialize<MossMerchantConfiguration>(System.Text.Json.JsonSerializer.Serialize(configuration))!;

        Assert.That(copy.Price, Is.EqualTo(123));
        Assert.That(copy.Defaults.SkillChancePercentage, Is.EqualTo(77));
        Assert.That(copy.RewardGroups.Select(group => group.Rewards.Count), Is.EqualTo(configuration.RewardGroups.Select(group => group.Rewards.Count)));
        Assert.That(copy.RewardGroups.SelectMany(group => group.Rewards).Sum(reward => reward.OverrideCount), Is.EqualTo(configuration.RewardGroups.SelectMany(group => group.Rewards).Sum(reward => reward.OverrideCount)));
        Assert.That(copy.Timetable, Is.EqualTo(configuration.Timetable));
    }

    private static byte MossGroup => MossMerchantItemConstants.MossStaff.Group;

    private static short MossNumber => MossMerchantItemConstants.MossSwordMaceSpear.Number!.Value;

    private static async ValueTask<Player> CreatePlayerWithRewardDefinitionAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Money = (int)PlayerMoney;
        player.GameContext.Configuration.Items.Add(new BasicModel.ItemDefinition
        {
            Group = RewardGroup,
            Number = RewardNumber,
            Width = 1,
            Height = 1,
            Durability = 20,
            MaximumItemLevel = 15,
        });
        return player;
    }

    private static async ValueTask<Player> CreatePlayerInWorldAsync()
    {
        var player = await CreatePlayerWithRewardDefinitionAsync().ConfigureAwait(false);
        player.SelectedCharacter!.Name = "Tester";
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        await player.GameContext.AddPlayerAsync(player).ConfigureAwait(false);
        return player;
    }

    private static MossMerchantConfiguration CreateConfiguration(long price, bool announce = false)
    {
        var group = new MossRewardGroup { MossItemGroup = MossGroup, MossItemNumber = MossNumber };
        group.Rewards.Add(new MossRewardItem { ItemGroup = RewardGroup, ItemNumber = RewardNumber, Weight = 1, Announce = announce });
        return new MossMerchantConfiguration
        {
            Price = price,
            Defaults = new MossRewardProfile { MaximumLevel = 0 },
            RewardGroups = [group],
        };
    }

    private static void RegisterPlugIn(Player player, MossMerchantConfiguration? configuration)
    {
        var plugIn = new MossMerchantPlugIn { Configuration = configuration };
        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<INpcItemPurchasePlugIn>(plugIn);
    }

    private static ItemDefinition CreateMossDefinition()
    {
        var definition = CreateNormalDefinition();
        definition.Group = MossGroup;
        definition.Number = MossNumber;
        return definition;
    }

    private static ItemDefinition CreateNormalDefinition()
    {
        return new ItemDefinition
        {
            Group = 15,
            Number = 1,
            Value = NormalStorePrice,
            PriceDefinition = new BasicModel.ItemPriceDefinition { BasePriceFormula = "value" },
            Width = 1,
            Height = 1,
            Durability = 10,
        };
    }

    private static Item CreateStoreItem(ItemDefinition definition)
    {
        var item = CreateItem(definition);
        item.ItemSlot = StoreSlot;
        return item;
    }

    private static Item CreateItem(ItemDefinition definition)
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        item.Object.Definition = definition;
        item.Object.Durability = definition.Durability;
        return item.Object;
    }

    private static NonPlayerCharacter CreateMerchant(NpcWindow window, Item storeItem)
    {
        var store = new Mock<ItemStorage>();
        store.SetupAllProperties();
        store.Setup(s => s.Items).Returns(new List<Item> { storeItem });
        return new NonPlayerCharacter(null!, new MonsterDefinition { NpcWindow = window, MerchantStore = store.Object }, null!);
    }
}
