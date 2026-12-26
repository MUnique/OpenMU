// <copyright file="MossMerchantDataSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Defines the default data of the <see cref="MossMerchantPlugIn"/>: its shop items, the NPC, the store, the window
/// and the spawn which is controlled by the plug-in.
/// </summary>
internal sealed class MossMerchantDataSource : IPlugInDataSource
{
    /// <summary>
    /// The number of the map where the merchant spawns (Elvenland).
    /// </summary>
    internal const byte ElvenlandMapNumber = 51;

    private const int ShopColumns = 8;

    private const byte ItemWidth = 2;

    private const byte ItemHeight = 3;

    private const byte ItemDurability = 255;

    private const byte StoreItemStackSize = 1;

    private const byte StoreItemLevel = 0;

    private const int ItemsPerShopRow = ShopColumns / ItemWidth;

    private static readonly ShopItemDefinition[] Definitions =
    [
        new(MossMerchantItemConstants.MossSwordMaceSpear, () => LocalizedString.FromResource(() => Properties.ItemNames.MossSwordMaceSpear)),
        new(MossMerchantItemConstants.MossStaff, () => LocalizedString.FromResource(() => Properties.ItemNames.MossStaff)),
        new(MossMerchantItemConstants.MossBowCrossbow, () => LocalizedString.FromResource(() => Properties.ItemNames.MossBowCrossbow)),
        new(MossMerchantItemConstants.MossScepter, () => LocalizedString.FromResource(() => Properties.ItemNames.MossScepter)),
        new(MossMerchantItemConstants.MossStick, () => LocalizedString.FromResource(() => Properties.ItemNames.MossStick)),
    ];

    /// <inheritdoc />
    public Guid PlugInId => typeof(MossMerchantPlugIn).GUID;

    /// <inheritdoc />
    public int DataVersion => 1;

    /// <inheritdoc />
    public bool IsApplicable(GameConfiguration configuration)
    {
        return configuration.Maps.Any(map => map.Number == ElvenlandMapNumber)
            || configuration.Monsters.Any(monster => monster.Number == MossMerchantConfiguration.DefaultMerchantNumber);
    }

    /// <inheritdoc />
    public async ValueTask DefineAsync(IPlugInDataScope scope)
    {
        var configuration = scope.Configuration;
        var items = new List<ItemDefinition>(Definitions.Length);
        foreach (var definition in Definitions)
        {
            scope.CancellationToken.ThrowIfCancellationRequested();
            var identifier = definition.Identifier;
            var item = scope.EnsureIn(
                configuration.Items,
                $"item:{identifier.Group}:{identifier.Number}",
                existing => existing.Group == identifier.Group && existing.Number == identifier.Number,
                created => ApplyItemDefaults(configuration, created, identifier, definition.NameFactory()));
            items.Add(item);
        }

        var merchant = scope.EnsureIn(
            configuration.Monsters,
            $"monster:{MossMerchantConfiguration.DefaultMerchantNumber}",
            existing => existing.Number == MossMerchantConfiguration.DefaultMerchantNumber,
            created => ApplyMerchantDefaults(created));
        var store = await scope.EnsureAsync<ItemStorage>(
            "store",
            existingConfiguration => existingConfiguration.Monsters
                .FirstOrDefault(monster => monster.Number == MossMerchantConfiguration.DefaultMerchantNumber)
                ?.MerchantStore,
            _ => { }).ConfigureAwait(false);
        merchant.MerchantStore = store;
        EnsureStoreItems(scope, store, items);

        var map = configuration.Maps.FirstOrDefault(m => m.Number == ElvenlandMapNumber && m.Discriminator == 0);
        if (map is not null)
        {
            scope.EnsureIn(
                map.MonsterSpawns,
                $"spawn:{ElvenlandMapNumber}:13",
                existing => existing.MonsterDefinition?.Number == MossMerchantConfiguration.DefaultMerchantNumber,
                created => ApplySpawnDefaults(created, map, merchant));
        }
    }

    private static byte GetStoreSlot(int index)
    {
        var row = (index / ItemsPerShopRow) * ItemHeight;
        var column = (index % ItemsPerShopRow) * ItemWidth;
        return (byte)((row * ShopColumns) + column);
    }

    private static void ApplyItemDefaults(GameConfiguration configuration, ItemDefinition item, ItemIdentifier identifier, LocalizedString name)
    {
        item.Group = identifier.Group;
        item.Number = identifier.Number!.Value;
        item.Name = name;
        item.DropsFromMonsters = false;
        item.IntroducedIn = GameVersion.Season4Episode2;
        item.Durability = ItemDurability;
        item.Width = ItemWidth;
        item.Height = ItemHeight;
        item.StatProfile = configuration.ItemStatProfiles.FirstOrDefault(profile => profile.Name == ItemStatProfile.DefaultName)
            ?? throw new InvalidOperationException("The default item stat profile is missing. Initialize the item stat profiles before the plug-in data.");
        ItemPriceDefinitions.AssignPriceDefinition(configuration, item);
    }

    private static void ApplyMerchantDefaults(MonsterDefinition merchant)
    {
        merchant.Number = MossMerchantConfiguration.DefaultMerchantNumber;
        merchant.Designation = LocalizedString.FromResource(() => MonsterNames.MossTheMerchant);
        merchant.NpcWindow = NpcWindow.MossMerchant;
        merchant.ObjectKind = NpcObjectKind.PassiveNpc;
        merchant.IntroducedIn = GameVersion.Season4Episode2;
    }

    private static void EnsureStoreItems(IPlugInDataScope scope, ItemStorage store, IReadOnlyList<ItemDefinition> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            scope.CancellationToken.ThrowIfCancellationRequested();
            var definition = items[i];
            var slot = GetStoreSlot(i);
            scope.EnsureIn(
                store.Items,
                $"store-item:{slot}",
                existing => existing.ItemSlot == slot,
                created => ApplyStoreItemDefaults(created, definition, slot));
        }
    }

    private static void ApplyStoreItemDefaults(Item item, ItemDefinition definition, byte slot)
    {
        item.Definition = definition;
        item.ItemSlot = slot;
        item.Level = StoreItemLevel;
        item.Durability = definition.Durability;
    }

    private static void ApplySpawnDefaults(MonsterSpawnArea spawn, GameMapDefinition map, MonsterDefinition merchant)
    {
        spawn.GameMap = map;
        spawn.MonsterDefinition = merchant;
        spawn.Quantity = 1;
        spawn.Direction = Direction.South;
        spawn.SpawnTrigger = SpawnTrigger.ManuallyForEvent;
        spawn.X1 = 22;
        spawn.X2 = 22;
        spawn.Y1 = 225;
        spawn.Y2 = 225;
        spawn.WaveNumber = 0;
    }

    private sealed record ShopItemDefinition(ItemIdentifier Identifier, Func<LocalizedString> NameFactory);
}
