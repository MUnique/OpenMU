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
    public bool IsApplicable(PlugInDataContext context)
    {
        return context.InitializationKey == VersionSeasonSix.DataInitialization.Id;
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

        var duprian = PlugInDataDefaults.EnsureNpc(
            scope,
            DuprianNumber,
            () => LocalizedString.FromResource(() => MonsterNames.GensDuprian),
            NpcWindow.NpcDialog,
            GameVersion.Season5Episode2);
        var vanert = PlugInDataDefaults.EnsureNpc(
            scope,
            VanertNumber,
            () => LocalizedString.FromResource(() => MonsterNames.GensVanert),
            NpcWindow.NpcDialog,
            GameVersion.Season5Episode2);
        PlugInDataDefaults.EnsureSpawn(scope, LorenciaMapNumber, duprian, 144, 127, Direction.South, SpawnTrigger.Automatic);
        PlugInDataDefaults.EnsureSpawn(scope, NoriaMapNumber, vanert, 167, 100, Direction.South, SpawnTrigger.Automatic);
        return default;
    }

    private static void EnsureCase(IPlugInDataScope scope, JewelleryCase jewelleryCase, IReadOnlyList<ItemDefinition> possibleJewels)
    {
        var item = PlugInDataDefaults.EnsureItem(
            scope,
            ItemGroup,
            jewelleryCase.Number,
            $"item:{ItemGroup}:{jewelleryCase.Number}",
            created => ApplyCaseDefaults(scope.Configuration, created, jewelleryCase));

        scope.EnsureIn(
            item.DropItems,
            $"item:{ItemGroup}:{jewelleryCase.Number}:drop:jewels",
            existing => existing.ItemType == SpecialItemType.RandomItem,
            created => ApplyJewelsDefaults(created, jewelleryCase, possibleJewels));

        scope.EnsureIn(
            item.DropItems,
            $"item:{ItemGroup}:{jewelleryCase.Number}:drop:money",
            existing => existing.ItemType == SpecialItemType.Money,
            created => ApplyMoneyDefaults(created, jewelleryCase));
    }

    private static void ApplyCaseDefaults(GameConfiguration configuration, ItemDefinition item, JewelleryCase jewelleryCase)
    {
        item.Group = ItemGroup;
        item.Number = jewelleryCase.Number;
        item.Name = jewelleryCase.Name();
        item.Width = 1;
        item.Height = 1;
        item.Durability = 1;
        item.DropsFromMonsters = false;
        item.IntroducedIn = GameVersion.Season5Episode2;
        item.StatProfile = configuration.ItemStatProfiles.FirstOrDefault(profile => profile.Name == ItemStatProfile.DefaultName)
            ?? throw new InvalidOperationException("The default item stat profile is missing. Initialize the item stat profiles before the plug-in data.");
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
            .Select(identifier => configuration.Items.FirstOrDefault(item => item.Group == identifier.Group && item.Number == identifier.Number)
                ?? throw new InvalidOperationException(
                    $"The jewel item definition {identifier.Group}/{identifier.Number} for the gens reward cases is missing. Initialize the items before the plug-in data."))
            .ToList();
    }

    private sealed record JewelleryCase(
        short Number,
        Func<LocalizedString> Name,
        Func<LocalizedString> JewelsDescription,
        Func<LocalizedString> MoneyDescription,
        int Money);
}
