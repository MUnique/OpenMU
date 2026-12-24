// <copyright file="GameDataOperationsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Text.Json.Nodes;
using System.Threading;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Drops;

/// <summary>
/// Tests the operations about the sources of items, the impact of drop groups, recipes, warps and spawn areas.
/// </summary>
[TestFixture]
public sealed class GameDataOperationsTests
{
    private InMemoryPersistenceContextProvider _persistence = null!;
    private GameConfiguration _config = null!;
    private InMemoryAdminAuditRepository _audit = null!;
    private ItemDefinition _jewel = null!;
    private ItemDefinition _box = null!;
    private MonsterDefinition _monster = null!;
    private MonsterDefinition _npc = null!;
    private GameMapDefinition _map = null!;
    private DropItemGroup _group = null!;
    private SimpleCraftingSettings _recipe = null!;
    private WarpInfo _warp = null!;
    private MonsterSpawnArea _spawn = null!;

    /// <summary>
    /// Creates a configuration in which one item has a source of each kind.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        this._audit = new InMemoryAdminAuditRepository();
        using var context = this._persistence.CreateNewContext();
        this._config = context.CreateNew<GameConfiguration>();
        this._config.MaximumLevel = 400;
        this._jewel = this.AddItem(context, 14, 13, "Jewel of Bless");
        this._box = this.AddItem(context, 14, 11, "Box of Luck;Heart of Love");

        this._group = context.CreateNew<DropItemGroup>();
        this._group.Description = "Jewels";
        this._group.Chance = 0.01;
        this._group.PossibleItems.Add(this._jewel);
        this._config.DropItemGroups.Add(this._group);

        this._monster = context.CreateNew<MonsterDefinition>();
        this._monster.Number = 3;
        this._monster.Designation = "Spider";
        this._monster.ObjectKind = NpcObjectKind.Monster;
        this._monster.NumberOfMaximumItemDrops = 1;
        var level = context.CreateNew<MonsterAttribute>();
        level.AttributeDefinition = Stats.Level;
        level.Value = 10;
        this._monster.Attributes.Add(level);
        this._config.Monsters.Add(this._monster);

        this._map = context.CreateNew<GameMapDefinition>();
        this._map.Name = "Lorencia";
        this._map.DropItemGroups.Add(this._group);
        this._spawn = context.CreateNew<MonsterSpawnArea>();
        this._spawn.MonsterDefinition = this._monster;
        this._spawn.GameMap = this._map;
        this._spawn.Quantity = 1;
        (this._spawn.X1, this._spawn.Y1, this._spawn.X2, this._spawn.Y2) = (10, 10, 11, 11);
        this._map.MonsterSpawns.Add(this._spawn);

        // Everything is blocked, except the rows from 0 to 10. The first three bytes are the header.
        this._map.TerrainData = Enumerable.Repeat((byte)0, 3).Concat(Enumerable.Range(0, 256 * 256).Select(i => (byte)(i / 256 <= 10 ? 0 : 4))).ToArray();
        this._config.Maps.Add(this._map);

        for (byte boxLevel = 0; boxLevel < 2; boxLevel++)
        {
            var boxGroup = context.CreateNew<ItemDropItemGroup>();
            boxGroup.SourceItemLevel = boxLevel;
            boxGroup.Chance = boxLevel == 0 ? 0.25 : 1;
            boxGroup.PossibleItems.Add(this._jewel);
            this._box.DropItems.Add(boxGroup);
        }

        this._npc = context.CreateNew<MonsterDefinition>();
        this._npc.Number = 238;
        this._npc.Designation = "Chaos Goblin";
        this._npc.ObjectKind = NpcObjectKind.PassiveNpc;
        this._npc.MerchantStore = context.CreateNew<ItemStorage>();
        var sold = context.CreateNew<Item>();
        sold.Definition = this._jewel;
        this._npc.MerchantStore.Items.Add(sold);
        var crafting = context.CreateNew<ItemCrafting>();
        crafting.Name = "Refinement";
        this._recipe = context.CreateNew<SimpleCraftingSettings>();
        this._recipe.Money = 1000;
        this._recipe.SuccessPercent = 49;
        var required = context.CreateNew<ItemCraftingRequiredItem>();
        required.PossibleItems.Add(this._jewel);
        this._recipe.RequiredItems.Add(required);
        var result = context.CreateNew<ItemCraftingResultItem>();
        result.ItemDefinition = this._jewel;
        this._recipe.ResultItems.Add(result);
        crafting.SimpleCraftingSettings = this._recipe;
        this._npc.ItemCraftings.Add(crafting);
        var quest = context.CreateNew<QuestDefinition>();
        quest.Name = "Treasure";
        var reward = context.CreateNew<QuestReward>();
        reward.RewardType = QuestRewardType.Item;
        reward.ItemReward = context.CreateNew<Item>();
        reward.ItemReward.Definition = this._jewel;
        quest.Rewards.Add(reward);
        this._npc.Quests.Add(quest);
        this._config.Monsters.Add(this._npc);

        this._warp = context.CreateNew<WarpInfo>();
        this._warp.Name = "Lorencia";
        this._warp.Costs = 2000;
        this._warp.LevelRequirement = 10;
        this._warp.Gate = context.CreateNew<ExitGate>();
        this._warp.Gate.Map = this._map;
        this._config.WarpList.Add(this._warp);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Each kind of source of an item is found, with the chance if there is one.
    /// </summary>
    [Test]
    public async Task FindsAllSourcesAsync()
    {
        var result = await this.CreateSources().FindAsync(14, 13, 0, 100, default).ConfigureAwait(false);
        var sources = result["items"]!.AsArray().Select(entry => (
            Kind: entry!["source"]!["kind"]!.GetValue<string>(),
            Name: entry["source"]!["name"]!.GetValue<string>(),
            Chance: entry["chance"]?.GetValue<double>())).ToList();
        Assert.That(sources, Is.EqualTo(new (string, string, double?)[]
        {
            ("Monster", "Spider", 0.01),
            ("Box", "Heart of Love", 1),
            ("Box", "Box of Luck", 0.25),
            ("Merchant", "Chaos Goblin", null),
            ("Crafting", "Refinement", null),
            ("CraftingIngredient", "Refinement", null),
            ("Quest", "Treasure", null),
        }).Using<(string Kind, string Name, double? Chance)>((a, b) => a.Kind == b.Kind && a.Name == b.Name && Math.Abs((a.Chance ?? -1) - (b.Chance ?? -1)) < 1e-9));
    }

    /// <summary>
    /// A source is found by its name or map, and lists its items.
    /// </summary>
    [Test]
    public async Task ListsItemsOfSourceAsync()
    {
        var operations = this.CreateSources();
        var found = (await operations.SearchSourcesAsync("lorencia", 0, 10, default).ConfigureAwait(false))["items"]!.AsArray().Single()!;
        var content = await operations.GetSourceAsync(found["key"]!.GetValue<string>(), 0, 10, default).ConfigureAwait(false);
        Assert.That(content["items"]!.AsArray().Single()!["name"]!.GetValue<string>(), Is.EqualTo("Jewel of Bless"));
        Assert.That(content["groups"]!.AsArray(), Has.Count.EqualTo(1));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.GetSourceAsync("monster:999:0", 0, 10, default).ConfigureAwait(false));
    }

    /// <summary>
    /// A drop group of a map affects the monsters of the map which match its conditions.
    /// </summary>
    [Test]
    public void ImpactFollowsConditions()
    {
        var usage = DropGroupUsageFinder.Find(this._config, this._group);
        Assert.That(usage.Monsters, Is.EqualTo(new[] { "Spider" }));
        Assert.That(usage.Maps, Is.EqualTo(new[] { "Lorencia" }));
        Assert.That(DropGroupUsageFinder.FindUnused(this._config, []), Is.Empty);

        this._group.Monster = this._npc;
        Assert.That(DropGroupUsageFinder.Find(this._config, this._group).Monsters, Is.Empty);

        this._map.DropItemGroups.Clear();
        Assert.That(DropGroupUsageFinder.FindUnused(this._config, []), Is.EqualTo(new[] { this._group }));
        Assert.That(DropGroupUsageFinder.FindUnused(this._config, [this._group.GetId()]), Is.Empty);

        var plugIn = new MUnique.OpenMU.Persistence.BasicModel.PlugInConfiguration { CustomConfiguration = $"{{\"group\":\"{this._group.GetId()}\"}}" };
        this._config.PlugInConfigurations.Add(plugIn);
        Assert.That(DropGroupUsageFinder.FindUnused(this._config, []), Is.Empty);
    }

    /// <summary>
    /// The usage of a group which was removed from a map includes the monsters which dropped it there.
    /// </summary>
    [Test]
    public void ImpactIncludesFormerMaps()
    {
        this._map.DropItemGroups.Clear();
        var usage = DropGroupUsageFinder.Find(this._config, this._group, new HashSet<GameMapDefinition> { this._map });
        Assert.That(usage.Monsters, Is.EqualTo(new[] { "Spider" }));
        Assert.That(usage.Maps, Is.EqualTo(new[] { "Lorencia" }));
    }

    /// <summary>
    /// The settings of a recipe belong to it, so they can't be replaced by the ones of another recipe.
    /// </summary>
    [Test]
    public void OwnedObjectIsNotPatchable()
    {
        Assert.That(ConfigurationPatch.Fields(typeof(ItemCrafting)).Select(field => field.Name), Has.No.Member(nameof(ItemCrafting.SimpleCraftingSettings)));
        Assert.That(ConfigurationPatch.Fields(typeof(DropItemGroup)).Select(field => field.Name), Has.Member(nameof(DropItemGroup.Monster)));

        // The fingerprints of older audit entries contain the store of a merchant, but not the settings of a recipe.
        Assert.That(ConfigurationPatch.Fields(typeof(MonsterDefinition)).Select(field => field.Name), Has.No.Member(nameof(MonsterDefinition.MerchantStore)));
        Assert.That(ConfigurationPatch.Snapshot(new MonsterDefinition(), typeof(MonsterDefinition)).ContainsKey(nameof(MonsterDefinition.MerchantStore)), Is.True);
        Assert.That(ConfigurationPatch.Snapshot(new ItemCrafting(), typeof(ItemCrafting)).ContainsKey(nameof(ItemCrafting.SimpleCraftingSettings)), Is.False);
    }

    /// <summary>
    /// The preview of a drop change tells what it affects.
    /// </summary>
    [Test]
    public async Task DropPreviewShowsImpactAsync()
    {
        var preview = await this.CreateTasks().DropsUpdateAsync(this._group.GetId(), 0.5, null, false, null, default).ConfigureAwait(false);
        Assert.That(preview["affects"]!["monsterCount"]!.GetValue<int>(), Is.EqualTo(1));
        Assert.That(preview["affects"]!["maps"]!.AsArray().Single()!.GetValue<string>(), Is.EqualTo("Lorencia"));
    }

    /// <summary>
    /// A spawn area without any usable position is refused; a partly usable one is reported.
    /// </summary>
    [Test]
    public async Task SpawnAreaIsCheckedAgainstTerrainAsync()
    {
        var operations = this.CreateTasks();
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.SpawnsUpdateAsync(this._spawn.GetId(), "{\"Y1\":50,\"Y2\":52}", false, null, default).ConfigureAwait(false));

        var preview = await operations.SpawnsUpdateAsync(this._spawn.GetId(), "{\"X2\":12}", false, null, default).ConfigureAwait(false);
        Assert.That(preview["spawnPoints"]!["total"]!.GetValue<int>(), Is.EqualTo(6));
        Assert.That(preview["spawnPoints"]!["usable"]!.GetValue<int>(), Is.EqualTo(3));
    }

    /// <summary>
    /// A recipe is listed with the attempts it needs, and can be changed after a review.
    /// </summary>
    [Test]
    public async Task RecipeIsPlannedAndChangedAsync()
    {
        var operations = new RecipeOperations(this.CreateSource(), this.CreateWrites(), AdminOperationTestServices.CreateExecutor(), this._persistence);
        var entry = (await operations.ListAsync("refine", 90, 0, 10, default).ConfigureAwait(false))["items"]!.AsArray().Single()!;

        // The game accepts 49 of 0 to 99, too, so it's a chance of 50 %.
        Assert.That(entry["chance"]!.GetValue<double>(), Is.EqualTo(0.5));
        Assert.That(entry["attemptsForTarget"]!.GetValue<int>(), Is.EqualTo(4));

        var id = this._recipe.GetId();
        var preview = await operations.UpdateAsync(id, 5000, 80, false, null, default).ConfigureAwait(false);
        Assert.That(this._recipe.Money, Is.EqualTo(1000));
        await operations.UpdateAsync(id, 5000, 80, true, Token(preview), default).ConfigureAwait(false);
        Assert.That((this._recipe.Money, this._recipe.SuccessPercent), Is.EqualTo((5000, (byte)80)));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.UpdateAsync(id, 1, 101, false, null, default).ConfigureAwait(false));
    }

    /// <summary>
    /// The price and level of a warp can be changed after a review, within the level range of the game.
    /// </summary>
    [Test]
    public async Task WarpIsChangedAsync()
    {
        var operations = new WarpOperations(this.CreateSource(), this.CreateWrites(), AdminOperationTestServices.CreateExecutor(), this._persistence);
        var id = this._warp.GetId();
        var preview = await operations.UpdateAsync(id, 3000, 50, false, null, default).ConfigureAwait(false);
        await operations.UpdateAsync(id, 3000, 50, true, Token(preview), default).ConfigureAwait(false);
        Assert.That((this._warp.Costs, this._warp.LevelRequirement), Is.EqualTo((3000, 50)));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.UpdateAsync(id, 3000, 401, false, null, default).ConfigureAwait(false));
        Assert.That((await operations.ListAsync(0, 10, default).ConfigureAwait(false))["items"]!.AsArray(), Has.Count.EqualTo(1));
    }

    private static string Token(JsonObject preview) => preview["confirmationToken"]!.GetValue<string>();

    private ItemDefinition AddItem(IContext context, byte group, short number, string name)
    {
        var item = context.CreateNew<ItemDefinition>();
        item.Group = group;
        item.Number = number;
        item.Name = name;
        this._config.Items.Add(item);
        return item;
    }

    private IDataSource<GameConfiguration> CreateSource()
    {
        var source = new Mock<IDataSource<GameConfiguration>>();
        source.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._config);
        return source.Object;
    }

    private ConfigurationWriteOperations CreateWrites()
        => new(this._persistence, this.CreateSource(), AdminOperationTestServices.CreateExecutor(audit: this._audit), new AdminChangeConfirmation(TimeProvider.System), new AdminWriteSettings { ReadOnly = false }, this._audit, null!);

    private ItemSourceOperations CreateSources() => new(this.CreateSource(), AdminOperationTestServices.CreateExecutor(), this._persistence);

    private ConfigurationTaskOperations CreateTasks() => new(this.CreateSource(), this.CreateWrites(), AdminOperationTestServices.CreateExecutor(), this._persistence);
}
