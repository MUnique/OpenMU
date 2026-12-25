// <copyright file="GensDataSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Gens;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Properties;

/// <summary>
/// Defines the default data of the <see cref="GensFeaturePlugIn"/>: the jewellery cases, the gens NPCs and their
/// spawns.
/// </summary>
internal sealed class GensDataSource : IPlugInDataSource
{
    /// <summary>
    /// The item group of the jewellery cases.
    /// </summary>
    internal const byte ItemGroup = 14;

    private const short DuprianNumber = 543;

    private const short VanertNumber = 544;

    private const double JewelChance = 0.5;

    private const byte LorenciaMapNumber = 0;

    private const byte NoriaMapNumber = 3;

    private static readonly (byte Group, short Number)[] JewelIdentifiers =
    [
        (12, 15),
        (14, 13),
        (14, 14),
        (14, 16),
        (14, 22),
        (14, 41),
    ];

    private static readonly JewelleryCase[] Cases =
    [
        new(141, () => LocalizedString.FromResource(() => ItemNames.ShiningJewelleryCase), () => LocalizedString.FromResource(() => ItemDropDescriptions.ShiningJewelleryCaseJewels), () => LocalizedString.FromResource(() => ItemDropDescriptions.ShiningJewelleryCaseMoney), 90_000),
        new(142, () => LocalizedString.FromResource(() => ItemNames.ElegantJewelleryCase), () => LocalizedString.FromResource(() => ItemDropDescriptions.ElegantJewelleryCaseJewels), () => LocalizedString.FromResource(() => ItemDropDescriptions.ElegantJewelleryCaseMoney), 90_000),
        new(143, () => LocalizedString.FromResource(() => ItemNames.SteelJewelleryCase), () => LocalizedString.FromResource(() => ItemDropDescriptions.SteelJewelleryCaseJewels), () => LocalizedString.FromResource(() => ItemDropDescriptions.SteelJewelleryCaseMoney), 60_000),
        new(144, () => LocalizedString.FromResource(() => ItemNames.OldJewelleryCase), () => LocalizedString.FromResource(() => ItemDropDescriptions.OldJewelleryCaseJewels), () => LocalizedString.FromResource(() => ItemDropDescriptions.OldJewelleryCaseMoney), 60_000),
    ];

    /// <inheritdoc />
    public Guid PlugInId => typeof(GensFeaturePlugIn).GUID;

    /// <inheritdoc />
    public int DataVersion => 1;

    /// <inheritdoc />
    public bool IsApplicable(GameConfiguration configuration)
    {
        return configuration.Maps.Any(map => map.Number == VersionSeasonSix.Maps.Vulcanus.Number);
    }

    /// <inheritdoc />
    public ValueTask DefineAsync(IPlugInDataScope scope)
    {
        var configuration = scope.Configuration;
        var possibleJewels = GetPossibleJewels(configuration);
        foreach (var jewelleryCase in Cases)
        {
            scope.CancellationToken.ThrowIfCancellationRequested();
            EnsureCase(scope, jewelleryCase, possibleJewels);
        }

        var duprian = EnsureNpc(scope, DuprianNumber, () => LocalizedString.FromResource(() => MonsterNames.GensDuprian));
        var vanert = EnsureNpc(scope, VanertNumber, () => LocalizedString.FromResource(() => MonsterNames.GensVanert));
        EnsureSpawn(scope, configuration, LorenciaMapNumber, duprian, 144, 127, Direction.South);
        EnsureSpawn(scope, configuration, NoriaMapNumber, vanert, 167, 100, Direction.South);
        return default;
    }

    private static void EnsureCase(IPlugInDataScope scope, JewelleryCase jewelleryCase, IReadOnlyList<ItemDefinition> possibleJewels)
    {
        var item = PlugInDataDefaults.EnsureItem(
            scope,
            ItemGroup,
            jewelleryCase.Number,
            $"item:{ItemGroup}:{jewelleryCase.Number}",
            created => ApplyCaseDefaults(created, jewelleryCase));

        if (possibleJewels.Count > 0)
        {
            scope.EnsureIn(
                item.DropItems,
                $"item:{ItemGroup}:{jewelleryCase.Number}:drop:jewels",
                existing => existing.ItemType == SpecialItemType.RandomItem,
                created => ApplyJewelsDefaults(created, jewelleryCase, possibleJewels));
        }

        scope.EnsureIn(
            item.DropItems,
            $"item:{ItemGroup}:{jewelleryCase.Number}:drop:money",
            existing => existing.ItemType == SpecialItemType.Money,
            created => ApplyMoneyDefaults(created, jewelleryCase));
    }

    private static void ApplyCaseDefaults(ItemDefinition item, JewelleryCase jewelleryCase)
    {
        item.Group = ItemGroup;
        item.Number = jewelleryCase.Number;
        item.Name = jewelleryCase.Name();
        item.Width = 1;
        item.Height = 1;
        item.Durability = 1;
        item.DropsFromMonsters = false;
    }

    private static void ApplyJewelsDefaults(
        ItemDropItemGroup dropGroup,
        JewelleryCase jewelleryCase,
        IReadOnlyList<ItemDefinition> possibleJewels)
    {
        dropGroup.ItemType = SpecialItemType.RandomItem;
        dropGroup.Chance = JewelChance;
        dropGroup.Description = jewelleryCase.JewelsDescription();
        dropGroup.PossibleItems.Clear();
        foreach (var jewel in possibleJewels)
        {
            dropGroup.PossibleItems.Add(jewel);
        }
    }

    private static void ApplyMoneyDefaults(ItemDropItemGroup dropGroup, JewelleryCase jewelleryCase)
    {
        dropGroup.ItemType = SpecialItemType.Money;
        dropGroup.MoneyAmount = jewelleryCase.Money;
        dropGroup.Chance = 1.0;
        dropGroup.Description = jewelleryCase.MoneyDescription();
        dropGroup.PossibleItems.Clear();
    }

    private static IReadOnlyList<ItemDefinition> GetPossibleJewels(GameConfiguration configuration)
    {
        return JewelIdentifiers
            .Select(identifier => configuration.Items.FirstOrDefault(item => item.Group == identifier.Group && item.Number == identifier.Number))
            .OfType<ItemDefinition>()
            .ToList();
    }

    private static MonsterDefinition EnsureNpc(IPlugInDataScope scope, short number, Func<LocalizedString> nameFactory)
    {
        return scope.EnsureIn(
            scope.Configuration.Monsters,
            $"monster:{number}",
            existing => existing.Number == number,
            created =>
            {
                created.Number = number;
                created.Designation = nameFactory();
                created.NpcWindow = NpcWindow.NpcDialog;
                created.ObjectKind = NpcObjectKind.PassiveNpc;
            });
    }

    private static void EnsureSpawn(
        IPlugInDataScope scope,
        GameConfiguration configuration,
        byte mapNumber,
        MonsterDefinition npc,
        byte x,
        byte y,
        Direction direction)
    {
        var map = configuration.Maps.FirstOrDefault(map => map.Number == mapNumber);
        if (map is null)
        {
            return;
        }

        scope.EnsureIn(
            map.MonsterSpawns,
            $"spawn:{mapNumber}:{npc.Number}",
            existing => existing.MonsterDefinition?.Number == npc.Number,
            created =>
            {
                created.GameMap = map;
                created.MonsterDefinition = npc;
                created.Quantity = 1;
                created.Direction = direction;
                created.SpawnTrigger = SpawnTrigger.Automatic;
                created.X1 = x;
                created.X2 = x;
                created.Y1 = y;
                created.Y2 = y;
                created.WaveNumber = 0;
            });
    }

    private sealed record JewelleryCase(
        short Number,
        Func<LocalizedString> Name,
        Func<LocalizedString> JewelsDescription,
        Func<LocalizedString> MoneyDescription,
        int Money);
}
