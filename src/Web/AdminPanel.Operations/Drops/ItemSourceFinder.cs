// <copyright file="ItemSourceFinder.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Drops;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.GameLogic.Drops;
using MUnique.OpenMU.Persistence;

/// <summary>Finds where items come from, and what the sources of items provide.</summary>
/// <remarks>It describes the configuration at the time of its creation.</remarks>
public sealed class ItemSourceFinder
{
    private readonly DropChanceCalculator _calculator;
    private readonly List<(ItemSource Source, Lazy<ItemSourceContent> Content)> _sources;
    private readonly Dictionary<string, Lazy<ItemSourceContent>> _contents;

    /// <summary>Initializes a new instance of the <see cref="ItemSourceFinder"/> class.</summary>
    /// <param name="configuration">The game configuration.</param>
    public ItemSourceFinder(GameConfiguration configuration)
    {
        this._calculator = new DropChanceCalculator(configuration);
        this._sources = this.GetMonsters(configuration)
            .Concat(this.GetBoxes(configuration))
            .Concat(this.GetMiniGames(configuration))
            .Concat(GetNpcs(configuration))
            .Concat(GetSets(configuration))
            .Concat(GetCashShop(configuration))
            .Select(source => (source.Source, new Lazy<ItemSourceContent>(source.GetContent)))
            .ToList();
        this._contents = this._sources.ToDictionary(source => source.Source.Key, source => source.Content);
    }

    /// <summary>Gets all sources.</summary>
    public IEnumerable<ItemSource> Sources => this._sources.Select(source => source.Source);

    /// <summary>Finds the sources of an item, the ones with the highest chance first.</summary>
    /// <param name="item">The item definition.</param>
    /// <returns>The sources and how they provide the item.</returns>
    public IReadOnlyList<(ItemSource Source, SourceItem Item)> FindSources(ItemDefinition item)
        => this._sources
            .SelectMany(source => source.Content.Value.Items.Where(content => content.Item.Equals(item)).Select(content => (source.Source, content)))
            .OrderBy(entry => entry.Source.Kind)
            .ThenByDescending(entry => entry.content.Chance)
            .ThenBy(entry => entry.Source.Name, StringComparer.CurrentCulture)
            .ToList();

    /// <summary>Gets what a source provides.</summary>
    /// <param name="key">The <see cref="ItemSource.Key"/>.</param>
    /// <returns>The content; <c>null</c>, if the source doesn't exist.</returns>
    public ItemSourceContent? GetContent(string key) => this._contents.GetValueOrDefault(key)?.Value;

    /// <summary>
    /// Gets the name of a box. Not every box has an own name for each of its levels.
    /// </summary>
    private static string GetBoxName(ItemDefinition box, byte level)
    {
        var name = box.GetNameForLevel(level);
        return level > 0 && name == box.GetNameForLevel(0) ? $"{name} +{level}" : name;
    }

    private static ItemSourceContent CreateContent(DropChances? chances, Func<ItemDefinition, byte?> getLevel)
        => chances is null
            ? new ItemSourceContent([])
            : new ItemSourceContent(
                chances.Items
                    .Select(item => new SourceItem(item, getLevel(item), chances.GetItemChance(item)))
                    .OrderByDescending(item => item.Chance)
                    .ThenBy(item => item.Item.Group)
                    .ThenBy(item => item.Item.Number)
                    .ToList(),
                chances);

    /// <summary>
    /// Gets the level of an item, if all groups which drop it agree on it.
    /// </summary>
    private static byte? GetLevel(DropChances? chances, ItemDefinition item)
    {
        var levels = (chances?.Groups ?? []).Where(group => group.Items.Contains(item)).Select(group => group.Group.PossibleItems.Count > 0 ? group.Group.ItemLevel : null).Distinct().ToList();
        return levels.Count == 1 ? levels[0] : null;
    }

    private static IEnumerable<(ItemSource Source, Func<ItemSourceContent> GetContent)> GetNpcs(GameConfiguration configuration)
    {
        foreach (var npc in configuration.Monsters.OrderBy(monster => monster.Number))
        {
            if (npc.MerchantStore is { } store)
            {
                yield return (
                    new ItemSource($"merchant:{npc.Number}", ItemSourceKind.Merchant, $"{npc.Designation}", null, typeof(MonsterDefinition), npc.GetId()),
                    () => new ItemSourceContent(store.Items.Where(item => item.Definition is not null).Select(item => new SourceItem(item.Definition!, item.Level, null)).Distinct().ToList()));
            }

            foreach (var crafting in npc.ItemCraftings.Where(crafting => crafting.SimpleCraftingSettings is not null))
            {
                var settings = crafting.SimpleCraftingSettings!;
                yield return (
                    new ItemSource($"crafting:{crafting.GetId()}", ItemSourceKind.Crafting, $"{crafting.Name}", $"{npc.Designation}", typeof(MonsterDefinition), npc.GetId()),
                    () => new ItemSourceContent(settings.ResultItems.Where(result => result.ItemDefinition is not null).Select(result => new SourceItem(result.ItemDefinition!, result.RandomMinimumLevel, null)).Distinct().ToList()));
                yield return (
                    new ItemSource($"ingredient:{crafting.GetId()}", ItemSourceKind.CraftingIngredient, $"{crafting.Name}", $"{npc.Designation}", typeof(MonsterDefinition), npc.GetId()),
                    () => new ItemSourceContent(settings.RequiredItems.SelectMany(required => required.PossibleItems.Select(item => new SourceItem(item, required.MinimumItemLevel, null))).Distinct().ToList()));
            }

            foreach (var quest in npc.Quests.Where(quest => quest.Rewards.Any(reward => reward.RewardType == QuestRewardType.Item)))
            {
                yield return (
                    new ItemSource($"quest:{quest.GetId()}", ItemSourceKind.Quest, $"{quest.Name}", $"{npc.Designation}", typeof(QuestDefinition), quest.GetId()),
                    () => new ItemSourceContent(quest.Rewards.Where(reward => reward.ItemReward?.Definition is not null).Select(reward => new SourceItem(reward.ItemReward!.Definition!, reward.ItemReward.Level, null)).Distinct().ToList()));
            }
        }
    }

    private static IEnumerable<(ItemSource Source, Func<ItemSourceContent> GetContent)> GetSets(GameConfiguration configuration)
        => configuration.ItemSetGroups
            .Where(set => set.Items.Any(item => item.AncientSetDiscriminator > 0))
            .Select(set => (
                new ItemSource($"set:{set.GetId()}", ItemSourceKind.AncientSet, $"{set.Name}", null, typeof(ItemSetGroup), set.GetId()),
                (Func<ItemSourceContent>)(() => new ItemSourceContent(set.Items.Where(item => item.ItemDefinition is not null).Select(item => new SourceItem(item.ItemDefinition!, null, null)).Distinct().ToList()))));

    private static IEnumerable<(ItemSource Source, Func<ItemSourceContent> GetContent)> GetCashShop(GameConfiguration configuration)
        => (configuration.CashShopConfiguration?.Packages ?? [])
            .Where(package => package.IsForSale)
            .Select(package => (
                new ItemSource($"cashshop:{package.GetId()}", ItemSourceKind.CashShop, $"{package.Name}", null, typeof(CashShopPackage), package.GetId()),
                (Func<ItemSourceContent>)(() => new ItemSourceContent(package.Products.Where(product => product.ItemDefinition is not null).Select(product => new SourceItem(product.ItemDefinition!, product.ItemLevel, null)).Distinct().ToList()))));

    private IEnumerable<(ItemSource Source, Func<ItemSourceContent> GetContent)> GetMonsters(GameConfiguration configuration)
    {
        var spawned = new HashSet<MonsterDefinition>();
        foreach (var map in configuration.Maps.OrderBy(map => map.Number))
        {
            foreach (var monster in map.MonsterSpawns
                         .Select(spawn => spawn.MonsterDefinition)
                         .OfType<MonsterDefinition>()
                         .Where(monster => monster.ObjectKind is NpcObjectKind.Monster or NpcObjectKind.Destructible)
                         .Distinct()
                         .OrderBy(monster => monster.Number))
            {
                spawned.Add(monster);
                yield return this.CreateMonster(monster, map);
            }
        }

        // For example the monsters of invasions. They also drop the items of the map on which they appear.
        foreach (var monster in configuration.Monsters.Where(monster => monster.DropItemGroups.Count > 0 && !spawned.Contains(monster)).OrderBy(monster => monster.Number))
        {
            yield return this.CreateMonster(monster, null);
        }
    }

    private (ItemSource Source, Func<ItemSourceContent> GetContent) CreateMonster(MonsterDefinition monster, GameMapDefinition? map)
        => (
            new ItemSource($"monster:{monster.Number}:{map?.GetId().ToString() ?? "-"}", ItemSourceKind.Monster, $"{monster.Designation}", map is null ? null : $"{map.Name}", typeof(MonsterDefinition), monster.GetId()),
            () =>
            {
                var chances = this._calculator.CalculateKill(monster, map);
                return CreateContent(chances, item => GetLevel(chances, item));
            });

    private IEnumerable<(ItemSource Source, Func<ItemSourceContent> GetContent)> GetBoxes(GameConfiguration configuration)
        => from box in configuration.Items
           where box.DropItems.Count > 0
           orderby box.Group, box.Number
           from variant in box.DropItems.GroupBy(drop => drop.SourceItemLevel).OrderBy(variant => variant.Key)
           select (
               new ItemSource($"box:{box.Group}:{box.Number}:{variant.Key}", ItemSourceKind.Box, GetBoxName(box, variant.Key), null, typeof(ItemDefinition), box.GetId()),
               (Func<ItemSourceContent>)(() => CreateContent(this._calculator.CalculateBox(variant), item => variant.Where(drop => drop.PossibleItems.Contains(item)).Min(drop => (byte?)drop.MinimumLevel))));

    private IEnumerable<(ItemSource Source, Func<ItemSourceContent> GetContent)> GetMiniGames(GameConfiguration configuration)
        => from miniGame in configuration.MiniGameDefinitions
           from reward in miniGame.Rewards
           where reward.ItemReward is not null
           select (
               new ItemSource($"minigame:{reward.GetId()}", ItemSourceKind.MiniGame, $"{miniGame.Name}", $"{reward.ItemReward!.Description}", typeof(MiniGameDefinition), miniGame.GetId()),
               (Func<ItemSourceContent>)(() => CreateContent(this._calculator.CalculateReward(reward.ItemReward), _ => reward.ItemReward.ItemLevel)));
}
