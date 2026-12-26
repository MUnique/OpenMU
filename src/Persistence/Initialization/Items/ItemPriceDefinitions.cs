// <copyright file="ItemPriceDefinitions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Items;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Creates the <see cref="ItemPriceDefinition"/>s and assigns them to the items which don't have one yet.
/// It's used by the data initialization of every version and by the update which adds them to existing databases.
/// </summary>
/// <remarks>
/// The prices are the ones which the item price calculator had hard-coded before they became configuration data,
/// so the decisions here follow its logic. Items which are priced like usual equipment get no definition.
/// The prices have to match the ones which the game client calculates and shows.
/// </remarks>
internal class ItemPriceDefinitions : InitializerBase
{
    private const string FixedValueName = nameof(ItemPriceDefinitionNames.FixedValue);
    private const string PotionsName = nameof(ItemPriceDefinitionNames.Potions);
    private const string ValueBasedName = nameof(ItemPriceDefinitionNames.ValueBased);
    private const string AccessoriesName = nameof(ItemPriceDefinitionNames.Accessories);
    private const string DarkRavenName = nameof(ItemPriceDefinitionNames.DarkRaven);
    private const string DarkHorseName = nameof(ItemPriceDefinitionNames.DarkHorse);
    private const string OneHandedName = nameof(ItemPriceDefinitionNames.OneHandedWeaponsAndShields);
    private const string OneHandedWithoutSkillValueName = nameof(ItemPriceDefinitionNames.OneHandedWeaponsWithSkillWithoutValue);
    private const string WithoutSkillValueName = nameof(ItemPriceDefinitionNames.EquipmentWithSkillWithoutValue);
    private const string DiscountedFormula = "floor(automaticPrice * 80 / 100)";

    /// <summary>
    /// The skills which don't increase the price of an item: Force Wave of the scepters, and the skills of the summoner books.
    /// </summary>
    private static readonly short[] SkillsWithoutValue = [66, 223, 224, 225];

    private static readonly IReadOnlyList<SpecialPrice> SpecialPrices =
    [
        new(nameof(ItemPriceDefinitionNames.Arrows), "70", Scaling: ItemPriceQuantityScaling.ByFillRatio, Rows: [(1, 1200), (2, 2000), (3, 2800)], Items: [(4, 15)]),
        new(nameof(ItemPriceDefinitionNames.Bolts), "100", Scaling: ItemPriceQuantityScaling.ByFillRatio, Rows: [(1, 1400), (2, 2200), (3, 3000)], Items: [(4, 7)]),
        new(nameof(ItemPriceDefinitionNames.JewelOfBless), "9000000", CraftingReferencePrice: 100_000, Items: [(14, 13)]),
        new(nameof(ItemPriceDefinitionNames.JewelOfSoul), "6000000", CraftingReferencePrice: 70_000, Items: [(14, 14)]),
        new(nameof(ItemPriceDefinitionNames.JewelOfChaos), "810000", CraftingReferencePrice: 40_000, Items: [(12, 15)]),
        new(nameof(ItemPriceDefinitionNames.JewelOfLife), "45000000", CraftingReferencePrice: 450_000, Items: [(14, 16)]),
        new(nameof(ItemPriceDefinitionNames.JewelOfCreation), "36000000", CraftingReferencePrice: 450_000, Items: [(14, 22)]),
        new(nameof(ItemPriceDefinitionNames.JewelOfGuardian), "60000000", Items: [(14, 31)]),
        new(nameof(ItemPriceDefinitionNames.GemstoneHarmonyAndRefineStones), "18600", Items: [(14, 41), (14, 42), (14, 43), (14, 44)]),
        new(nameof(ItemPriceDefinitionNames.PackedJewelOfBless), "(level + 1) * 9000000 * 10", Items: [(12, 30)]),
        new(nameof(ItemPriceDefinitionNames.PackedJewelOfSoul), "(level + 1) * 6000000 * 10", Items: [(12, 31)]),
        new(nameof(ItemPriceDefinitionNames.PackedJewelOfChaos), "(level + 1) * 810000 * 10", Items: [(12, 141)]),
        new(nameof(ItemPriceDefinitionNames.PackedJewelOfLife), "(level + 1) * 45000000 * 10", Items: [(12, 136)]),
        new(nameof(ItemPriceDefinitionNames.PackedJewelOfCreation), "(level + 1) * 36000000 * 10", Items: [(12, 137)]),
        new(nameof(ItemPriceDefinitionNames.PackedJewelOfGuardian), "(level + 1) * 60000000 * 10", Items: [(12, 138)]),
        new(nameof(ItemPriceDefinitionNames.PackedGemstoneHarmonyAndRefineStones), "(level + 1) * 18600 * 10", Items: [(12, 139), (12, 140), (12, 142), (12, 143)]),
        new(nameof(ItemPriceDefinitionNames.Fruits), "33000000", Items: [(13, 15)]),
        new(nameof(ItemPriceDefinitionNames.LochsFeather), "180000", Rows: [(1, 7_500_000)], Items: [(13, 14)]),
        new(nameof(ItemPriceDefinitionNames.LargeHealingAndManaPotion), "1500 * (level + 1)", Scaling: ItemPriceQuantityScaling.PerPiece, Rounding: ItemPriceRounding.Tens, Items: [(14, 3), (14, 6)]),
        new(nameof(ItemPriceDefinitionNames.SiegePotion), "450000", Scaling: ItemPriceQuantityScaling.PerPiece, Rounding: ItemPriceRounding.Tens, Rows: [(0, 900_000)], Items: [(14, 7)]),
        new(nameof(ItemPriceDefinitionNames.OrderGuardianLifeStone), "1000000", Rows: [(1, 2_400_000)], Items: [(13, 11)]),
        new(nameof(ItemPriceDefinitionNames.ContractSummon), "0", Rows: [(0, 1_500_000), (1, 1_200_000)], Items: [(13, 7)]),
        new(nameof(ItemPriceDefinitionNames.SplinterOfArmor), "150", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(13, 32)]),
        new(nameof(ItemPriceDefinitionNames.BlessOfGuardian), "300", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(13, 33)]),
        new(nameof(ItemPriceDefinitionNames.ClawOfBeast), "3000", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(13, 34)]),
        new(nameof(ItemPriceDefinitionNames.FragmentOfHorn), "30000", Items: [(13, 35)]),
        new(nameof(ItemPriceDefinitionNames.BrokenHorn), "90000", Items: [(13, 36)]),
        new(nameof(ItemPriceDefinitionNames.HornOfFenrir), "150000", Items: [(13, 37)]),
        new(nameof(ItemPriceDefinitionNames.SmallShieldPotion), "2000", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 35)]),
        new(nameof(ItemPriceDefinitionNames.ShieldPotion), "4000", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 36)]),
        new(nameof(ItemPriceDefinitionNames.LargeShieldPotion), "6000", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 37)]),
        new(nameof(ItemPriceDefinitionNames.SmallComplexPotion), "2500", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 38)]),
        new(nameof(ItemPriceDefinitionNames.ComplexPotion), "5000", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 39)]),
        new(nameof(ItemPriceDefinitionNames.LargeComplexPotion), "7500", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 40)]),
        new(nameof(ItemPriceDefinitionNames.HornOfDinorant), "960000 + 300000 * optionCount", Items: [(13, 3)]),
        new(nameof(ItemPriceDefinitionNames.DevilsEye), "10000", Rows: [(1, 10_000), (2, 50_000), (3, 100_000), (4, 300_000), (5, 500_000), (6, 800_000), (7, 1_000_000)], Items: [(14, 17)]),
        new(nameof(ItemPriceDefinitionNames.DevilsKey), "15000", Rows: [(1, 15_000), (2, 75_000), (3, 150_000), (4, 450_000), (5, 750_000), (6, 1_200_000), (7, 1_500_000)], Items: [(14, 18)]),
        new(nameof(ItemPriceDefinitionNames.DevilsInvitation), "(level - 1) * 60000", Rows: [(1, 60_000), (2, 84_000)], Items: [(14, 19)]),
        new(nameof(ItemPriceDefinitionNames.RemedyOfLove), "900", Items: [(14, 20)]),
        new(nameof(ItemPriceDefinitionNames.Rena), "if(level = 3, durability * 3900, 9000)", Items: [(14, 21)]),
        new(nameof(ItemPriceDefinitionNames.Ale), "750", Items: [(14, 9)]),
        new(nameof(ItemPriceDefinitionNames.InvisibilityCloak), "600000 + (level - 1) * 60000", Rows: [(1, 150_000)], Items: [(13, 18)]),
        new(nameof(ItemPriceDefinitionNames.ScrollOfArchangel), "10000", Rows: [(1, 10_000), (2, 50_000), (3, 100_000), (4, 300_000), (5, 500_000), (6, 800_000), (7, 1_000_000), (8, 1_200_000)], Items: [(13, 16)]),
        new(nameof(ItemPriceDefinitionNames.BloodBone), "10000", Rows: [(1, 10_000), (2, 50_000), (3, 100_000), (4, 300_000), (5, 500_000), (6, 800_000), (7, 1_000_000), (8, 1_200_000)], Items: [(13, 17)]),
        new(nameof(ItemPriceDefinitionNames.IllusionTempleTickets), "(level + 1) * 200000", Rows: [(1, 500_000)], Items: [(13, 49), (13, 50), (13, 51)]),
        new(nameof(ItemPriceDefinitionNames.FlameAndFeatherOfCondor), "3000000", Items: [(13, 52), (13, 53)]),
        new(nameof(ItemPriceDefinitionNames.ArmorOfGuardsman), "5000", Items: [(13, 29)]),
        new(nameof(ItemPriceDefinitionNames.WizardsRing), "0", Rows: [(0, 30_000)], Items: [(13, 20)]),
        new(nameof(ItemPriceDefinitionNames.Spirit), "0", Rows: [(0, 30_000_000), (1, 15_000_000)], Items: [(13, 31)]),
        new(nameof(ItemPriceDefinitionNames.LostMap), "600000", Items: [(14, 28)]),
        new(nameof(ItemPriceDefinitionNames.SymbolOfKundun), "30000", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 29)]),
        new(nameof(ItemPriceDefinitionNames.HalloweenItems), "150", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 45), (14, 46), (14, 47), (14, 48), (14, 49), (14, 50)]),
        new(nameof(ItemPriceDefinitionNames.GemOfSecret), "0", Rows: [(0, 60_000)], Items: [(12, 26)]),
        new(nameof(ItemPriceDefinitionNames.ImperialGuardianItems), "30000", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 101), (14, 102), (14, 103), (14, 104), (14, 105), (14, 106), (14, 107), (14, 108), (14, 109)]),
        new(nameof(ItemPriceDefinitionNames.ChristmasStarAndFirecracker), "200000", Items: [(14, 51), (14, 63)]),
        new(nameof(ItemPriceDefinitionNames.CherryBlossomItems), "300", Scaling: ItemPriceQuantityScaling.PerPiece, Items: [(14, 85), (14, 86), (14, 87), (14, 90)]),
    ];

    private static readonly IReadOnlyList<SpecialPrice> GeneralPrices =
    [
        new(FixedValueName, "value"),
        new(PotionsName, "floor(floor(value^2 * 10 / 12) * 2^level / 10) * 10", Scaling: ItemPriceQuantityScaling.PerPiece, Rounding: ItemPriceRounding.Tens),
        new(ValueBasedName, "floor(value^2 * 10 / 12)"),
        new(AccessoriesName, "(dropLevel^3 + 100) * (1 + healthRecoveryOptionLevel)"),
        new(DarkRavenName, "level * 1000000"),
        new(DarkHorseName, "level * 2000000"),
        new(OneHandedName, DiscountedFormula, Modifiers: ItemPriceModifiers.All),
        new(OneHandedWithoutSkillValueName, DiscountedFormula, Modifiers: ItemPriceModifiers.All & ~ItemPriceModifiers.Skill),
        new(WithoutSkillValueName, null, Modifiers: ItemPriceModifiers.All & ~ItemPriceModifiers.Skill),
    ];

    /// <summary>
    /// The prices of the items which are rented in the cash shop. They can only be sold to an NPC once they
    /// expired (<see cref="ItemDefinition.IsSellableWhenExpired"/>), for the small fixed price the client shows:
    /// a third of the buying price, rounded to tens, without a reduction by the durability.
    /// </summary>
    /// <remarks>
    /// They come after the other prices, so that the numbers (and GUIDs) of the existing definitions don't change.
    /// </remarks>
    private static readonly IReadOnlyList<SpecialPrice> RentalPrices =
    [
        new(nameof(ItemPriceDefinitionNames.RentalItems), "3000", Rounding: ItemPriceRounding.Tens, Items: [(13, 64), (13, 65), (13, 76), (13, 80), (13, 109), (13, 110), (13, 111), (13, 112), (13, 113), (13, 114), (13, 115)]),
        new(nameof(ItemPriceDefinitionNames.SkeletonRentalItems), "6000", Rounding: ItemPriceRounding.Tens, Items: [(13, 122), (13, 123)]),
        new(nameof(ItemPriceDefinitionNames.SmallWingsAndCapes), "240", Rounding: ItemPriceRounding.Tens, Items: [(12, 130), (12, 131), (12, 132), (12, 133), (12, 134), (12, 135)]),
    ];

    /// <summary>
    /// Initializes a new instance of the <see cref="ItemPriceDefinitions"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public ItemPriceDefinitions(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    private static IEnumerable<SpecialPrice> AllPrices => SpecialPrices.Concat(GeneralPrices).Concat(RentalPrices);

    /// <summary>
    /// Creates all price definitions and assigns them to the items which don't have one yet.
    /// Existing price definitions with the same name are reused, so it can be applied more than once.
    /// </summary>
    /// <remarks>
    /// All definitions are created, even if no item of the version uses them, e.g. Remedy of Love.
    /// They are ready to be assigned to items which a server owner adds.
    /// </remarks>
    public override void Initialize()
    {
        foreach (var price in AllPrices)
        {
            this.GetOrCreateDefinition(price);
        }

        this.AssignPrices(this.GameConfiguration.Items);
    }

    /// <summary>
    /// Assigns the prices of the rented items (see <see cref="RentalPrices"/>) to the items of an existing configuration,
    /// which got the general price of the accessories before.
    /// </summary>
    /// <remarks>
    /// An item which has another price definition keeps it, because a server owner chose it.
    /// </remarks>
    public void AssignRentalPrices()
    {
        var accessoriesName = ItemPriceDefinitionNames.ResourceManager.GetLocalizedString(AccessoriesName);
        foreach (var price in RentalPrices)
        {
            var definition = this.GetOrCreateDefinition(price);
            foreach (var (group, number) in price.Items)
            {
                if (this.GameConfiguration.Items.FirstOrDefault(item => item.Group == group && item.Number == number) is { } item
                    && (item.PriceDefinition is null
                        || item.PriceDefinition.Name.SourceKey == accessoriesName.SourceKey
                        || item.PriceDefinition.Name.ValueInNeutralLanguage == accessoriesName.ValueInNeutralLanguage))
                {
                    item.PriceDefinition = definition;
                }
            }
        }
    }

    /// <summary>
    /// Assigns the price definitions to items which an update adds and which have none yet. A missing definition is
    /// created, because older databases don't have the ones which were added later.
    /// </summary>
    /// <param name="items">The added items.</param>
    public void AssignPrices(IEnumerable<ItemDefinition> items)
    {
        var specialPrices = GetSpecialPrices();
        foreach (var item in items.Where(item => item.PriceDefinition is null))
        {
            if (GetPrice(item, specialPrices) is { } price)
            {
                item.PriceDefinition = this.GetOrCreateDefinition(price);
            }
        }
    }

    /// <summary>
    /// Assigns the existing price definition which the shared rules select for the item, if there is one.
    /// </summary>
    /// <remarks>
    /// Data sources call it for the items they create, so that their items get the same price definition as the items
    /// of a new database, independent of the installation order. It only assigns existing definitions, so a data
    /// source never creates or owns the shared price definitions.
    /// </remarks>
    /// <param name="configuration">The game configuration with the price definitions.</param>
    /// <param name="item">The item definition.</param>
    internal static void AssignPriceDefinition(GameConfiguration configuration, ItemDefinition item)
    {
        if (item.PriceDefinition is not null)
        {
            return;
        }

        if (GetPrice(item, GetSpecialPrices()) is { } price)
        {
            item.PriceDefinition = FindDefinition(configuration, price)
                ?? throw new InvalidOperationException(
                    $"The price definition '{price.Name}' for item {item.Group}/{item.Number} is missing. Initialize the item price definitions before the plug-in data.");
        }
    }

    private static Dictionary<int, SpecialPrice> GetSpecialPrices()
    {
        return SpecialPrices.Concat(RentalPrices)
            .SelectMany(price => price.Items.Select(item => (Key: GetKey(item.Group, item.Number), Price: price)))
            .ToDictionary(entry => entry.Key, entry => entry.Price);
    }

    private static int GetKey(byte group, short number) => (number << 8) + group;

    private static bool IsPotion(ItemDefinition item) => item.Group == 14 && item.Number <= 8;

    private static bool IsAccessory(ItemDefinition item)
    {
        return (item.Group == 12 && ((item.Number > 6 && item.Number < 36) || (item.Number > 43 && item.Number != 50)))
               || item.Group == 13
               || item.Group == 15;
    }

    private static SpecialPrice GetGeneralPrice(string name) => GeneralPrices.First(price => price.Name == name);

    private static SpecialPrice? GetPrice(ItemDefinition item, Dictionary<int, SpecialPrice> specialPrices)
    {
        if (item.Value > 0 && (item.Group == 15 || item.Group == 12))
        {
            return GetGeneralPrice(FixedValueName);
        }

        if (item.IsTrainablePet())
        {
            return GetGeneralPrice(item is { Group: 13, Number: 5 } ? DarkRavenName : DarkHorseName);
        }

        if (specialPrices.TryGetValue(GetKey(item.Group, item.Number), out var specialPrice))
        {
            return specialPrice;
        }

        if (item.Value > 0)
        {
            return GetGeneralPrice(IsPotion(item) ? PotionsName : ValueBasedName);
        }

        if (IsAccessory(item))
        {
            return GetGeneralPrice(AccessoriesName);
        }

        var isDiscounted = (item.Group < 6 && item.Width < 2) || item.Group == 6;
        var hasSkillWithoutValue = item.Skill is { } skill && SkillsWithoutValue.Contains(skill.Number);
        return (isDiscounted, hasSkillWithoutValue) switch
        {
            (true, true) => GetGeneralPrice(OneHandedWithoutSkillValueName),
            (true, false) => GetGeneralPrice(OneHandedName),
            (false, true) => GetGeneralPrice(WithoutSkillValueName),
            _ => null, // automatic equipment price
        };
    }

    private static ItemPriceDefinition? FindDefinition(GameConfiguration configuration, SpecialPrice price)
    {
        var name = ItemPriceDefinitionNames.ResourceManager.GetLocalizedString(price.Name);
        return configuration.ItemPriceDefinitions.FirstOrDefault(definition =>
            definition.Name.SourceKey == name.SourceKey || definition.Name.ValueInNeutralLanguage == name.ValueInNeutralLanguage);
    }

    private ItemPriceDefinition GetOrCreateDefinition(SpecialPrice price)
    {
        if (FindDefinition(this.GameConfiguration, price) is { } existingDefinition)
        {
            return existingDefinition;
        }

        var name = ItemPriceDefinitionNames.ResourceManager.GetLocalizedString(price.Name);

        var number = (short)(AllPrices.ToList().IndexOf(price) + 1);
        var definition = this.Context.CreateNew<ItemPriceDefinition>();
        definition.SetGuid(number);
        definition.Name = name;
        definition.BasePriceFormula = price.Formula;
        definition.QuantityScaling = price.Scaling;
        definition.Modifiers = price.Modifiers;
        definition.SellingPriceRounding = price.Rounding;
        definition.CraftingReferencePrice = price.CraftingReferencePrice;
        foreach (var (level, levelPrice) in price.Rows ?? [])
        {
            var row = this.Context.CreateNew<ItemLevelPrice>();
            row.SetGuid(number, (short)level);
            row.Level = level;
            row.Price = levelPrice;
            definition.PricePerLevel.Add(row);
        }

        this.GameConfiguration.ItemPriceDefinitions.Add(definition);
        return definition;
    }

    /// <summary>
    /// The price of an item, from which an <see cref="ItemPriceDefinition"/> is created.
    /// </summary>
    /// <param name="Name">The resource key of the name of the price definition, see <see cref="ItemPriceDefinitionNames"/>.</param>
    /// <param name="Formula">The base price formula.</param>
    /// <param name="Scaling">The quantity scaling.</param>
    /// <param name="Rounding">The selling price rounding.</param>
    /// <param name="Modifiers">The applicable price modifiers.</param>
    /// <param name="CraftingReferencePrice">The crafting reference price.</param>
    /// <param name="Rows">The fixed prices per item level.</param>
    /// <param name="Items">The group and number of the items which have this price.</param>
    private sealed record SpecialPrice(
        string Name,
        string? Formula,
        ItemPriceQuantityScaling Scaling = ItemPriceQuantityScaling.None,
        ItemPriceRounding Rounding = ItemPriceRounding.Default,
        ItemPriceModifiers Modifiers = ItemPriceModifiers.None,
        long? CraftingReferencePrice = null,
        (int Level, long Price)[]? Rows = null,
        (byte Group, short Number)[]? Items = null)
    {
        /// <summary>
        /// Gets the group and number of the items which have this price.
        /// </summary>
        public (byte Group, short Number)[] Items { get; init; } = Items ?? [];
    }
}
