// <copyright file="PlayerDropsItemAfterDeathPlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the <see cref="PlayerDropsItemAfterDeathPlugIn"/>.
/// </summary>
[TestFixture]
public class PlayerDropsItemAfterDeathPlugInTest
{
    private const byte EquipmentSlot = 0;
    private const byte InventorySlot = 20;

    /// <summary>
    /// A player killer drops one item of its inventory when the configured chance applies.
    /// </summary>
    [Test]
    public async ValueTask PlayerKillerDropsItemAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.Null);
        Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().Single().Item.Definition, Is.SameAs(item.Definition));
    }

    /// <summary>
    /// No item drops when the configured chance of the state is zero.
    /// </summary>
    [TestCase(HeroState.New)]
    [TestCase(HeroState.Hero)]
    [TestCase(HeroState.LightHero)]
    public async ValueTask HeroStatesDoNotDropItemsAsync(HeroState state)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = state;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        var plugIn = new PlayerDropsItemAfterDeathPlugIn();
        await plugIn.AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
        Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>(), Is.Empty);
    }

    /// <summary>
    /// The drop chance is taken from the entry of the state of the killed player.
    /// </summary>
    [Test]
    public async ValueTask UsesChanceOfThePlayersStateAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller2ndStage;
        await player.Inventory!.AddItemAsync(InventorySlot, CreateItem()).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKillWarning, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.Not.Null);
    }

    /// <summary>
    /// The death penalty protection prevents the item drop.
    /// </summary>
    [Test]
    public async ValueTask ProtectionPreventsDropAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        player.Attributes!.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.DeathPenaltyProtection);
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// Items which can't be dropped are not selected.
    /// </summary>
    [Test]
    public async ValueTask SkipsItemsWhichCanNotDropAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(definition => definition.IsDroppable = false);
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
        Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>(), Is.Empty);
    }

    /// <summary>
    /// A player killer drops a piece of equipment first.
    /// </summary>
    [Test]
    public async ValueTask PrefersEquippedItemAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var equipped = CreateItem();
        await player.Inventory!.AddItemAsync(EquipmentSlot, equipped).ConfigureAwait(false);
        await player.Inventory.AddItemAsync(InventorySlot, CreateItem()).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(EquipmentSlot), Is.Null);
        Assert.That(player.Inventory.GetItem(InventorySlot), Is.Not.Null);
    }

    /// <summary>
    /// Excellent items are only dropped when the configuration allows it.
    /// </summary>
    /// <param name="allow">If set to <c>true</c>, excellent items can be dropped.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask ExcellentItemDependsOnConfigurationAsync(bool allow)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(configureItem: item => item.ItemOptions.Add(new ItemOptionLink { ItemOption = new IncreasableItemOption { OptionType = ItemOptionTypes.Excellent } }));
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100, c => c.AllowExcellentItems = allow).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), allow ? Is.Null : Is.SameAs(item));
    }

    /// <summary>
    /// Ancient items are only dropped when the configuration allows it.
    /// </summary>
    /// <param name="allow">If set to <c>true</c>, ancient items can be dropped.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask AncientItemDependsOnConfigurationAsync(bool allow)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(configureItem: item => item.ItemSetGroups.Add(new ItemOfItemSet { AncientSetDiscriminator = 1 }));
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100, c => c.AllowAncientItems = allow).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), allow ? Is.Null : Is.SameAs(item));
    }

    /// <summary>
    /// Items with a harmony option are only dropped when the configuration allows it.
    /// </summary>
    /// <param name="allow">If set to <c>true</c>, items with a harmony option can be dropped.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask HarmonyOptionItemDependsOnConfigurationAsync(bool allow)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(configureItem: item => item.ItemOptions.Add(new ItemOptionLink { ItemOption = new IncreasableItemOption { OptionType = ItemOptionTypes.HarmonyOption } }));
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100, c => c.AllowHarmonyOptionItems = allow).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), allow ? Is.Null : Is.SameAs(item));
    }

    /// <summary>
    /// Time-limited items, expired or not, are only dropped when the configuration allows it.
    /// </summary>
    /// <param name="expired">If set to <c>true</c>, the item has expired.</param>
    /// <param name="allow">If set to <c>true</c>, time-limited items can be dropped.</param>
    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public async ValueTask TimeLimitedItemDependsOnConfigurationAsync(bool expired, bool allow)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(configureItem: item => item.ExpiresAt = expired ? DateTime.UtcNow.AddDays(-1) : DateTime.UtcNow.AddDays(1));
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100, c => c.AllowTimeLimitedItems = allow).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), allow ? Is.Null : Is.SameAs(item));
    }

    /// <summary>
    /// Items in the excluded list do not drop, other items do.
    /// </summary>
    /// <param name="excluded">If set to <c>true</c>, the item is in the excluded list.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask ExcludedItemDependsOnConfigurationAsync(bool excluded)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100, c =>
        {
            if (excluded)
            {
                c.ExcludedItems.Add(item.Definition!);
            }
        }).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), excluded ? Is.SameAs(item) : Is.Null);
    }

    /// <summary>
    /// Items of the configured excluded groups are not dropped by default.
    /// </summary>
    /// <param name="group">The item group.</param>
    [TestCase((byte)12)]
    [TestCase((byte)13)]
    [TestCase((byte)14)]
    [TestCase((byte)15)]
    public async ValueTask ExcludedItemGroupsAreExcludedByDefaultAsync(byte group)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(definition => definition.Group = group);
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// Items of a group which is not excluded are dropped by default.
    /// </summary>
    [Test]
    public async ValueTask NonExcludedItemGroupDropsByDefaultAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(definition => definition.Group = 0);
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.Null);
    }

    /// <summary>
    /// Items of a configured excluded group are only dropped when the group is removed from the excluded groups.
    /// </summary>
    /// <param name="group">The item group.</param>
    /// <param name="excluded">If set to <c>true</c>, the group is excluded from the drop.</param>
    [TestCase((byte)12, true)]
    [TestCase((byte)12, false)]
    [TestCase((byte)13, true)]
    [TestCase((byte)13, false)]
    [TestCase((byte)14, true)]
    [TestCase((byte)14, false)]
    [TestCase((byte)15, true)]
    [TestCase((byte)15, false)]
    public async ValueTask ExcludedItemGroupDependsOnConfigurationAsync(byte group, bool excluded)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(definition => definition.Group = group);
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100, c =>
        {
            if (excluded)
            {
                c.ExcludedItemGroups.Add((ItemGroups)group);
            }
            else
            {
                c.ExcludedItemGroups.Remove((ItemGroups)group);
            }
        }).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), excluded ? Is.SameAs(item) : Is.Null);
    }

    /// <summary>
    /// Wings are controlled by their item group, which contains both wing groups.
    /// </summary>
    /// <param name="group">The item group of the wing.</param>
    /// <param name="excluded">If set to <c>true</c>, the group is excluded from the drop.</param>
    [TestCase((byte)12, true)]
    [TestCase((byte)12, false)]
    [TestCase((byte)13, true)]
    [TestCase((byte)13, false)]
    public async ValueTask WingItemDependsOnGroupConfigurationAsync(byte group, bool excluded)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var wingSlot = new Mock<ItemSlotType>();
        wingSlot.Setup(s => s.ItemSlots).Returns(new List<int> { InventoryConstants.WingsSlot });
        var wing = CreateItem(definition =>
        {
            definition.Group = group;
            definition.Number = 2;
            definition.Width = 5;
            definition.Height = 2;
            definition.MaximumItemLevel = 15;
            definition.Durability = 200;
            definition.ItemSlot = wingSlot.Object;
        });
        await player.Inventory!.AddItemAsync(InventorySlot, wing).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100, c =>
        {
            if (excluded)
            {
                c.ExcludedItemGroups.Add((ItemGroups)group);
            }
            else
            {
                c.ExcludedItemGroups.Remove((ItemGroups)group);
            }
        }).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), excluded ? Is.SameAs(wing) : Is.Null);
    }

    /// <summary>
    /// Items above the configured maximum level are excluded.
    /// </summary>
    /// <param name="level">The item level.</param>
    /// <param name="drops">If set to <c>true</c>, the item drops.</param>
    [TestCase(6, true)]
    [TestCase(7, false)]
    public async ValueTask ItemLevelLimitAsync(byte level, bool drops)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem(configureItem: item => item.Level = level);
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), drops ? Is.Null : Is.SameAs(item));
    }

    /// <summary>
    /// A template player drops no item and does not log a successful death drop.
    /// </summary>
    [Test]
    public async ValueTask TemplatePlayerDoesNotDropItemAsync()
    {
        var (player, logs) = await CreatePlayerWithRecordingLoggerAsync().ConfigureAwait(false);
        player.Account!.IsTemplate = true;
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
        Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>(), Is.Empty);
        Assert.That(logs.Entries.Any(e => e.Level == LogLevel.Information && e.Message.Contains("when it died", StringComparison.Ordinal)), Is.False);
    }

    /// <summary>
    /// A manual drop of a template player is refused with a failure result and does not drop the item.
    /// </summary>
    [Test]
    public async ValueTask TemplatePlayerManualDropIsRefusedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Account!.IsTemplate = true;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        var target = new Point(10, 10);

        await new DropItemAction().DropItemAsync(player, InventorySlot, target).ConfigureAwait(false);

        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemDropResultPlugIn>()!).Verify(v => v.ItemDropResultAsync(InventorySlot, false), Times.Once);
        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
        Assert.That(player.CurrentMap!.GetDropsInRange(target, 5).OfType<DroppedItem>(), Is.Empty);
    }

    /// <summary>
    /// A manual drop of a template player does not invoke drop plug-ins.
    /// </summary>
    [Test]
    public async ValueTask TemplatePlayerManualDropDoesNotInvokeItemDropPlugInsAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Account!.IsTemplate = true;
        var dropPlugIn = new RecordingItemDropPlugIn();
        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IItemDropPlugIn>(dropPlugIn);
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        var target = new Point(10, 10);

        await new DropItemAction().DropItemAsync(player, InventorySlot, target).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(dropPlugIn.WasCalled, Is.False);
            Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
            Assert.That(player.CurrentMap!.GetDropsInRange(target, 5).OfType<DroppedItem>(), Is.Empty);
        });
    }

    /// <summary>
    /// The default configuration is valid.
    /// </summary>
    [Test]
    public void DefaultConfigurationIsValid()
    {
        var configuration = PlayerDropsItemAfterDeathPlugInConfiguration.CreateDefault();

        var results = Validate(configuration);

        Assert.That(results, Is.Empty);
    }

    /// <summary>
    /// A duplicate drop chance for the same hero state is rejected.
    /// </summary>
    [Test]
    public void DuplicateHeroStateIsRejected()
    {
        var configuration = new PlayerDropsItemAfterDeathPlugInConfiguration
        {
            DropChances =
            [
                new(HeroState.PlayerKiller1stStage, 20),
                new(HeroState.PlayerKiller1stStage, 30),
            ],
        };

        var results = Validate(configuration);

        Assert.That(results, Has.Count.EqualTo(1));
        Assert.That(results[0].MemberNames, Contains.Item(nameof(PlayerDropsItemAfterDeathPlugInConfiguration.DropChances)));
    }

    /// <summary>
    /// A drop chance outside of the range from 0 to 100 is rejected.
    /// </summary>
    /// <param name="chance">The configured chance in percent.</param>
    /// <param name="valid">If set to <c>true</c>, the configuration is valid.</param>
    [TestCase(0.0, true)]
    [TestCase(100.0, true)]
    [TestCase(-0.01, false)]
    [TestCase(100.01, false)]
    public void ChancePercentageIsValidated(double chance, bool valid)
    {
        var configuration = new PlayerDropsItemAfterDeathPlugInConfiguration
        {
            DropChances = [new(HeroState.PlayerKiller1stStage, chance)],
        };

        var results = Validate(configuration);

        Assert.That(
            results.Any(result => result.MemberNames.Contains(nameof(PlayerDropsItemAfterDeathPlugInConfiguration.DropChance.ChancePercentage))),
            Is.EqualTo(!valid));
    }

    /// <summary>
    /// A null entry in the drop chance list is rejected.
    /// </summary>
    [Test]
    public void NullDropChanceEntryIsRejected()
    {
        var configuration = new PlayerDropsItemAfterDeathPlugInConfiguration
        {
            DropChances = [null!],
        };

        var results = Validate(configuration);

        Assert.That(results, Has.Count.EqualTo(1));
        Assert.That(results[0].MemberNames, Contains.Item(nameof(PlayerDropsItemAfterDeathPlugInConfiguration.DropChances)));
    }

    /// <summary>
    /// A chance strictly between 0 and 100 uses the probability path.
    /// </summary>
    [Test]
    public async ValueTask ChanceStrictlyBetweenZeroAndOneHundredUsesTheProbabilityPathAsync()
    {
        var seeds = Enumerable.Range(0, 100)
            .Select(seed => (Seed: seed, Roll: new Random(seed).NextDouble()))
            .ToList();
        var droppingSeed = seeds.First(s => s.Roll <= 0.5).Seed;
        var keepingSeed = seeds.First(s => s.Roll > 0.5).Seed;

        foreach (var (seed, expectedDrop) in new[] { (droppingSeed, true), (keepingSeed, false) })
        {
            var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
            player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
            var item = CreateItem();
            await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

            Rand.UseSeed(seed);
            try
            {
                await CreatePlugIn(HeroState.PlayerKiller1stStage, 50).AttackableGotKilledAsync(player, null).ConfigureAwait(false);
            }
            finally
            {
                Rand.UseSeed(null);
            }

            Assert.That(player.Inventory.GetItem(InventorySlot), expectedDrop ? Is.Null : Is.SameAs(item), $"Seed {seed} should {(expectedDrop ? "drop" : "keep")} the item.");
        }
    }

    /// <summary>
    /// The item is dropped as it is, without the plug-ins which handle manual drops.
    /// </summary>
    [Test]
    public async ValueTask DropsRawItemWithoutUsingItemDropPlugInsAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var dropPlugIn = new RecordingItemDropPlugIn();
        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IItemDropPlugIn>(dropPlugIn);
        var item = CreateItem(definition =>
        {
            definition.Group = 14;
            definition.Number = 11; // Box of Luck
        });
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100, c => c.ExcludedItemGroups.Remove(ItemGroups.Misc2)).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(dropPlugIn.WasCalled, Is.False);
        Assert.That(player.Inventory.GetItem(InventorySlot), Is.Null);
        Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().Single().Item.Definition, Is.SameAs(item.Definition));
    }

    /// <summary>
    /// A duel prevents the item drop.
    /// </summary>
    [Test]
    public async ValueTask DuelPreventsDropAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        killer.DuelRoom = new DuelRoom(new BasicModel.DuelArea { Index = 0 }, killer, player)
        {
            State = DuelState.DuelStarted,
        };
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, killer).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// A kill by a pet or summon of the duel opponent is exempt like a kill by the opponent itself.
    /// </summary>
    [Test]
    public async ValueTask DuelPreventsDropForKillBySurrogateAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var owner = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        owner.DuelRoom = new DuelRoom(new BasicModel.DuelArea { Index = 0 }, owner, player)
        {
            State = DuelState.DuelStarted,
        };
        var surrogate = new Mock<IAttacker>();
        surrogate.As<IPlayerSurrogate>().SetupGet(s => s.Owner).Returns(owner);
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, surrogate.Object).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// Items of the personal store are not dropped.
    /// </summary>
    [Test]
    public async ValueTask PersonalStoreItemIsNotDroppedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var slot = InventoryConstants.FirstStoreItemSlotIndex;
        var item = CreateItem(configureItem: i => i.ItemSlot = slot);
        Assert.That(await player.ShopStorage!.AddItemAsync(slot, item).ConfigureAwait(false), Is.True);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.ShopStorage.GetItem(slot), Is.SameAs(item));
    }

    /// <summary>
    /// By default, players in a normal state do not drop items.
    /// </summary>
    [Test]
    public void DefaultConfigurationHasNoDropChanceForNormalState()
    {
        var configuration = PlayerDropsItemAfterDeathPlugInConfiguration.CreateDefault();

        var normal = configuration.DropChances.Single(chance => chance.State == HeroState.Normal);

        Assert.That(normal.ChancePercentage, Is.Zero);
    }

    /// <summary>
    /// An ongoing guild war between opposing teams prevents the item drop.
    /// </summary>
    [Test]
    public async ValueTask GuildWarPreventsDropAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var score = new GuildWarScore();
        killer.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.First, killer)
        {
            State = GuildWarState.Started,
        };
        player.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.Second, null)
        {
            State = GuildWarState.Started,
        };
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, killer).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// A guild war which is not started yet or has ended does not prevent the item drop.
    /// </summary>
    /// <param name="state">The state of the guild war.</param>
    [TestCase(GuildWarState.Requested)]
    [TestCase(GuildWarState.Ended)]
    public async ValueTask InactiveGuildWarDoesNotPreventDropAsync(GuildWarState state)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var score = new GuildWarScore();
        killer.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.First, killer)
        {
            State = state,
        };
        player.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.Second, null)
        {
            State = state,
        };
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, killer).ConfigureAwait(false);

        await WaitForAsync(
            () => player.Inventory.GetItem(InventorySlot) is null
                  && player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().Any(),
            "The item should drop in a guild war which is not started.").ConfigureAwait(false);
        Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().ToArray(), Has.Length.EqualTo(1));
    }

    /// <summary>
    /// Members of the same guild war team do not suppress the item drop.
    /// </summary>
    [Test]
    public async ValueTask SameGuildWarTeamDoesNotPreventDropAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var score = new GuildWarScore();
        killer.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.First, killer)
        {
            State = GuildWarState.Started,
        };
        player.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.First, null)
        {
            State = GuildWarState.Started,
        };
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, killer).ConfigureAwait(false);

        await WaitForAsync(
            () => player.Inventory.GetItem(InventorySlot) is null
                  && player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().Any(),
            "The item should drop for members of the same guild war team.").ConfigureAwait(false);
        Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().ToArray(), Has.Length.EqualTo(1));
    }

    /// <summary>
    /// Killing an outlaw is allowed for the killer's state, but the outlaw still drops an item.
    /// </summary>
    [Test]
    public async ValueTask KillingAnOutlawDropsItemAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, killer).ConfigureAwait(false);

        await WaitForAsync(
            () => player.Inventory.GetItem(InventorySlot) is null
                  && player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().Any(),
            "The outlaw should still drop the item.").ConfigureAwait(false);
        Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().ToArray(), Has.Length.EqualTo(1));
    }

    /// <summary>
    /// Killing a member of a rival guild prevents the item drop.
    /// </summary>
    [Test]
    public async ValueTask RivalGuildPreventsDropAsync()
    {
        const uint killerGuildId = 10;
        const uint victimGuildId = 20;
        var persistenceProvider = new InMemoryPersistenceContextProvider();
        var gameConfiguration = new BasicModel.GameConfiguration();
        gameConfiguration.Maps.Add(new BasicModel.GameMapDefinition());
        var mapInitializer = new MapInitializer(gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var serverContext = new GameServerContext(
            new BasicModel.GameServerDefinition
            {
                GameConfiguration = gameConfiguration,
                ServerConfiguration = new BasicModel.GameServerConfiguration(),
            },
            new Mock<IGuildServer>().Object,
            new Mock<IEventPublisher>().Object,
            new Mock<ILoginServer>().Object,
            new Mock<IFriendServer>().Object,
            persistenceProvider,
            mapInitializer,
            new NullLoggerFactory(),
            new PlugInManager([], new NullLoggerFactory(), null, null),
            NullDropGenerator.Instance,
            new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = serverContext.PlugInManager;
        mapInitializer.PathFinderPool = serverContext.PathFinderPool;
        var victim = await PlayerTestHelper.CreatePlayerAsync(serverContext).ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(serverContext).ConfigureAwait(false);
        victim.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        killer.GuildStatus = new GuildMemberStatus(killerGuildId, GuildPosition.GuildMaster);
        victim.GuildStatus = new GuildMemberStatus(victimGuildId, GuildPosition.GuildMaster);
        serverContext.UpdateGuildHostility(killerGuildId, [killerGuildId], victimGuildId, [victimGuildId], true);
        var item = CreateItem();
        await victim.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);

        Assert.That(victim.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// Killing in self-defense prevents the item drop.
    /// </summary>
    [Test]
    public async ValueTask SelfDefensePreventsDropAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKillWarning;
        killer.GameContext.SelfDefenseState[(player, killer)] = DateTime.UtcNow.AddMinutes(1);
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKillWarning, 100).AttackableGotKilledAsync(player, killer).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// A mini game prevents the item drop.
    /// </summary>
    [Test]
    public async ValueTask MiniGamePreventsDropAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        await using var miniGame = CreatePlayerKillingMiniGame(player);
        player.CurrentMiniGame = miniGame;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, killer).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// A kill which a plug-in exempts from the player killer penalty prevents the item drop.
    /// </summary>
    [Test]
    public async ValueTask PenaltyExemptionPreventsDropAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IPlayerKillPenaltyExemptionPlugIn>(new AlwaysExemptPlugIn());
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, killer).ConfigureAwait(false);

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
    }

    /// <summary>
    /// The death drop mutates the inventory and saves only while holding the victim's persistence lock.
    /// </summary>
    [Test]
    public async ValueTask DeathDropWaitsForVictimsPersistenceLockAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        var acquired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var holder = Task.Run(() => player.RunPersistenceExclusiveAsync(async () =>
        {
            acquired.SetResult();
            await release.Task.ConfigureAwait(false);
        }).AsTask());
        try
        {
            await acquired.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            var dropTask = CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).AsTask();

            Assert.That(dropTask.IsCompleted, Is.False, "The death drop must not complete while another flow holds the victim's persistence lock.");
            Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item), "The inventory must not be mutated before the victim's lock is acquired.");

            release.SetResult();
            await holder.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            await dropTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        finally
        {
            release.TrySetResult();
            await holder.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }

        Assert.That(player.Inventory.GetItem(InventorySlot), Is.Null);
    }

    /// <summary>
    /// The drop of another player's death is detached from the killer's persistence lock and still waits for the victim's lock.
    /// </summary>
    [Test]
    public async ValueTask DeathDropOfAnotherPlayerIsDetachedFromKillersLockAsync()
    {
        var victim = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var killer = await PlayerTestHelper.CreatePlayerAsync(victim.GameContext).ConfigureAwait(false);
        victim.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await victim.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        var acquired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var holder = Task.Run(() => victim.RunPersistenceExclusiveAsync(async () =>
        {
            acquired.SetResult();
            await release.Task.ConfigureAwait(false);
        }).AsTask());
        try
        {
            await acquired.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            await killer.RunPersistenceExclusiveAsync(async () =>
            {
                var dropTask = CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(victim, killer).AsTask();
                await dropTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }).ConfigureAwait(false);

            Assert.That(victim.Inventory.GetItem(InventorySlot), Is.SameAs(item), "The drop must still wait for the victim's lock.");
        }
        finally
        {
            release.TrySetResult();
            await holder.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }

        await WaitForAsync(
            () => victim.Inventory.GetItem(InventorySlot) is null
                  && victim.CurrentMap!.GetDropsInRange(victim.Position, 5).OfType<DroppedItem>().Any(),
            "The detached death drop did not complete after the victim's lock was released.").ConfigureAwait(false);
    }

    /// <summary>
    /// Leaving the map during the save does not throw and uses the map captured before the save.
    /// </summary>
    [Test]
    public async ValueTask DropUsesCapturedMapWhenPlayerLeavesDuringSaveAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        var map = player.CurrentMap!;
        ((InMemoryContext)player.PersistenceContext).SavedChanges += (_, _) => player.SetCurrentMapSilently(null);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.That(player.CurrentMap, Is.Null);
        Assert.That(player.Inventory.GetItem(InventorySlot), Is.Null);
        Assert.That(map.GetDropsInRange(player.Position, 5).OfType<DroppedItem>().Single().Item.Definition, Is.SameAs(item.Definition));
    }

    /// <summary>
    /// A failed save returns the failed result, restores the item and logs an error.
    /// </summary>
    [Test]
    public async ValueTask FailedSaveRestoresItemAndReturnsFailedResultAsync()
    {
        var (player, logs) = await CreatePlayerWithRecordingLoggerAsync().ConfigureAwait(false);
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        ((InMemoryContext)player.PersistenceContext).SavedChanges += (_, _) => throw new InvalidOperationException("Simulated save failure.");

        var result = await player.DropInventoryItemOnGroundAsync(item, player.Position).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(ItemDropResult.Failed));
            Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
            Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>(), Is.Empty);
            Assert.That(logs.Entries.Any(e => e.Level == LogLevel.Error && e.Message.Contains("Couldn't save before dropping", StringComparison.Ordinal)), Is.True);
        });
    }

    /// <summary>
    /// A failed save during a death drop does not log a successful drop.
    /// </summary>
    [Test]
    public async ValueTask FailedSaveDoesNotLogSuccessfulDeathDropAsync()
    {
        var (player, logs) = await CreatePlayerWithRecordingLoggerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        ((InMemoryContext)player.PersistenceContext).SavedChanges += (_, _) => throw new InvalidOperationException("Simulated save failure.");

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.Inventory.GetItem(InventorySlot), Is.SameAs(item));
            Assert.That(player.CurrentMap!.GetDropsInRange(player.Position, 5).OfType<DroppedItem>(), Is.Empty);
            Assert.That(logs.Entries.Any(e => e.Level == LogLevel.Information && e.Message.Contains("when it died", StringComparison.Ordinal)), Is.False);
        });
    }

    /// <summary>
    /// A successful death drop is logged exactly once with its context.
    /// </summary>
    [Test]
    public async ValueTask SuccessfulDeathDropLogsOnceWithContextAsync()
    {
        var (player, logs) = await CreatePlayerWithRecordingLoggerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);

        await CreatePlugIn(HeroState.PlayerKiller1stStage, 100).AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        var successLogs = logs.Entries
            .Where(e => e.Level == LogLevel.Information && e.Message.Contains("dropped", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.That(successLogs, Has.Count.EqualTo(1));
        Assert.That(successLogs[0].Message, Does.Contain(nameof(HeroState.PlayerKiller1stStage)));
    }

    /// <summary>
    /// Null collections from JSON are normalized, so the plug-in and selector don't throw.
    /// </summary>
    [Test]
    public async ValueTask NullCollectionsFromJsonAreNormalizedAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;
        var item = CreateItem();
        await player.Inventory!.AddItemAsync(InventorySlot, item).ConfigureAwait(false);
        var configuration = JsonSerializer.Deserialize<PlayerDropsItemAfterDeathPlugInConfiguration>(
            """{"DropChances":[{"State":"PlayerKiller1stStage","ChancePercentage":100}],"ExcludedItems":null,"ExcludedItemGroups":null}""",
            new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } })!;
        var plugIn = new PlayerDropsItemAfterDeathPlugIn { Configuration = configuration };

        await plugIn.AttackableGotKilledAsync(player, null).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(configuration.ExcludedItems, Is.Empty);
            Assert.That(configuration.ExcludedItemGroups, Is.Empty);
            Assert.That(player.Inventory.GetItem(InventorySlot), Is.Null);
        });
    }

    private static async ValueTask<(Player Player, RecordingLogger Logs)> CreatePlayerWithRecordingLoggerAsync()
    {
        var logs = new RecordingLogger();
        var loggerFactory = new Mock<ILoggerFactory>();
        loggerFactory.Setup(factory => factory.CreateLogger(It.IsAny<string>())).Returns(logs);
        var gameConfiguration = PlayerTestHelper.CreateGameConfiguration();
        var mapInitializer = new MapInitializer(gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var gameContext = new GameContext(
            gameConfiguration,
            new InMemoryPersistenceContextProvider(),
            mapInitializer,
            loggerFactory.Object,
            new PlugInManager(null, new NullLoggerFactory(), null, null),
            NullDropGenerator.Instance,
            new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        return (player, logs);
    }

    private static async ValueTask WaitForAsync(Func<bool> condition, string message)
    {
        var timeout = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.That(DateTime.UtcNow, Is.LessThan(timeout), message);
            await Task.Delay(10).ConfigureAwait(false);
        }
    }

    private static List<ValidationResult> Validate(PlayerDropsItemAfterDeathPlugInConfiguration configuration)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(configuration, new ValidationContext(configuration), results, validateAllProperties: true);
        return results;
    }

    private static PlayerDropsItemAfterDeathPlugIn CreatePlugIn(HeroState state, double chance, Action<PlayerDropsItemAfterDeathPlugInConfiguration>? configure = null)
    {
        var configuration = new PlayerDropsItemAfterDeathPlugInConfiguration { DropChances = [new(state, chance)] };
        configure?.Invoke(configuration);
        return new() { Configuration = configuration };
    }

    private static MiniGameContext CreatePlayerKillingMiniGame(Player player)
    {
        var definition = new BasicModel.MiniGameDefinition
        {
            Entrance = new BasicModel.ExitGate { Map = player.CurrentMap!.Definition },
            EnterDuration = TimeSpan.FromHours(1),
        };
        var initializer = new Mock<IMapInitializer>();
        initializer.Setup(value => value.CreateGameMap(It.IsAny<GameMapDefinition>()))
            .Returns<GameMapDefinition>(map => new GameMap(map, TimeSpan.FromMinutes(1), 16));
        return new PlayerKillingMiniGameContext(new MiniGameMapKey(0, 0, string.Empty), definition, player.GameContext, initializer.Object);
    }

    private static Item CreateItem(Action<ItemDefinition>? configureDefinition = null, Action<Item>? configureItem = null)
    {
        var definitionMock = new Mock<ItemDefinition>();
        definitionMock.SetupAllProperties();
        definitionMock.Setup(d => d.BasePowerUpAttributes).Returns(new List<ItemBasePowerUpDefinition>());
        definitionMock.Setup(d => d.PossibleItemSetGroups).Returns(new List<ItemSetGroup>());
        definitionMock.Setup(d => d.PossibleItemOptions).Returns(new List<ItemOptionDefinition>());
        var definition = definitionMock.Object;
        definition.Width = 1;
        definition.Height = 1;
        definition.Durability = 10;
        configureDefinition?.Invoke(definition);

        var itemMock = new Mock<Item>();
        itemMock.SetupAllProperties();
        itemMock.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        itemMock.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        var item = itemMock.Object;
        item.Definition = definition;
        item.Durability = 1;
        configureItem?.Invoke(item);
        return item;
    }

    /// <summary>
    /// A mini game which allows player killing.
    /// </summary>
    private sealed class PlayerKillingMiniGameContext : MiniGameContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PlayerKillingMiniGameContext"/> class.
        /// </summary>
        /// <param name="key">The key of this context.</param>
        /// <param name="definition">The definition of the mini game.</param>
        /// <param name="gameContext">The game context to which this game belongs.</param>
        /// <param name="mapInitializer">The map initializer, which is used when the event starts.</param>
        public PlayerKillingMiniGameContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
            : base(key, definition, gameContext, mapInitializer)
        {
        }

        /// <inheritdoc />
        public override bool AllowPlayerKilling => true;
    }

    /// <summary>
    /// A plug-in which exempts every attack from the player killer penalty.
    /// </summary>
    [Guid("D3E8B4E7-6B4E-4F6B-9D5E-3B0A5E6F7C81")]
    private sealed class AlwaysExemptPlugIn : IPlayerKillPenaltyExemptionPlugIn
    {
        /// <inheritdoc />
        public void CheckExemption(Player attacker, Player defender, PlayerKillPenaltyExemptionArgs eventArgs)
        {
            eventArgs.IsExempted = true;
        }
    }

    /// <summary>
    /// A logger which records its log entries.
    /// </summary>
    private sealed class RecordingLogger : ILogger
    {
        /// <summary>
        /// Gets the recorded log entries.
        /// </summary>
        public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel) => true;

        /// <inheritdoc />
        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            this.Entries.Enqueue((logLevel, formatter(state, exception)));
        }
    }

    /// <summary>
    /// A plug-in which records that it was asked to handle a manual item drop.
    /// </summary>
    [Guid("A3B1C7D2-4E5F-4A6B-8C9D-0E1F2A3B4C5D")]
    private sealed class RecordingItemDropPlugIn : IItemDropPlugIn
    {
        /// <summary>
        /// Gets a value indicating whether the plug-in was called.
        /// </summary>
        public bool WasCalled { get; private set; }

        /// <inheritdoc />
        public ValueTask HandleItemDropAsync(Player player, Item item, Point target, IItemDropPlugIn.ItemDropArguments dropArgs)
        {
            this.WasCalled = true;
            dropArgs.WasHandled = true;
            dropArgs.Success = false;
            return ValueTask.CompletedTask;
        }
    }
}
