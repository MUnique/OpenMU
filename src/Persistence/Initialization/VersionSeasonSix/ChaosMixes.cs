// <copyright file="ChaosMixes.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Items;

/// <summary>
/// Initializer for chaos mixes.
/// </summary>
/// <remarks>
/// The Talisman of Luck and the Talisman of Chaos Assembly are added to the craftings which accept them
/// by the <see cref="Items.CraftingTalismans"/>.
/// </remarks>
public class ChaosMixes : InitializerBase
{
    /// <summary>
    /// The highest level of the fruits which the fruit crafting creates.
    /// </summary>
    internal const byte FruitMaximumLevel = 4;

    private const short FruitLevelTableNumber = 4;

    /// <summary>
    /// The weights of the fruit levels 0 to 4, the higher levels are less likely.
    /// </summary>
    private static readonly (int Level, double Weight)[] FruitLevelWeights = [(0, 30), (1, 25), (2, 20), (3, 20), (4, 5)];

    /// <summary>
    /// Initializes a new instance of the <see cref="ChaosMixes"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public ChaosMixes(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        var chaosGoblin = this.GameConfiguration.Monsters.First(m => m.NpcWindow == NpcWindow.ChaosMachine);
        chaosGoblin.ItemCraftings.Add(this.ChaosWeaponCrafting());
        chaosGoblin.ItemCraftings.Add(this.FruitCrafting());
        chaosGoblin.ItemCraftings.Add(this.DinorantCrafting());
        chaosGoblin.ItemCraftings.Add(this.PotionOfBlessCrafting());
        chaosGoblin.ItemCraftings.Add(this.PotionOfSoulCrafting());
        chaosGoblin.ItemCraftings.Add(this.ItemLevelUpgradeCrafting(3, 10));
        chaosGoblin.ItemCraftings.Add(this.ItemLevelUpgradeCrafting(4, 11));
        chaosGoblin.ItemCraftings.Add(this.ItemLevelUpgradeCrafting(22, 12));
        chaosGoblin.ItemCraftings.Add(this.ItemLevelUpgradeCrafting(23, 13));
        chaosGoblin.ItemCraftings.Add(this.ItemLevelUpgradeCrafting(49, 14));
        chaosGoblin.ItemCraftings.Add(this.ItemLevelUpgradeCrafting(50, 15));
        chaosGoblin.ItemCraftings.Add(this.BloodCastleTicketCrafting());
        chaosGoblin.ItemCraftings.Add(this.DevilSquareTicketCrafting());
        chaosGoblin.ItemCraftings.Add(this.IllusionTempleTicketCrafting());
        chaosGoblin.ItemCraftings.Add(this.LifeStoneCrafting());
        chaosGoblin.ItemCraftings.Add(this.SmallShieldPotionCrafting());
        chaosGoblin.ItemCraftings.Add(this.MediumShieldPotionCrafting());
        chaosGoblin.ItemCraftings.Add(this.LargeShieldPotionCrafting());
        chaosGoblin.ItemCraftings.Add(this.FenrirStage1Crafting());
        chaosGoblin.ItemCraftings.Add(this.FenrirStage2Crafting());
        chaosGoblin.ItemCraftings.Add(this.FenrirStage3Crafting());
        chaosGoblin.ItemCraftings.Add(this.FenrirUpgradeCrafting());
        chaosGoblin.ItemCraftings.Add(this.FirstWingsCrafting());
        chaosGoblin.ItemCraftings.Add(this.CapeCrafting());
        chaosGoblin.ItemCraftings.Add(this.SecondWingsCrafting());
        chaosGoblin.ItemCraftings.Add(this.ThirdWingsStage1Crafting());
        chaosGoblin.ItemCraftings.Add(this.ThirdWingsStage2Crafting());
        chaosGoblin.ItemCraftings.Add(this.Level380OptionCrafting());
        chaosGoblin.ItemCraftings.Add(this.SecromiconCrafting());
        new GoblinBoxItems(this.Context, this.GameConfiguration).AddCraftings();

        var elphis = this.GameConfiguration.Monsters.Single(m => m.NpcWindow == NpcWindow.ElphisRefinery);
        elphis.ItemCraftings.Add(this.GemstoneRefinery());

        var petTrainer = this.GameConfiguration.Monsters.Single(m => m.NpcWindow == NpcWindow.PetTrainer);
        petTrainer.ItemCraftings.Add(this.DarkHorseCrafting());
        petTrainer.ItemCraftings.Add(this.DarkRavenCrafting());

        var osbourne = this.GameConfiguration.Monsters.Single(m => m.NpcWindow == NpcWindow.RefineStoneMaking);
        osbourne.ItemCraftings.Add(this.RefineStoneCrafting());

        var jerridon = this.GameConfiguration.Monsters.Single(m => m.NpcWindow == NpcWindow.RemoveJohOption);
        jerridon.ItemCraftings.Add(this.RestoreItemCrafting());

        var cherryBlossomSpirit = this.GameConfiguration.Monsters.Single(m => m.NpcWindow == NpcWindow.CherryBlossomBranchesAssembly);
        cherryBlossomSpirit.ItemCraftings.Add(this.CherryBlossomEventCrafting());

        var david = this.GameConfiguration.Monsters.Single(m => m.NpcWindow == NpcWindow.CombineLuckyItem);
        david.ItemCraftings.Add(new LuckyItems(this.Context, this.GameConfiguration).CreateTicketExchangeCrafting());

        LordsMix.AddIfMissing(this.Context, this.GameConfiguration);
    }

    /// <summary>
    /// Gets the table of the levels of the fruits which the fruit crafting creates, or creates it if it doesn't exist yet.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <returns>The existing or created table.</returns>
    internal static WeightedValueTable GetOrCreateFruitLevelTable(IContext context, GameConfiguration gameConfiguration)
    {
        return WeightedValueTableFactory.GetOrCreate(
            context,
            gameConfiguration,
            FruitLevelTableNumber,
            LocalizedString.FromResource(() => WeightedValueTableNames.FruitLevel),
            LocalizedString.FromResource(() => WeightedValueTableNames.FruitLevelDescription),
            FruitLevelWeights);
    }

    private ItemCrafting ItemLevelUpgradeCrafting(byte craftingNumber, byte targetLevel)
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = CraftingNames.ResourceManager.GetLocalizedString($"Plus{targetLevel}ItemCombination");
        crafting.Number = craftingNumber;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();

        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.Money = 2_000_000 * (targetLevel - 9);
        craftingSettings.SuccessPercent = (byte)(60 - ((targetLevel - 10) / 2 * 5));
        craftingSettings.SuccessPercentageAdditionForLuck = 25;
        craftingSettings.SuccessPercentageAdditionForExcellentItem = -10;
        craftingSettings.SuccessPercentageAdditionForAncientItem = -10;
        craftingSettings.SuccessPercentageAdditionForGuardianItem = -10;
        craftingSettings.SuccessPercentageAdditionForSocketItem = -20;

        // Requirements:
        var item = this.Context.CreateNew<ItemCraftingRequiredItem>();
        item.Reference = 1;
        item.MinimumAmount = 1;
        item.MaximumAmount = 1;
        item.MinimumItemLevel = (byte)(targetLevel - 1);
        item.MaximumItemLevel = item.MinimumItemLevel;
        item.FailResult = MixResult.Disappear;
        item.SuccessResult = MixResult.StaysAsIs;
        craftingSettings.RequiredItems.Add(item);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        craftingSettings.RequiredItems.Add(chaos);

        var bless = this.Context.CreateNew<ItemCraftingRequiredItem>();
        bless.MinimumAmount = (byte)(targetLevel - 9);
        bless.MaximumAmount = bless.MinimumAmount;
        bless.SuccessResult = MixResult.Disappear;
        bless.FailResult = MixResult.Disappear;
        bless.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Bless"));
        craftingSettings.RequiredItems.Add(bless);

        var soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        soul.MinimumAmount = (byte)(targetLevel - 9);
        soul.MaximumAmount = soul.MinimumAmount;
        soul.SuccessResult = MixResult.Disappear;
        soul.FailResult = MixResult.Disappear;
        soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Soul"));
        craftingSettings.RequiredItems.Add(soul);

        // Result:
        var upgrade = this.Context.CreateNew<ItemCraftingResultItem>();
        upgrade.Reference = 1;
        upgrade.AddLevel = 1;
        craftingSettings.ResultItems.Add(upgrade);
        return crafting;
    }

    private ItemCrafting ChaosWeaponCrafting()
    {
        var chaosWeapon = this.Context.CreateNew<ItemCrafting>();
        chaosWeapon.Name = LocalizedString.FromResource(() => CraftingNames.ChaosWeapon);
        chaosWeapon.Number = 1;
        chaosWeapon.ItemCraftingHandlerClassName = typeof(ChaosWeaponAndFirstWingsCrafting).FullName!;
        var chaosWeaponSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        chaosWeapon.SimpleCraftingSettings = chaosWeaponSettings;
        chaosWeaponSettings.MoneyPerFinalSuccessPercentage = 10_000;
        chaosWeaponSettings.NpcPriceDivisor = 20_000;

        // Requirements:
        var randomItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomItem.MinimumAmount = 1;
        randomItem.MinimumItemLevel = 4;
        randomItem.MaximumItemLevel = 15;
        randomItem.FailResult = MixResult.ChaosWeaponAndFirstWingsDowngradedRandom;
        randomItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        randomItem.SuccessResult = MixResult.Disappear;
        chaosWeaponSettings.RequiredItems.Add(randomItem);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        chaosWeaponSettings.RequiredItems.Add(chaos);

        var bless = this.Context.CreateNew<ItemCraftingRequiredItem>();
        bless.MinimumAmount = 0;
        bless.SuccessResult = MixResult.Disappear;
        bless.FailResult = MixResult.Disappear;
        bless.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Bless"));
        chaosWeaponSettings.RequiredItems.Add(bless);

        var soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        soul.MinimumAmount = 0;
        soul.SuccessResult = MixResult.Disappear;
        soul.FailResult = MixResult.Disappear;
        soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Soul"));
        chaosWeaponSettings.RequiredItems.Add(soul);

        // Result:
        chaosWeaponSettings.ResultItemSelect = ResultItemSelection.Any;

        var chaosDragonAxe = this.Context.CreateNew<ItemCraftingResultItem>();
        chaosDragonAxe.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Chaos Dragon Axe");
        chaosDragonAxe.RandomMinimumLevel = 0;
        chaosDragonAxe.RandomMaximumLevel = 4;
        chaosWeaponSettings.ResultItems.Add(chaosDragonAxe);

        var chaosNatureBow = this.Context.CreateNew<ItemCraftingResultItem>();
        chaosNatureBow.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Chaos Nature Bow");
        chaosNatureBow.RandomMinimumLevel = 0;
        chaosNatureBow.RandomMaximumLevel = 4;
        chaosWeaponSettings.ResultItems.Add(chaosNatureBow);

        var chaosLightningStaff = this.Context.CreateNew<ItemCraftingResultItem>();
        chaosLightningStaff.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Chaos Lightning Staff");
        chaosLightningStaff.RandomMinimumLevel = 0;
        chaosLightningStaff.RandomMaximumLevel = 4;
        chaosWeaponSettings.ResultItems.Add(chaosLightningStaff);

        return chaosWeapon;
    }

    private ItemCrafting FirstWingsCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.FirstWings);
        crafting.Number = 11;
        crafting.ItemCraftingHandlerClassName = typeof(ChaosWeaponAndFirstWingsCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.MoneyPerFinalSuccessPercentage = 10_000;
        craftingSettings.NpcPriceDivisor = 20_000;

        // Requirements:
        var chaosWeapon = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaosWeapon.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 4 && item.Number == 6));
        chaosWeapon.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 2 && item.Number == 6));
        chaosWeapon.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 5 && item.Number == 7));
        chaosWeapon.MinimumAmount = 1;
        chaosWeapon.MaximumAmount = 1;
        chaosWeapon.MinimumItemLevel = 4;
        chaosWeapon.MaximumItemLevel = 15;
        chaosWeapon.FailResult = MixResult.ChaosWeaponAndFirstWingsDowngradedRandom;
        chaosWeapon.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        chaosWeapon.SuccessResult = MixResult.Disappear;
        craftingSettings.RequiredItems.Add(chaosWeapon);

        var randomItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomItem.MinimumAmount = 0;
        randomItem.MinimumItemLevel = 4;
        randomItem.MaximumItemLevel = 15;
        randomItem.FailResult = MixResult.Disappear;
        randomItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        randomItem.SuccessResult = MixResult.Disappear;
        craftingSettings.RequiredItems.Add(randomItem);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        craftingSettings.RequiredItems.Add(chaos);

        var bless = this.Context.CreateNew<ItemCraftingRequiredItem>();
        bless.MinimumAmount = 0;
        bless.SuccessResult = MixResult.Disappear;
        bless.FailResult = MixResult.Disappear;
        bless.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Bless"));
        craftingSettings.RequiredItems.Add(bless);

        var soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        soul.MinimumAmount = 0;
        soul.SuccessResult = MixResult.Disappear;
        soul.FailResult = MixResult.Disappear;
        soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Soul"));
        craftingSettings.RequiredItems.Add(soul);

        // Result:
        craftingSettings.ResultItemSelect = ResultItemSelection.Any;

        var fairyWings = this.Context.CreateNew<ItemCraftingResultItem>();
        fairyWings.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 0);
        craftingSettings.ResultItems.Add(fairyWings);

        var heavenWings = this.Context.CreateNew<ItemCraftingResultItem>();
        heavenWings.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 1);
        craftingSettings.ResultItems.Add(heavenWings);

        var satanWings = this.Context.CreateNew<ItemCraftingResultItem>();
        satanWings.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 2);
        craftingSettings.ResultItems.Add(satanWings);

        var miseryWings = this.Context.CreateNew<ItemCraftingResultItem>();
        miseryWings.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 41);
        craftingSettings.ResultItems.Add(miseryWings);

        return crafting;
    }

    private ItemCrafting SecondWingsCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.SecondWings);
        crafting.Number = 7;
        crafting.ItemCraftingHandlerClassName = typeof(SecondWingsCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.Money = 5_000_000;
        craftingSettings.MaximumSuccessPercent = 90;

        // Requirements:
        var firstWing = this.Context.CreateNew<ItemCraftingRequiredItem>();
        firstWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 0));
        firstWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 1));
        firstWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 2));
        firstWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 41));
        firstWing.MinimumAmount = 1;
        firstWing.MaximumAmount = 1;
        firstWing.MinimumItemLevel = 0;
        firstWing.MaximumItemLevel = 15;
        firstWing.NpcPriceDivisor = 4_000_000;
        firstWing.FailResult = MixResult.Disappear;
        firstWing.SuccessResult = MixResult.Disappear;
        craftingSettings.RequiredItems.Add(firstWing);

        var randomExcItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomExcItem.MinimumAmount = 0;
        randomExcItem.MinimumItemLevel = 4;
        randomExcItem.MaximumItemLevel = 15;
        randomExcItem.NpcPriceDivisor = 40_000;
        randomExcItem.FailResult = MixResult.Disappear;
        randomExcItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Excellent));
        randomExcItem.SuccessResult = MixResult.Disappear;
        craftingSettings.RequiredItems.Add(randomExcItem);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        craftingSettings.RequiredItems.Add(chaos);

        var feather = this.Context.CreateNew<ItemCraftingRequiredItem>();
        feather.MinimumAmount = 1;
        feather.MaximumAmount = 1;
        feather.SuccessResult = MixResult.Disappear;
        feather.FailResult = MixResult.Disappear;
        feather.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Loch's Feather"));
        craftingSettings.RequiredItems.Add(feather);

        // Result:
        craftingSettings.ResultItemSelect = ResultItemSelection.Any;
        craftingSettings.ResultItemLuckOptionChance = 20;
        craftingSettings.ResultItemExcellentOptionChance = 20;
        craftingSettings.ResultItemMaxExcOptionCount = 1;

        var wingsOfSpirit = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfSpirit.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 3);
        craftingSettings.ResultItems.Add(wingsOfSpirit);

        var wingsOfSoul = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfSoul.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 4);
        craftingSettings.ResultItems.Add(wingsOfSoul);

        var wingsOfDragon = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfDragon.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 5);
        craftingSettings.ResultItems.Add(wingsOfDragon);

        var wingsOfDarkness = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfDarkness.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 6);
        craftingSettings.ResultItems.Add(wingsOfDarkness);

        var wingsOfDespair = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfDespair.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 42);
        craftingSettings.ResultItems.Add(wingsOfDespair);

        return crafting;
    }

    private ItemCrafting ThirdWingsStage1Crafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.ThirdWingsStage1);
        crafting.Number = 38;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.MoneyPerFinalSuccessPercentage = 200_000;
        craftingSettings.SuccessPercent = 1;
        craftingSettings.MaximumSuccessPercent = 60;

        // Requirements:
        var secondWing = this.Context.CreateNew<ItemCraftingRequiredItem>();
        secondWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 3));
        secondWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 4));
        secondWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 5));
        secondWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 6));
        secondWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 42));
        secondWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 49)); // Cape of Fighter
        secondWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 13 && item.Number == 30)); // Cape of Lord
        secondWing.MinimumAmount = 1;
        secondWing.MaximumAmount = 1;
        secondWing.MinimumItemLevel = 9;
        secondWing.MaximumItemLevel = 15;
        secondWing.FailResult = MixResult.ThirdWingsDowngradedRandom;
        secondWing.SuccessResult = MixResult.Disappear;
        secondWing.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        craftingSettings.RequiredItems.Add(secondWing);

        var randomAncientItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomAncientItem.MinimumAmount = 1;
        randomAncientItem.MinimumItemLevel = 7;
        randomAncientItem.MaximumItemLevel = 15;
        randomAncientItem.NpcPriceDivisor = 300_000;
        randomAncientItem.FailResult = MixResult.ThirdWingsDowngradedRandom;
        randomAncientItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.AncientBonus));
        randomAncientItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        randomAncientItem.SuccessResult = MixResult.Disappear;
        craftingSettings.RequiredItems.Add(randomAncientItem);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        craftingSettings.RequiredItems.Add(chaos);

        var creation = this.Context.CreateNew<ItemCraftingRequiredItem>();
        creation.MinimumAmount = 1;
        creation.MaximumAmount = 1;
        creation.SuccessResult = MixResult.Disappear;
        creation.FailResult = MixResult.Disappear;
        creation.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Creation"));
        craftingSettings.RequiredItems.Add(creation);

        var stackOf10Soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        stackOf10Soul.MinimumAmount = 1;
        stackOf10Soul.MaximumAmount = 1;
        stackOf10Soul.SuccessResult = MixResult.Disappear;
        stackOf10Soul.FailResult = MixResult.Disappear;
        stackOf10Soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Packed Jewel of Soul"));
        craftingSettings.RequiredItems.Add(stackOf10Soul);

        // Result:
        var featherOfCondor = this.Context.CreateNew<ItemCraftingResultItem>();
        featherOfCondor.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 13 && i.Number == 53);
        craftingSettings.ResultItems.Add(featherOfCondor);

        return crafting;
    }

    private ItemCrafting ThirdWingsStage2Crafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.ThirdWingsStage2);
        crafting.Number = 39;
        crafting.ItemCraftingHandlerClassName = typeof(ThirdWingsCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.MoneyPerFinalSuccessPercentage = 200_000;
        craftingSettings.SuccessPercent = 1;
        craftingSettings.MaximumSuccessPercent = 40;

        // Requirements:
        var randomExcItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomExcItem.MinimumAmount = 1;
        randomExcItem.MinimumItemLevel = 9;
        randomExcItem.MaximumItemLevel = 15;
        randomExcItem.NpcPriceDivisor = 3_000_000;
        randomExcItem.FailResult = MixResult.ThirdWingsDowngradedRandom;
        randomExcItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Excellent));
        randomExcItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        randomExcItem.SuccessResult = MixResult.Disappear;
        craftingSettings.RequiredItems.Add(randomExcItem);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        craftingSettings.RequiredItems.Add(chaos);

        var creation = this.Context.CreateNew<ItemCraftingRequiredItem>();
        creation.MinimumAmount = 1;
        creation.MaximumAmount = 1;
        creation.SuccessResult = MixResult.Disappear;
        creation.FailResult = MixResult.Disappear;
        creation.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Creation"));
        craftingSettings.RequiredItems.Add(creation);

        var stackOf10Soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        stackOf10Soul.MinimumAmount = 1;
        stackOf10Soul.MaximumAmount = 1;
        stackOf10Soul.SuccessResult = MixResult.Disappear;
        stackOf10Soul.FailResult = MixResult.Disappear;
        stackOf10Soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Packed Jewel of Soul"));
        craftingSettings.RequiredItems.Add(stackOf10Soul);

        var stackOf10Bless = this.Context.CreateNew<ItemCraftingRequiredItem>();
        stackOf10Bless.MinimumAmount = 1;
        stackOf10Bless.MaximumAmount = 1;
        stackOf10Bless.SuccessResult = MixResult.Disappear;
        stackOf10Bless.FailResult = MixResult.Disappear;
        stackOf10Bless.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Packed Jewel of Bless"));
        craftingSettings.RequiredItems.Add(stackOf10Bless);

        var feather = this.Context.CreateNew<ItemCraftingRequiredItem>();
        feather.MinimumAmount = 1;
        feather.MaximumAmount = 1;
        feather.SuccessResult = MixResult.Disappear;
        feather.FailResult = MixResult.Disappear;
        feather.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Feather of Condor"));
        craftingSettings.RequiredItems.Add(feather);

        var flame = this.Context.CreateNew<ItemCraftingRequiredItem>();
        flame.MinimumAmount = 1;
        flame.MaximumAmount = 1;
        flame.SuccessResult = MixResult.Disappear;
        flame.FailResult = MixResult.Disappear;
        flame.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Flame of Condor"));
        craftingSettings.RequiredItems.Add(flame);

        // Result:
        craftingSettings.ResultItemSelect = ResultItemSelection.Any;
        craftingSettings.ResultItemLuckOptionChance = 5;

        var wingsOfStorm = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfStorm.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 36);
        craftingSettings.ResultItems.Add(wingsOfStorm);

        var wingsOfEternal = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfEternal.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 37);
        craftingSettings.ResultItems.Add(wingsOfEternal);

        var wingsOfIllusion = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfIllusion.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 38);
        craftingSettings.ResultItems.Add(wingsOfIllusion);

        var wingsOfRuin = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfRuin.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 39);
        craftingSettings.ResultItems.Add(wingsOfRuin);

        var capeOfEmperor = this.Context.CreateNew<ItemCraftingResultItem>();
        capeOfEmperor.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 40);
        craftingSettings.ResultItems.Add(capeOfEmperor);

        var wingsOfDimension = this.Context.CreateNew<ItemCraftingResultItem>();
        wingsOfDimension.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 43);
        craftingSettings.ResultItems.Add(wingsOfDimension);

        var capeOfOverrule = this.Context.CreateNew<ItemCraftingResultItem>();
        capeOfOverrule.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 50);
        craftingSettings.ResultItems.Add(capeOfOverrule);

        return crafting;
    }

    private ItemCrafting CapeCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.CapeOfLordFighter);
        crafting.Number = 24;
        crafting.ItemCraftingHandlerClassName = typeof(SecondWingsCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.Money = 5_000_000;
        craftingSettings.MaximumSuccessPercent = 90;

        // Requirements:
        var firstWing = this.Context.CreateNew<ItemCraftingRequiredItem>();
        firstWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 0));
        firstWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 1));
        firstWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 2));
        firstWing.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 12 && item.Number == 41));
        firstWing.MinimumAmount = 1;
        firstWing.MaximumAmount = 1;
        firstWing.MinimumItemLevel = 0;
        firstWing.MaximumItemLevel = 15;
        firstWing.NpcPriceDivisor = 4_000_000;
        firstWing.FailResult = MixResult.Disappear;
        firstWing.SuccessResult = MixResult.Disappear;
        craftingSettings.RequiredItems.Add(firstWing);

        var randomExcItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomExcItem.MinimumAmount = 0;
        randomExcItem.MinimumItemLevel = 4;
        randomExcItem.MaximumItemLevel = 15;
        randomExcItem.NpcPriceDivisor = 40_000;
        randomExcItem.FailResult = MixResult.Disappear;
        randomExcItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Excellent));
        randomExcItem.SuccessResult = MixResult.Disappear;
        craftingSettings.RequiredItems.Add(randomExcItem);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        craftingSettings.RequiredItems.Add(chaos);

        var crest = this.Context.CreateNew<ItemCraftingRequiredItem>();
        crest.MinimumAmount = 1;
        crest.MaximumAmount = 1;
        crest.SuccessResult = MixResult.Disappear;
        crest.FailResult = MixResult.Disappear;

        // A monarch's crest is a Loch's Feather+1
        crest.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Loch's Feather"));
        crest.MinimumItemLevel = 1;
        crest.MaximumItemLevel = 1;
        craftingSettings.RequiredItems.Add(crest);

        // Result:
        craftingSettings.ResultItemSelect = ResultItemSelection.Any;
        craftingSettings.ResultItemLuckOptionChance = 20;
        craftingSettings.ResultItemExcellentOptionChance = 20;
        craftingSettings.ResultItemMaxExcOptionCount = 1;

        var capeOfLord = this.Context.CreateNew<ItemCraftingResultItem>();
        capeOfLord.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 13 && i.Number == 30);
        craftingSettings.ResultItems.Add(capeOfLord);

        var capeOfFighter = this.Context.CreateNew<ItemCraftingResultItem>();
        capeOfFighter.ItemDefinition = this.GameConfiguration.Items.First(i => i.Group == 12 && i.Number == 49);
        craftingSettings.ResultItems.Add(capeOfFighter);

        return crafting;
    }

    private ItemCrafting FruitCrafting()
    {
        var fruitCrafting = this.Context.CreateNew<ItemCrafting>();
        fruitCrafting.Name = LocalizedString.FromResource(() => CraftingNames.Fruits);
        fruitCrafting.Number = 6;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        fruitCrafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.Money = 3_000_000;
        craftingSettings.SuccessPercent = 90;
        craftingSettings.ResultItemLevelTable = GetOrCreateFruitLevelTable(this.Context, this.GameConfiguration);

        // Requirements:
        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        craftingSettings.RequiredItems.Add(chaos);

        var creation = this.Context.CreateNew<ItemCraftingRequiredItem>();
        creation.MinimumAmount = 1;
        creation.MaximumAmount = 1;
        creation.SuccessResult = MixResult.Disappear;
        creation.FailResult = MixResult.Disappear;
        creation.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Creation"));
        craftingSettings.RequiredItems.Add(creation);

        // Result:
        var fruit = this.Context.CreateNew<ItemCraftingResultItem>();
        fruit.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Fruits");
        fruit.RandomMaximumLevel = FruitMaximumLevel;
        craftingSettings.ResultItems.Add(fruit);

        return fruitCrafting;
    }

    private ItemCrafting PotionOfBlessCrafting()
    {
        var potionCrafting = this.Context.CreateNew<ItemCrafting>();
        potionCrafting.Name = LocalizedString.FromResource(() => CraftingNames.PotionOfBless);
        potionCrafting.Number = 15;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        potionCrafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.Money = 100_000;
        craftingSettings.SuccessPercent = 100;
        craftingSettings.MultipleAllowed = true;

        // Requirements:
        var bless = this.Context.CreateNew<ItemCraftingRequiredItem>();
        bless.MinimumAmount = 1;
        bless.Reference = 1;
        bless.SuccessResult = MixResult.Disappear;
        bless.FailResult = MixResult.Disappear;
        bless.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Bless"));
        craftingSettings.RequiredItems.Add(bless);

        // Result:
        var potion = this.Context.CreateNew<ItemCraftingResultItem>();
        potion.ItemDefinition = this.GameConfiguration.Items.First(i => i.Number == ItemConstants.SiegePotion.Number && i.Group == ItemConstants.SiegePotion.Group);
        potion.Durability = 10;
        craftingSettings.ResultItems.Add(potion);

        return potionCrafting;
    }

    private ItemCrafting PotionOfSoulCrafting()
    {
        var potionCrafting = this.Context.CreateNew<ItemCrafting>();
        potionCrafting.Name = LocalizedString.FromResource(() => CraftingNames.PotionOfSoul);
        potionCrafting.Number = 16;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        potionCrafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.Money = 50_000;
        craftingSettings.SuccessPercent = 100;
        craftingSettings.MultipleAllowed = true;

        // Requirements:
        var soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        soul.MinimumAmount = 1;
        soul.Reference = 1;
        soul.SuccessResult = MixResult.Disappear;
        soul.FailResult = MixResult.Disappear;
        soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Soul"));
        craftingSettings.RequiredItems.Add(soul);

        // Result:
        var potion = this.Context.CreateNew<ItemCraftingResultItem>();
        potion.ItemDefinition = this.GameConfiguration.Items.First(i => i.Number == ItemConstants.SiegePotion.Number && i.Group == ItemConstants.SiegePotion.Group);
        potion.Durability = 10;
        potion.RandomMinimumLevel = 1;
        potion.RandomMaximumLevel = 1;
        craftingSettings.ResultItems.Add(potion);

        return potionCrafting;
    }

    private ItemCrafting GemstoneRefinery()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.GemstoneRefinery);
        crafting.Number = 33;
        crafting.SimpleCraftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings.SuccessPercent = 80;

        // Requirements:
        var gemstone = this.Context.CreateNew<ItemCraftingRequiredItem>();
        gemstone.MinimumAmount = 1;
        gemstone.MaximumAmount = 1;
        gemstone.SuccessResult = MixResult.Disappear;
        gemstone.FailResult = MixResult.Disappear;
        gemstone.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Gemstone"));
        crafting.SimpleCraftingSettings.RequiredItems.Add(gemstone);

        // Result:
        var harmony = this.Context.CreateNew<ItemCraftingResultItem>();
        harmony.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Harmony");
        crafting.SimpleCraftingSettings.ResultItems.Add(harmony);

        return crafting;
    }

    private ItemCrafting DinorantCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.Dinorant);
        crafting.Number = 5;
        crafting.ItemCraftingHandlerClassName = typeof(DinorantCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.Money = 500_000;
        craftingSettings.SuccessPercent = 70;

        // Requirements:
        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        chaos.SuccessResult = MixResult.Disappear;
        chaos.FailResult = MixResult.Disappear;
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        craftingSettings.RequiredItems.Add(chaos);

        var horn = this.Context.CreateNew<ItemCraftingRequiredItem>();
        horn.MinimumAmount = 10;
        horn.MaximumAmount = 10;
        horn.SuccessResult = MixResult.Disappear;
        horn.FailResult = MixResult.Disappear;
        horn.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Horn of Uniria"));
        craftingSettings.RequiredItems.Add(horn);

        // Result:
        craftingSettings.ResultItemSkillChance = 100;

        var dinorant = this.Context.CreateNew<ItemCraftingResultItem>();
        dinorant.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Horn of Dinorant");
        craftingSettings.ResultItems.Add(dinorant);

        return crafting;
    }

    private ItemCrafting BloodCastleTicketCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.BloodCastleTicket);
        crafting.Number = 8;
        crafting.ItemCraftingHandlerClassName = typeof(BloodCastleTicketCrafting).FullName!;
        return crafting;
    }

    private ItemCrafting DevilSquareTicketCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.DevilsSquareTicket);
        crafting.Number = 2;
        crafting.ItemCraftingHandlerClassName = typeof(DevilSquareTicketCrafting).FullName!;
        return crafting;
    }

    private ItemCrafting IllusionTempleTicketCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.IllusionTempleTicket);
        crafting.Number = 37;
        crafting.ItemCraftingHandlerClassName = typeof(IllusionTempleTicketCrafting).FullName!;
        return crafting;
    }

    private ItemCrafting DarkHorseCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.DarkHorse);
        crafting.Number = 13;
        crafting.ItemCraftingHandlerClassName = typeof(DarkHorseCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 5_000_000;
        craftingSettings.SuccessPercent = 60;
        crafting.SimpleCraftingSettings = craftingSettings;

        var spirit = this.Context.CreateNew<ItemCraftingRequiredItem>();
        spirit.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Spirit"));
        spirit.MinimumAmount = 1;
        spirit.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(spirit);

        var bless = this.Context.CreateNew<ItemCraftingRequiredItem>();
        bless.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Bless"));
        bless.MinimumAmount = 5;
        bless.MaximumAmount = 5;
        craftingSettings.RequiredItems.Add(bless);

        var soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Soul"));
        soul.MinimumAmount = 5;
        soul.MaximumAmount = 5;
        craftingSettings.RequiredItems.Add(soul);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(chaos);

        var creation = this.Context.CreateNew<ItemCraftingRequiredItem>();
        creation.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Creation"));
        creation.MinimumAmount = 1;
        creation.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(creation);

        // Result:
        craftingSettings.ResultItemSkillChance = 100;

        var darkHorse = this.Context.CreateNew<ItemCraftingResultItem>();
        darkHorse.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Dark Horse");
        darkHorse.Durability = 255;
        darkHorse.RandomMinimumLevel = 1;
        darkHorse.RandomMaximumLevel = 1;
        craftingSettings.ResultItems.Add(darkHorse);

        return crafting;
    }

    private ItemCrafting DarkRavenCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.DarkRaven);
        crafting.Number = 14;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 1_000_000;
        craftingSettings.SuccessPercent = 60;
        crafting.SimpleCraftingSettings = craftingSettings;

        var spirit = this.Context.CreateNew<ItemCraftingRequiredItem>();
        spirit.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Spirit"));
        spirit.MinimumAmount = 1;
        spirit.MaximumAmount = 1;
        spirit.MinimumItemLevel = 1;
        spirit.MaximumItemLevel = 1;
        craftingSettings.RequiredItems.Add(spirit);

        var bless = this.Context.CreateNew<ItemCraftingRequiredItem>();
        bless.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Bless"));
        bless.MinimumAmount = 2;
        bless.MaximumAmount = 2;
        craftingSettings.RequiredItems.Add(bless);

        var soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Soul"));
        soul.MinimumAmount = 2;
        soul.MaximumAmount = 2;
        craftingSettings.RequiredItems.Add(soul);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(chaos);

        var creation = this.Context.CreateNew<ItemCraftingRequiredItem>();
        creation.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Creation"));
        creation.MinimumAmount = 1;
        creation.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(creation);

        // Result:
        var darkRaven = this.Context.CreateNew<ItemCraftingResultItem>();
        darkRaven.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Dark Raven");
        darkRaven.Durability = 255;
        darkRaven.RandomMinimumLevel = 1;
        darkRaven.RandomMaximumLevel = 1;
        craftingSettings.ResultItems.Add(darkRaven);

        return crafting;
    }

    private ItemCrafting SmallShieldPotionCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.SmallShieldPotion);
        crafting.Number = 30;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 100_000;
        craftingSettings.SuccessPercent = 50;
        crafting.SimpleCraftingSettings = craftingSettings;

        var healthPotion = this.Context.CreateNew<ItemCraftingRequiredItem>();
        healthPotion.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Large Healing Potion"));
        healthPotion.MinimumAmount = 3;
        healthPotion.MaximumAmount = 3;
        healthPotion.MaximumItemLevel = 15;
        craftingSettings.RequiredItems.Add(healthPotion);

        // Result:
        var shieldPotion = this.Context.CreateNew<ItemCraftingResultItem>();
        shieldPotion.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Small Shield Potion");
        shieldPotion.Durability = 1;
        craftingSettings.ResultItems.Add(shieldPotion);

        return crafting;
    }

    private ItemCrafting MediumShieldPotionCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.MediumShieldPotion);
        crafting.Number = 31;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 500_000;
        craftingSettings.SuccessPercent = 30;
        crafting.SimpleCraftingSettings = craftingSettings;

        var complexPotion = this.Context.CreateNew<ItemCraftingRequiredItem>();
        complexPotion.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Small Complex Potion"));
        complexPotion.MinimumAmount = 3;
        complexPotion.MaximumAmount = 3;
        complexPotion.MaximumItemLevel = 1;
        craftingSettings.RequiredItems.Add(complexPotion);

        // Result:
        var shieldPotion = this.Context.CreateNew<ItemCraftingResultItem>();
        shieldPotion.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Medium Shield Potion");
        shieldPotion.Durability = 1;
        craftingSettings.ResultItems.Add(shieldPotion);

        return crafting;
    }

    private ItemCrafting LargeShieldPotionCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.LargeShieldPotion);
        crafting.Number = 32;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 1_000_000;
        craftingSettings.SuccessPercent = 30;
        crafting.SimpleCraftingSettings = craftingSettings;

        var complexPotion = this.Context.CreateNew<ItemCraftingRequiredItem>();
        complexPotion.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Medium Complex Potion"));
        complexPotion.MinimumAmount = 3;
        complexPotion.MaximumAmount = 3;
        complexPotion.MaximumItemLevel = 1;
        craftingSettings.RequiredItems.Add(complexPotion);

        // Result:
        var shieldPotion = this.Context.CreateNew<ItemCraftingResultItem>();
        shieldPotion.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Large Shield Potion");
        shieldPotion.Durability = 1;
        craftingSettings.ResultItems.Add(shieldPotion);

        return crafting;
    }

    private ItemCrafting LifeStoneCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.LifeStone);
        crafting.Number = 17;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 5_000_000;
        craftingSettings.SuccessPercent = 100;
        crafting.SimpleCraftingSettings = craftingSettings;

        var guardian = this.Context.CreateNew<ItemCraftingRequiredItem>();
        guardian.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Guardian"));
        guardian.MinimumAmount = 1;
        guardian.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(guardian);

        var bless = this.Context.CreateNew<ItemCraftingRequiredItem>();
        bless.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Bless"));
        bless.MinimumAmount = 5;
        bless.MaximumAmount = 5;
        craftingSettings.RequiredItems.Add(bless);

        var soul = this.Context.CreateNew<ItemCraftingRequiredItem>();
        soul.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Soul"));
        soul.MinimumAmount = 5;
        soul.MaximumAmount = 5;
        craftingSettings.RequiredItems.Add(soul);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(chaos);

        // Result:
        var lifeStone = this.Context.CreateNew<ItemCraftingResultItem>();
        lifeStone.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Life Stone");
        lifeStone.Durability = 1;
        craftingSettings.ResultItems.Add(lifeStone);

        return crafting;
    }

    private ItemCrafting FenrirStage1Crafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.FenrirStage1);
        crafting.Number = 25;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 0;
        craftingSettings.SuccessPercent = 70;
        crafting.SimpleCraftingSettings = craftingSettings;

        var guardian = this.Context.CreateNew<ItemCraftingRequiredItem>();
        guardian.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Bless of Guardian"));
        guardian.MinimumAmount = 20;
        guardian.MaximumAmount = 20;
        craftingSettings.RequiredItems.Add(guardian);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(chaos);

        var splinter = this.Context.CreateNew<ItemCraftingRequiredItem>();
        splinter.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Splinter of Armor"));
        splinter.MinimumAmount = 20;
        splinter.MaximumAmount = 20;
        craftingSettings.RequiredItems.Add(splinter);

        // Result:
        var fragmentOfHorn = this.Context.CreateNew<ItemCraftingResultItem>();
        fragmentOfHorn.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Fragment of Horn");
        fragmentOfHorn.Durability = 1;
        craftingSettings.ResultItems.Add(fragmentOfHorn);

        return crafting;
    }

    private ItemCrafting FenrirStage2Crafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.FenrirStage2);
        crafting.Number = 26;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 0;
        craftingSettings.SuccessPercent = 50;
        crafting.SimpleCraftingSettings = craftingSettings;

        var fragmentOfHorn = this.Context.CreateNew<ItemCraftingRequiredItem>();
        fragmentOfHorn.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Fragment of Horn"));
        fragmentOfHorn.MinimumAmount = 5;
        fragmentOfHorn.MaximumAmount = 5;
        craftingSettings.RequiredItems.Add(fragmentOfHorn);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(chaos);

        var clawOfBeast = this.Context.CreateNew<ItemCraftingRequiredItem>();
        clawOfBeast.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Claw of Beast"));
        clawOfBeast.MinimumAmount = 10;
        clawOfBeast.MaximumAmount = 10;
        craftingSettings.RequiredItems.Add(clawOfBeast);

        // Result:
        var brokenHorn = this.Context.CreateNew<ItemCraftingResultItem>();
        brokenHorn.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Broken Horn");
        brokenHorn.Durability = 1;
        craftingSettings.ResultItems.Add(brokenHorn);

        return crafting;
    }

    private ItemCrafting FenrirStage3Crafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.FenrirStage3);
        crafting.Number = 27;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        craftingSettings.Money = 10_000_000;
        craftingSettings.SuccessPercent = 30;
        crafting.SimpleCraftingSettings = craftingSettings;

        var brokenHorn = this.Context.CreateNew<ItemCraftingRequiredItem>();
        brokenHorn.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Broken Horn"));
        brokenHorn.MinimumAmount = 1;
        brokenHorn.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(brokenHorn);

        var chaos = this.Context.CreateNew<ItemCraftingRequiredItem>();
        chaos.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Chaos"));
        chaos.MinimumAmount = 1;
        chaos.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(chaos);

        var life = this.Context.CreateNew<ItemCraftingRequiredItem>();
        life.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Life"));
        life.MinimumAmount = 3;
        life.MaximumAmount = 3;
        craftingSettings.RequiredItems.Add(life);

        // Result:
        craftingSettings.ResultItemSkillChance = 100;

        var fenrir = this.Context.CreateNew<ItemCraftingResultItem>();
        fenrir.ItemDefinition = this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Horn of Fenrir");
        fenrir.Durability = 255;
        craftingSettings.ResultItems.Add(fenrir);

        return crafting;
    }

    private ItemCrafting FenrirUpgradeCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.FenrirUpgradeStage4);
        crafting.Number = 28;
        crafting.ItemCraftingHandlerClassName = typeof(FenrirUpgradeCrafting).FullName!;
        return crafting;
    }

    private ItemCrafting RefineStoneCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.RefineStone);
        crafting.Number = 34;
        crafting.ItemCraftingHandlerClassName = typeof(RefineStoneCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.SuccessPercent = 100; // It will be handled when creating the stones.

        var randomExcItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomExcItem.MinimumAmount = 0;
        randomExcItem.MaximumAmount = 32;
        randomExcItem.MaximumItemLevel = 15;
        randomExcItem.Reference = GameLogic.PlayerActions.Craftings.RefineStoneCrafting.HigherRefineStoneReference;
        randomExcItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Excellent));
        craftingSettings.RequiredItems.Add(randomExcItem);

        var randomItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomItem.MinimumAmount = 0;
        randomItem.MaximumAmount = 32;
        randomItem.MaximumItemLevel = 15;
        randomItem.Reference = GameLogic.PlayerActions.Craftings.RefineStoneCrafting.LowerRefineStoneReference;
        craftingSettings.RequiredItems.Add(randomItem);

        return crafting;
    }

    private ItemCrafting RestoreItemCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.RestoreItemRemoveJOHOption);
        crafting.Number = 35;
        crafting.ItemCraftingHandlerClassName = typeof(RestoreItemCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.SuccessPercent = 100;

        var randomItem = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomItem.MinimumAmount = 1;
        randomItem.MaximumAmount = 1;
        randomItem.MaximumItemLevel = 15;
        randomItem.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.HarmonyOption));
        randomItem.FailResult = MixResult.StaysAsIs; // It's never failing, but we set it just in case.
        randomItem.SuccessResult = MixResult.StaysAsIs;
        craftingSettings.RequiredItems.Add(randomItem);

        return crafting;
    }

    private ItemCrafting Level380OptionCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.GuardianOptionLevel380);
        crafting.Number = 36;
        crafting.ItemCraftingHandlerClassName = typeof(GuardianOptionCrafting).FullName!;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.Money = 10_000_000;

        var randomItem4To6 = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomItem4To6.MaximumAmount = 1;
        randomItem4To6.MinimumItemLevel = 4;
        randomItem4To6.MaximumItemLevel = 6;
        randomItem4To6.AddPercentage = 50;
        randomItem4To6.FailResult = MixResult.StaysAsIs;
        randomItem4To6.SuccessResult = MixResult.StaysAsIs;
        randomItem4To6.Reference = GuardianOptionCrafting.ItemReference;
        randomItem4To6.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        craftingSettings.RequiredItems.Add(randomItem4To6);

        var randomItem7To9 = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomItem7To9.MaximumAmount = 1;
        randomItem7To9.MinimumItemLevel = 7;
        randomItem7To9.MaximumItemLevel = 9;
        randomItem7To9.AddPercentage = 60;
        randomItem7To9.FailResult = MixResult.StaysAsIs;
        randomItem7To9.SuccessResult = MixResult.StaysAsIs;
        randomItem7To9.Reference = GuardianOptionCrafting.ItemReference;
        randomItem7To9.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        craftingSettings.RequiredItems.Add(randomItem7To9);

        var randomItem10To15 = this.Context.CreateNew<ItemCraftingRequiredItem>();
        randomItem10To15.MaximumAmount = 1;
        randomItem10To15.MinimumItemLevel = 10;
        randomItem10To15.MaximumItemLevel = 15;
        randomItem10To15.AddPercentage = 70;
        randomItem10To15.FailResult = MixResult.StaysAsIs;
        randomItem10To15.SuccessResult = MixResult.StaysAsIs;
        randomItem10To15.Reference = GuardianOptionCrafting.ItemReference;
        randomItem10To15.RequiredItemOptions.Add(this.GameConfiguration.ItemOptionTypes.First(o => o == ItemOptionTypes.Option));
        craftingSettings.RequiredItems.Add(randomItem10To15);

        var harmony = this.Context.CreateNew<ItemCraftingRequiredItem>();
        harmony.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Harmony"));
        harmony.MinimumAmount = 1;
        harmony.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(harmony);

        var guardian = this.Context.CreateNew<ItemCraftingRequiredItem>();
        guardian.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Jewel of Guardian"));
        guardian.MinimumAmount = 1;
        guardian.MaximumAmount = 1;
        craftingSettings.RequiredItems.Add(guardian);

        return crafting;
    }

    private ItemCrafting CherryBlossomEventCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.CherryBlossomEventMix);
        crafting.Number = 41;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.SuccessPercent = 100;

        var branches = this.Context.CreateNew<ItemCraftingRequiredItem>();
        branches.MinimumAmount = 255;
        branches.MaximumAmount = 255;
        branches.PossibleItems.Add(this.GameConfiguration.Items.First(i => i.Name.ValueInNeutralLanguage == "Golden Cherry Blossom Branch"));
        craftingSettings.RequiredItems.Add(branches);

        craftingSettings.ResultItemMaxExcOptionCount = 1;
        craftingSettings.ResultItemExcellentOptionChance = 100;
        craftingSettings.ResultItemSelect = ResultItemSelection.Any;
        for (int group = 7; group < 12; group++)
        {
            for (int number = 0; number < 16; number++)
            {
                if (this.GameConfiguration.Items.FirstOrDefault(item => item.Group == group && item.Number == number) is { } itemDefinition)
                {
                    var randomExcellentItem = this.Context.CreateNew<ItemCraftingResultItem>();
                    randomExcellentItem.ItemDefinition = itemDefinition;
                    craftingSettings.ResultItems.Add(randomExcellentItem);
                }
            }
        }

        return crafting;
    }

    private ItemCrafting SecromiconCrafting()
    {
        var crafting = this.Context.CreateNew<ItemCrafting>();
        crafting.Name = LocalizedString.FromResource(() => CraftingNames.CompleteSecromicon);
        crafting.Number = 46;
        var craftingSettings = this.Context.CreateNew<SimpleCraftingSettings>();
        crafting.SimpleCraftingSettings = craftingSettings;
        craftingSettings.SuccessPercent = 100;
        craftingSettings.Money = 1_000_000;

        for (int i = 0; i < 6; i++)
        {
            var fragment = this.Context.CreateNew<ItemCraftingRequiredItem>();
            fragment.MinimumAmount = 1;
            fragment.MaximumAmount = 1;
            fragment.PossibleItems.Add(this.GameConfiguration.Items.First(item => item.Group == 14 && item.Number == 103 + i));
            craftingSettings.RequiredItems.Add(fragment);
        }

        // Result:
        var completeSecromicon = this.Context.CreateNew<ItemCraftingResultItem>();
        completeSecromicon.ItemDefinition = this.GameConfiguration.Items.First(item => item.Group == 14 && item.Number == 109);
        craftingSettings.ResultItems.Add(completeSecromicon);

        return crafting;
    }
}