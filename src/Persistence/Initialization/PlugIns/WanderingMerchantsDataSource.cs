// <copyright file="WanderingMerchantsDataSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlugIns.WanderingMerchants;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.Persistence.Initialization.Properties;

/// <summary>
/// Defines the default data of the <see cref="WanderingMerchantsPlugIn"/>: the wandering merchants, their stores and
/// their spawns.
/// </summary>
internal sealed class WanderingMerchantsDataSource : IPlugInDataSource
{
    private const short MartinNumber = 248;

    private const short HaroldNumber = 250;

    private const short MarlonNumber = 229;

    private const short ZyroNumber = 568;

    private const byte LorenciaMapNumber = 0;

    private const byte DeviasMapNumber = 2;

    private const byte NoriaMapNumber = 3;

    private const byte AtlansMapNumber = 7;

    private const byte CrywolfMapNumber = 34;

    private const byte ElvenlandMapNumber = 51;

    private const byte StoreOptionLevel = 1;

    private static readonly StoreItemDefinition[] StoreItems =
    [
        new(0, ItemGroups.Helm, 5, 0),
        new(16, ItemGroups.Armor, 5, 0),
        new(40, ItemGroups.Pants, 5, 0),
        new(56, ItemGroups.Boots, 5, 0),
        new(72, ItemGroups.Gloves, 5, 0),
        new(2, ItemGroups.Helm, 0, 2),
        new(18, ItemGroups.Armor, 0, 2),
        new(34, ItemGroups.Pants, 0, 2),
        new(50, ItemGroups.Boots, 0, 2),
        new(66, ItemGroups.Gloves, 0, 2),
        new(4, ItemGroups.Helm, 6, 3),
        new(20, ItemGroups.Armor, 6, 3),
        new(36, ItemGroups.Pants, 6, 3),
        new(52, ItemGroups.Boots, 6, 3),
        new(68, ItemGroups.Gloves, 6, 3),
        new(6, ItemGroups.Helm, 8, 3),
        new(22, ItemGroups.Armor, 8, 3),
        new(38, ItemGroups.Pants, 8, 3),
        new(54, ItemGroups.Boots, 8, 3),
        new(70, ItemGroups.Gloves, 8, 3),
        new(88, ItemGroups.Helm, 9, 3),
        new(104, ItemGroups.Armor, 9, 3),
        new(82, ItemGroups.Pants, 9, 3),
        new(98, ItemGroups.Boots, 9, 3),
        new(84, ItemGroups.Gloves, 9, 3),
    ];

    private static readonly SpawnDefinition[] CommonSpawns =
    [
        new(LorenciaMapNumber, MartinNumber, 6, 145, Direction.SouthEast),
        new(LorenciaMapNumber, HaroldNumber, 183, 137, Direction.South),
        new(CrywolfMapNumber, MartinNumber, 99, 40, Direction.SouthEast),
    ];

    private static readonly SpawnDefinition[] SeasonSixSpawns =
    [
        new(LorenciaMapNumber, MarlonNumber, 136, 88, Direction.SouthWest),
        new(LorenciaMapNumber, ZyroNumber, 131, 139, Direction.South),
        new(DeviasMapNumber, MarlonNumber, 197, 48, Direction.SouthEast),
        new(DeviasMapNumber, ZyroNumber, 225, 52, Direction.South),
        new(AtlansMapNumber, MarlonNumber, 17, 25, Direction.South),
        new(NoriaMapNumber, MarlonNumber, 169, 88, Direction.SouthEast),
        new(ElvenlandMapNumber, ZyroNumber, 55, 199, Direction.South),
    ];

    /// <inheritdoc />
    public Guid PlugInId => typeof(WanderingMerchantsPlugIn).GUID;

    /// <inheritdoc />
    public int DataVersion => 1;

    /// <inheritdoc />
    public bool IsApplicable(GameConfiguration configuration)
    {
        return configuration.Maps.Any(map => map.Number == LorenciaMapNumber);
    }

    /// <inheritdoc />
    public async ValueTask DefineAsync(IPlugInDataScope scope)
    {
        var configuration = scope.Configuration;
        var isSeasonSix = await PlugInDataVersion.IsInitializationAsync(scope, VersionSeasonSix.DataInitialization.Id).ConfigureAwait(false);
        var martin = EnsureMerchant(scope, MartinNumber, () => LocalizedString.FromResource(() => MerchantNames.WanderingMerchantMartin));
        var harold = EnsureMerchant(scope, HaroldNumber, () => LocalizedString.FromResource(() => MerchantNames.WanderingMerchantHarold));
        await EnsureStoreAsync(scope, martin).ConfigureAwait(false);
        await EnsureStoreAsync(scope, harold).ConfigureAwait(false);

        var merchants = new Dictionary<short, MonsterDefinition>
        {
            [MartinNumber] = martin,
            [HaroldNumber] = harold,
        };
        EnsureSpawns(scope, configuration, merchants, CommonSpawns);
        if (!isSeasonSix)
        {
            return;
        }

        merchants[ZyroNumber] = EnsureMerchant(
            scope,
            ZyroNumber,
            () => LocalizedString.FromResource(() => MonsterNames.WanderingMerchantZyro),
            NpcWindow.NpcDialog);
        EnsureSpawns(scope, configuration, merchants, SeasonSixSpawns);
    }

    private static MonsterDefinition EnsureMerchant(
        IPlugInDataScope scope,
        short number,
        Func<LocalizedString> nameFactory,
        NpcWindow npcWindow = NpcWindow.Merchant)
    {
        return scope.EnsureIn(
            scope.Configuration.Monsters,
            $"monster:{number}",
            existing => existing.Number == number,
            created =>
            {
                created.Number = number;
                created.Designation = nameFactory();
                created.NpcWindow = npcWindow;
                created.ObjectKind = NpcObjectKind.PassiveNpc;
            });
    }

    private static async ValueTask EnsureStoreAsync(IPlugInDataScope scope, MonsterDefinition merchant)
    {
        var store = await scope.EnsureAsync<ItemStorage>(
            $"store:{merchant.Number}",
            configuration => configuration.Monsters.FirstOrDefault(monster => monster.Number == merchant.Number)?.MerchantStore,
            _ => { }).ConfigureAwait(false);
        if (!scope.IsPreview)
        {
            merchant.MerchantStore = store;
        }

        EnsureStoreItems(scope, store, merchant.Number);
    }

    private static void EnsureStoreItems(IPlugInDataScope scope, ItemStorage store, short merchantNumber)
    {
        foreach (var storeItem in StoreItems)
        {
            scope.CancellationToken.ThrowIfCancellationRequested();
            var definition = GetItemDefinition(scope.Configuration, storeItem);
            var item = scope.EnsureIn(
                store.Items,
                $"store:{merchantNumber}:item:{storeItem.Slot}",
                existing => existing.ItemSlot == storeItem.Slot,
                created => ApplyStoreItemDefaults(created, definition, storeItem));
            EnsureStoreItemOptions(scope, item, merchantNumber, storeItem.Slot);
        }
    }

    private static ItemDefinition GetItemDefinition(GameConfiguration configuration, StoreItemDefinition storeItem)
    {
        var group = (byte)storeItem.Group;
        return configuration.Items.FirstOrDefault(item => item.Group == group && item.Number == storeItem.Number)
            ?? throw new InvalidOperationException(
                $"The item definition {group}/{storeItem.Number} for the wandering merchant store is missing. Initialize the items before the plug-in data.");
    }

    private static void ApplyStoreItemDefaults(Item item, ItemDefinition definition, StoreItemDefinition storeItem)
    {
        item.Definition = definition;
        item.ItemSlot = storeItem.Slot;
        item.Level = storeItem.Level;
        item.Durability = definition.Durability;
        item.HasSkill = false;
    }

    private static void EnsureStoreItemOptions(IPlugInDataScope scope, Item item, short merchantNumber, byte slot)
    {
        var options = item.Definition!.PossibleItemOptions.SelectMany(group => group.PossibleOptions).ToList();
        var option = options.First(candidate => candidate.OptionType == ItemOptionTypes.Option);
        var luck = options.First(candidate => candidate.OptionType == ItemOptionTypes.Luck);
        scope.EnsureIn(
            item.ItemOptions,
            $"store:{merchantNumber}:item:{slot}:option",
            existing => existing.ItemOption?.OptionType == ItemOptionTypes.Option,
            created =>
            {
                created.ItemOption = option;
                created.Level = StoreOptionLevel;
            });
        scope.EnsureIn(
            item.ItemOptions,
            $"store:{merchantNumber}:item:{slot}:luck",
            existing => existing.ItemOption?.OptionType == ItemOptionTypes.Luck,
            created => created.ItemOption = luck);
    }

    private static void EnsureSpawns(
        IPlugInDataScope scope,
        GameConfiguration configuration,
        IReadOnlyDictionary<short, MonsterDefinition> ownedMerchants,
        IEnumerable<SpawnDefinition> spawnDefinitions)
    {
        foreach (var spawnDefinition in spawnDefinitions)
        {
            scope.CancellationToken.ThrowIfCancellationRequested();
            var map = configuration.Maps.FirstOrDefault(map => map.Number == spawnDefinition.MapNumber);
            var npc = ownedMerchants.GetValueOrDefault(spawnDefinition.NpcNumber)
                ?? configuration.Monsters.FirstOrDefault(monster => monster.Number == spawnDefinition.NpcNumber);
            if (map is null || npc is null)
            {
                continue;
            }

            scope.EnsureIn(
                map.MonsterSpawns,
                $"spawn:{spawnDefinition.MapNumber}:{spawnDefinition.NpcNumber}",
                existing => existing.MonsterDefinition?.Number == spawnDefinition.NpcNumber,
                created => ApplySpawnDefaults(created, map, npc, spawnDefinition));
        }
    }

    private static void ApplySpawnDefaults(MonsterSpawnArea spawn, GameMapDefinition map, MonsterDefinition npc, SpawnDefinition spawnDefinition)
    {
        spawn.GameMap = map;
        spawn.MonsterDefinition = npc;
        spawn.Quantity = 1;
        spawn.Direction = spawnDefinition.Direction;
        spawn.SpawnTrigger = SpawnTrigger.Wandering;
        spawn.X1 = spawnDefinition.X;
        spawn.X2 = spawnDefinition.X;
        spawn.Y1 = spawnDefinition.Y;
        spawn.Y2 = spawnDefinition.Y;
        spawn.WaveNumber = 0;
    }

    private sealed record StoreItemDefinition(byte Slot, ItemGroups Group, byte Number, byte Level);

    private sealed record SpawnDefinition(byte MapNumber, short NpcNumber, byte X, byte Y, Direction Direction);
}
