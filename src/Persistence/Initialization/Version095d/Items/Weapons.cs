// <copyright file="Weapons.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version095d.Items;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Items;

/// <summary>
/// Helper class to create weapon item definitions.
/// </summary>
internal class Weapons : InitializerBase
{
    /// <summary>
    /// The durability increase per level.
    /// </summary>
    protected static readonly int[] DurabilityIncreasePerLevel = { 0, 1, 2, 3, 4, 6, 8, 10, 12, 14, 17, 21 };

    /// <summary>
    /// The weapon damage increase by level.
    /// </summary>
    private static readonly float[] DamageIncreaseByLevel = { 0, 3, 6, 9, 12, 15, 18, 21, 24, 27, 31, 36 };

    private static readonly float[] StaffRiseIncreaseByLevelEven = { 0, 3, 7, 10, 14, 17, 21, 24, 28, 31, 35, 40, 45, 50, 56, 63 }; // Staff with even magic power
    private static readonly float[] StaffRiseIncreaseByLevelOdd = { 0, 4, 7, 11, 14, 18, 21, 25, 28, 32, 36, 40, 45, 51, 57, 63 }; // Staff with odd magic power

    private static readonly float[] AmmunitionDamageIncreaseByLevel = { 0, 0.03f, 0.05f }; // Bolts/Arrows

    private ItemLevelBonusTable? _weaponDamageIncreaseTable;

    private ItemLevelBonusTable? _staffRiseTableEven;
    private ItemLevelBonusTable? _staffRiseTableOdd;

    private ItemLevelBonusTable? _ammunitionDamageIncreaseTable;

    /// <summary>
    /// Initializes a new instance of the <see cref="Weapons" /> class.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configration.</param>
    public Weapons(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <summary>
    /// Gets the luck item option definition.
    /// </summary>
    protected ItemOptionDefinition Luck
    {
        get
        {
            return this.GameConfiguration.ItemOptions.First(iod => iod.PossibleOptions.Any(o => o.OptionType == ItemOptionTypes.Luck));
        }
    }

    /// <summary>
    /// Gets the physical damage option definition.
    /// </summary>
    protected ItemOptionDefinition PhysicalDamageOption
    {
        get
        {
            return this.GameConfiguration.ItemOptions.First(iod => iod.PossibleOptions.Any(o => o.OptionType == ItemOptionTypes.Option && o.PowerUpDefinition?.TargetAttribute == Stats.PhysicalBaseDmg));
        }
    }

    /// <summary>
    /// Gets the wizardry damage option definition.
    /// </summary>
    protected ItemOptionDefinition WizardryDamageOption
    {
        get
        {
            return this.GameConfiguration.ItemOptions.First(iod => iod.PossibleOptions.Any(o => o.OptionType == ItemOptionTypes.Option && o.PowerUpDefinition?.TargetAttribute == Stats.WizardryBaseDmg));
        }
    }

    /// <summary>
    /// Initializes the weapons.
    /// </summary>
    public override void Initialize()
    {
        this._weaponDamageIncreaseTable = this.CreateItemBonusTable(DamageIncreaseByLevel, LocalizedString.FromResource(() => LevelBonusNames.DamageIncreaseWeapons), LocalizedString.FromResource(() => LevelBonusDescriptions.WeaponDamageIncrease));
        this._staffRiseTableEven = this.CreateItemBonusTable(StaffRiseIncreaseByLevelEven, LocalizedString.FromResource(() => LevelBonusNames.StaffRiseEven), LocalizedString.FromResource(() => LevelBonusDescriptions.StaffRiseEven));
        this._staffRiseTableOdd = this.CreateItemBonusTable(StaffRiseIncreaseByLevelOdd, LocalizedString.FromResource(() => LevelBonusNames.StaffRiseOdd), LocalizedString.FromResource(() => LevelBonusDescriptions.StaffRiseOdd));
        this._ammunitionDamageIncreaseTable = this.CreateItemBonusTable(AmmunitionDamageIncreaseByLevel, LocalizedString.FromResource(() => LevelBonusNames.DamageIncreasePercentBoltsArrows), LocalizedString.FromResource(() => LevelBonusDescriptions.AmmunitionDamageIncrease));

        this.CreateWeapon(0, 0, 0, 0, 1, 2, true, LocalizedString.FromResource(() => ItemNames.Kris), 6, 6, 11, 50, 20, 0, 0, 40, 40, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 1, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.ShortSword), 3, 3, 7, 20, 22, 0, 0, 60, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 2, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.Rapier), 9, 9, 15, 40, 23, 0, 0, 50, 40, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 3, 0, 20, 1, 3, true, LocalizedString.FromResource(() => ItemNames.Katache), 16, 16, 26, 35, 27, 0, 0, 80, 40, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 4, 0, 21, 1, 3, true, LocalizedString.FromResource(() => ItemNames.SwordOfAssassin), 12, 12, 18, 30, 24, 0, 0, 60, 40, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 5, 0, 22, 1, 3, true, LocalizedString.FromResource(() => ItemNames.Blade), 36, 36, 47, 30, 39, 0, 0, 80, 50, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 6, 0, 20, 1, 3, true, LocalizedString.FromResource(() => ItemNames.Gladius), 20, 20, 30, 20, 30, 0, 0, 110, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 7, 0, 21, 1, 3, true, LocalizedString.FromResource(() => ItemNames.Falchion), 24, 24, 34, 25, 34, 0, 0, 120, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 8, 0, 21, 1, 3, true, LocalizedString.FromResource(() => ItemNames.SerpentSword), 30, 30, 40, 20, 36, 0, 0, 130, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 9, 0, 20, 2, 3, true, LocalizedString.FromResource(() => ItemNames.SwordOfSalamander), 32, 32, 46, 30, 40, 0, 0, 103, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 10, 0, 22, 2, 4, true, LocalizedString.FromResource(() => ItemNames.LightSaber), 40, 47, 61, 25, 50, 0, 0, 80, 60, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 11, 0, 20, 2, 3, true, LocalizedString.FromResource(() => ItemNames.LegendarySword), 44, 56, 72, 20, 54, 0, 0, 120, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 12, 0, 19, 2, 3, true, LocalizedString.FromResource(() => ItemNames.HeliacalSword), 56, 73, 98, 25, 66, 0, 0, 140, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 13, 0, 22, 1, 3, true, LocalizedString.FromResource(() => ItemNames.DoubleBlade), 48, 48, 56, 30, 43, 0, 0, 70, 70, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 14, 0, 22, 1, 3, true, LocalizedString.FromResource(() => ItemNames.LightingSword), 59, 59, 67, 30, 50, 0, 0, 90, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 15, 0, 23, 2, 3, true, LocalizedString.FromResource(() => ItemNames.GiantSword), 52, 60, 85, 20, 60, 0, 0, 140, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 16, 0, 22, 1, 4, true, LocalizedString.FromResource(() => ItemNames.SwordOfDestruction), 82, 82, 90, 35, 84, 0, 0, 160, 60, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 17, 0, 23, 2, 4, true, LocalizedString.FromResource(() => ItemNames.DarkBreaker), 104, 128, 153, 40, 89, 0, 0, 180, 50, 0, 0, CharacterClasses.None);
        this.CreateWeapon(0, 18, 0, 23, 2, 3, true, LocalizedString.FromResource(() => ItemNames.ThunderBlade), 105, 140, 168, 40, 86, 0, 0, 180, 50, 0, 0, CharacterClasses.MagicGladiator);

        this.CreateWeapon(1, 0, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.SmallAxe), 1, 1, 6, 20, 18, 0, 0, 50, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(1, 1, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.HandAxe), 4, 4, 9, 30, 20, 0, 0, 70, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(1, 2, 0, 19, 1, 3, true, LocalizedString.FromResource(() => ItemNames.DoubleAxe), 14, 14, 24, 20, 26, 0, 0, 90, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(1, 3, 0, 19, 1, 3, true, LocalizedString.FromResource(() => ItemNames.Tomahawk), 18, 18, 28, 30, 28, 0, 0, 100, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(1, 4, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.ElvenAxe), 26, 26, 38, 40, 32, 0, 0, 50, 70, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(1, 5, 0, 19, 2, 3, true, LocalizedString.FromResource(() => ItemNames.BattleAxe), 30, 36, 44, 20, 36, 0, 0, 120, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(1, 6, 0, 19, 2, 3, true, LocalizedString.FromResource(() => ItemNames.NikkeaAxe), 34, 38, 50, 30, 44, 0, 0, 130, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(1, 7, 0, 19, 2, 3, true, LocalizedString.FromResource(() => ItemNames.LarkanAxe), 46, 54, 67, 25, 55, 0, 0, 140, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(1, 8, 0, 19, 2, 3, true, LocalizedString.FromResource(() => ItemNames.CrescentAxe), 54, 69, 89, 30, 65, 0, 0, 100, 40, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);

        this.CreateWeapon(2, 0, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.Mace), 7, 7, 13, 15, 21, 0, 0, 100, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(2, 1, 0, 19, 1, 3, true, LocalizedString.FromResource(() => ItemNames.MorningStar), 13, 13, 22, 15, 25, 0, 0, 100, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(2, 2, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.Flail), 22, 22, 32, 15, 32, 0, 0, 80, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(2, 3, 0, 19, 2, 3, true, LocalizedString.FromResource(() => ItemNames.GreatHammer), 38, 45, 56, 15, 50, 0, 0, 150, 0, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(2, 4, 0, 19, 2, 3, true, LocalizedString.FromResource(() => ItemNames.CrystalMorningStar), 66, 78, 107, 30, 72, 0, 0, 130, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(2, 5, 0, 23, 2, 4, true, LocalizedString.FromResource(() => ItemNames.CrystalSword), 72, 89, 120, 40, 76, 0, 0, 130, 70, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(2, 6, 0, 23, 2, 4, false, LocalizedString.FromResource(() => ItemNames.ChaosDragonAxe), 75, 102, 130, 35, 80, 0, 0, 140, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);

        this.CreateWeapon(3, 0, 0, 22, 2, 4, true, LocalizedString.FromResource(() => ItemNames.LightSpear), 42, 50, 63, 25, 56, 0, 0, 60, 70, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 1, 0, 0, 2, 4, true, LocalizedString.FromResource(() => ItemNames.Spear), 23, 30, 41, 30, 42, 0, 0, 70, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 2, 0, 0, 2, 4, true, LocalizedString.FromResource(() => ItemNames.DragonLance), 15, 21, 33, 30, 34, 0, 0, 70, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 3, 0, 0, 2, 4, true, LocalizedString.FromResource(() => ItemNames.GiantTrident), 29, 35, 43, 25, 44, 0, 0, 90, 30, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 4, 0, 20, 2, 4, true, LocalizedString.FromResource(() => ItemNames.SerpentSpear), 46, 58, 80, 20, 58, 0, 0, 90, 30, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 5, 0, 0, 2, 4, true, LocalizedString.FromResource(() => ItemNames.DoublePoleaxe), 13, 19, 31, 30, 38, 0, 0, 70, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 6, 0, 0, 2, 4, true, LocalizedString.FromResource(() => ItemNames.Halberd), 19, 25, 35, 30, 40, 0, 0, 70, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 7, 0, 22, 2, 4, true, LocalizedString.FromResource(() => ItemNames.Berdysh), 37, 42, 54, 30, 54, 0, 0, 80, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 8, 0, 22, 2, 4, true, LocalizedString.FromResource(() => ItemNames.GreatScythe), 54, 71, 92, 25, 68, 0, 0, 90, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 9, 0, 22, 2, 4, true, LocalizedString.FromResource(() => ItemNames.BillOfBalrog), 63, 76, 102, 25, 74, 0, 0, 80, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);

        this.CreateWeapon(4, 0, 1, 24, 2, 3, true, LocalizedString.FromResource(() => ItemNames.ShortBow), 2, 3, 5, 30, 20, 0, 0, 20, 80, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 1, 1, 24, 2, 3, true, LocalizedString.FromResource(() => ItemNames.Bow), 8, 9, 13, 30, 24, 0, 0, 30, 90, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 2, 1, 24, 2, 3, true, LocalizedString.FromResource(() => ItemNames.ElvenBow), 16, 17, 24, 30, 28, 0, 0, 30, 90, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 3, 1, 24, 2, 3, true, LocalizedString.FromResource(() => ItemNames.BattleBow), 26, 28, 37, 30, 36, 0, 0, 30, 90, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 4, 1, 24, 2, 4, true, LocalizedString.FromResource(() => ItemNames.TigerBow), 40, 42, 52, 30, 43, 0, 0, 30, 100, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 5, 1, 24, 2, 4, true, LocalizedString.FromResource(() => ItemNames.SilverBow), 56, 59, 71, 40, 48, 0, 0, 30, 100, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 6, 1, 24, 2, 4, false, LocalizedString.FromResource(() => ItemNames.ChaosNatureBow), 75, 88, 106, 35, 68, 0, 0, 40, 150, 0, 0, CharacterClasses.FairyElf);
        this.CreateAmmunition(4, 7, 1, 1, 2, false, LocalizedString.FromResource(() => ItemNames.Bolt), 0, 255, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 8, 0, 24, 2, 2, true, LocalizedString.FromResource(() => ItemNames.Crossbow), 4, 5, 8, 40, 22, 0, 0, 20, 90, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 9, 0, 24, 2, 2, true, LocalizedString.FromResource(() => ItemNames.GoldenCrossbow), 12, 13, 19, 40, 26, 0, 0, 30, 90, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 10, 0, 24, 2, 2, true, LocalizedString.FromResource(() => ItemNames.Arquebus), 20, 22, 30, 40, 31, 0, 0, 30, 90, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 11, 0, 24, 2, 3, true, LocalizedString.FromResource(() => ItemNames.LightCrossbow), 32, 35, 44, 40, 40, 0, 0, 30, 90, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 12, 0, 24, 2, 3, true, LocalizedString.FromResource(() => ItemNames.SerpentCrossbow), 48, 50, 61, 40, 45, 0, 0, 30, 100, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 13, 0, 24, 2, 3, true, LocalizedString.FromResource(() => ItemNames.BluewingCrossbow), 68, 68, 82, 40, 56, 0, 0, 40, 110, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 14, 0, 24, 2, 3, true, LocalizedString.FromResource(() => ItemNames.AquagoldCrossbow), 72, 78, 92, 30, 60, 0, 0, 50, 130, 0, 0, CharacterClasses.FairyElf);
        this.CreateAmmunition(4, 15, 0, 1, 2, false, LocalizedString.FromResource(() => ItemNames.Arrows), 0, 255, CharacterClasses.FairyElf);
        this.CreateWeapon(4, 16, 0, 24, 2, 4, true, LocalizedString.FromResource(() => ItemNames.SaintCrossbow), 84, 102, 127, 35, 72, 0, 0, 50, 160, 0, 0, CharacterClasses.FairyElf);

        this.CreateWeapon(5, 0, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.SkullStaff), 6, 3, 4, 20, 20, 6, 0, 40, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
        this.CreateWeapon(5, 1, 0, 0, 2, 3, true, LocalizedString.FromResource(() => ItemNames.AngelicStaff), 18, 10, 12, 25, 38, 20, 0, 50, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
        this.CreateWeapon(5, 2, 0, 0, 2, 3, true, LocalizedString.FromResource(() => ItemNames.SerpentStaff), 30, 17, 18, 25, 50, 34, 0, 50, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
        this.CreateWeapon(5, 3, 0, 0, 2, 4, true, LocalizedString.FromResource(() => ItemNames.ThunderStaff), 42, 23, 25, 25, 60, 46, 0, 40, 10, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
        this.CreateWeapon(5, 4, 0, 0, 2, 4, true, LocalizedString.FromResource(() => ItemNames.GorgonStaff), 52, 29, 32, 25, 65, 58, 0, 50, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
        this.CreateWeapon(5, 5, 0, 0, 1, 4, true, LocalizedString.FromResource(() => ItemNames.LegendaryStaff), 59, 29, 31, 25, 66, 59, 0, 50, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
        this.CreateWeapon(5, 6, 0, 0, 1, 4, true, LocalizedString.FromResource(() => ItemNames.StaffOfResurrection), 70, 35, 39, 25, 70, 70, 0, 60, 10, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
        this.CreateWeapon(5, 7, 0, 0, 2, 4, false, LocalizedString.FromResource(() => ItemNames.ChaosLightningStaff), 75, 47, 48, 30, 70, 94, 0, 60, 10, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
        this.CreateWeapon(5, 8, 0, 0, 2, 4, true, LocalizedString.FromResource(() => ItemNames.StaffOfDestruction), 90, 50, 54, 30, 85, 101, 0, 60, 10, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);

        this.CreateSecondClassWeapons();
    }

    /// <summary>
    /// Adds the weapons of the second character classes to an existing configuration.
    /// </summary>
    /// <returns>The added weapons. If one of them already exists, nothing is added.</returns>
    internal IReadOnlyList<ItemDefinition> AddSecondClassWeapons()
    {
        if (this.GameConfiguration.Items.Any(item => item is { Group: 4, Number: 17 } or { Group: 5, Number: 9 }))
        {
            return [];
        }

        this.UseBonusTablesOfExistingWeapons();
        var existingItems = this.GameConfiguration.Items.ToHashSet();
        this.CreateSecondClassWeapons();
        return this.GameConfiguration.Items.Where(item => !existingItems.Contains(item)).ToList();
    }

    /// <summary>
    /// Creates the ammunition.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="number">The number.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="dropsFromMonsters">if set to <c>true</c>, the item drops from monsters.</param>
    /// <param name="name">The name.</param>
    /// <param name="dropLevel">The drop level.</param>
    /// <param name="durability">The durability.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    protected void CreateAmmunition(byte @group, byte number, byte slot, byte width, byte height, bool dropsFromMonsters, LocalizedString name, byte dropLevel, byte durability, CharacterClasses qualifiedClasses)
    {
        var item = this.Context.CreateNew<ItemDefinition>();
        this.GameConfiguration.Items.Add(item);
        item.Name = name;
        item.Group = group;
        item.Number = number;
        item.Height = height;
        item.Width = width;
        item.IsTwoHanded = width > 1;
        item.DropLevel = dropLevel;
        item.MaximumItemLevel = 0;
        item.DropsFromMonsters = dropsFromMonsters;
        item.SetGuid(item.Group, item.Number);
        if (slot == 0 && qualifiedClasses.HasFlag(CharacterClasses.DarkKnight) && width == 1)
        {
            item.ItemSlot = this.GameConfiguration.ItemSlotTypes.First(t => t.ItemSlots.Contains(0) && t.ItemSlots.Contains(1));
        }
        else
        {
            item.ItemSlot = this.GameConfiguration.ItemSlotTypes.First(t => t.ItemSlots.Contains(slot));
        }

        item.Durability = durability;
        var qualifiedCharacterClasses = this.GameConfiguration.DetermineCharacterClasses(qualifiedClasses);
        qualifiedCharacterClasses.ToList().ForEach(item.QualifiedCharacters.Add);

        var damagePowerUp = this.CreateItemBasePowerUpDefinition(Stats.AmmunitionDamageBonus, 0f, AggregateType.AddRaw);
        damagePowerUp.BonusPerLevelTable = this._ammunitionDamageIncreaseTable;
        item.BasePowerUpAttributes.Add(damagePowerUp);

        item.IsAmmunition = true;
    }

    /// <summary>
    /// Creates the item with the specified parameters.
    /// </summary>
    /// <param name="group">The group number.</param>
    /// <param name="number">The item number inside the group.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="skillNumber">The skill number.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="dropsFromMonsters">if set to <c>true</c>, the item drops from monsters.</param>
    /// <param name="name">The name.</param>
    /// <param name="dropLevel">The drop level.</param>
    /// <param name="minimumDamage">The minimum damage.</param>
    /// <param name="maximumDamage">The maximum damage.</param>
    /// <param name="attackSpeed">The attack speed.</param>
    /// <param name="durability">The durability.</param>
    /// <param name="magicPower">The magic power.</param>
    /// <param name="levelRequirement">The level requirement.</param>
    /// <param name="strengthRequirement">The strength requirement.</param>
    /// <param name="agilityRequirement">The agility requirement.</param>
    /// <param name="energyRequirement">The energy requirement.</param>
    /// <param name="vitalityRequirement">The vitality requirement.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    /// <param name="isAmmunition">If set to <c>true</c>, the item is ammunition for a weapon.</param>
    protected void CreateWeapon(
        byte @group,
        byte number,
        byte slot,
        int skillNumber,
        byte width,
        byte height,
        bool dropsFromMonsters,
        LocalizedString name,
        byte dropLevel,
        int minimumDamage,
        int maximumDamage,
        int attackSpeed,
        byte durability,
        int magicPower,
        int levelRequirement,
        int strengthRequirement,
        int agilityRequirement,
        int energyRequirement,
        int vitalityRequirement,
        CharacterClasses qualifiedClasses,
        bool isAmmunition = false)
    {
        var item = this.Context.CreateNew<ItemDefinition>();
        this.GameConfiguration.Items.Add(item);
        item.Name = name;
        item.Group = group;
        item.Number = number;

        item.Height = height;
        item.Width = width;
        item.IsTwoHanded = width > 1;
        item.DropLevel = dropLevel;
        item.MaximumItemLevel = isAmmunition ? (byte)0 : Constants.MaximumItemLevel;
        item.DropsFromMonsters = dropsFromMonsters;
        item.SetGuid(item.Group, item.Number);
        if (slot == 0 && qualifiedClasses.HasFlag(CharacterClasses.DarkKnight) && width == 1)
        {
            item.ItemSlot = this.GameConfiguration.ItemSlotTypes.First(t => t.ItemSlots.Contains(0) && t.ItemSlots.Contains(1));
        }
        else
        {
            item.ItemSlot = this.GameConfiguration.ItemSlotTypes.First(t => t.ItemSlots.Contains(slot));
        }

        if (skillNumber > 0)
        {
            var itemSkill = this.GameConfiguration.Skills.First(s => s.Number == skillNumber);
            item.Skill = itemSkill;
        }

        item.Durability = durability;
        var qualifiedCharacterClasses = this.GameConfiguration.DetermineCharacterClasses(qualifiedClasses);
        qualifiedCharacterClasses.ToList().ForEach(item.QualifiedCharacters.Add);

        var minDamagePowerUp = this.CreateItemBasePowerUpDefinition(Stats.MinimumPhysBaseDmgByWeapon, minimumDamage, AggregateType.AddRaw);
        minDamagePowerUp.BonusPerLevelTable = this._weaponDamageIncreaseTable;
        item.BasePowerUpAttributes.Add(minDamagePowerUp);

        var maxDamagePowerUp = this.CreateItemBasePowerUpDefinition(Stats.MaximumPhysBaseDmgByWeapon, maximumDamage, AggregateType.AddRaw);
        maxDamagePowerUp.BonusPerLevelTable = this._weaponDamageIncreaseTable;
        item.BasePowerUpAttributes.Add(maxDamagePowerUp);

        var speedPowerUp = this.CreateItemBasePowerUpDefinition(Stats.AttackSpeedByWeapon, attackSpeed, AggregateType.AddRaw);
        item.BasePowerUpAttributes.Add(speedPowerUp);

        this.CreateItemRequirementIfNeeded(item, Stats.Level, levelRequirement);
        this.CreateItemRequirementIfNeeded(item, Stats.TotalStrengthRequirementValue, strengthRequirement);
        this.CreateItemRequirementIfNeeded(item, Stats.TotalAgilityRequirementValue, agilityRequirement);
        this.CreateItemRequirementIfNeeded(item, Stats.TotalEnergyRequirementValue, energyRequirement);
        this.CreateItemRequirementIfNeeded(item, Stats.TotalVitalityRequirementValue, vitalityRequirement);

        item.PossibleItemOptions.Add(this.Luck);

        if (magicPower == 0)
        {
            item.PossibleItemOptions.Add(this.PhysicalDamageOption);
            item.PossibleItemOptions.Add(this.GameConfiguration.ItemOptions.Single(o => o.Name.ValueInNeutralLanguage == ExcellentOptions.PhysicalAttackOptionsName));
        }
        else
        {
            item.PossibleItemOptions.Add(this.WizardryDamageOption);
            item.PossibleItemOptions.Add(this.GameConfiguration.ItemOptions.Single(o => o.Name.ValueInNeutralLanguage == ExcellentOptions.WizardryAttackOptionsName));

            var staffRisePowerUp = this.CreateItemBasePowerUpDefinition(Stats.StaffRise, magicPower / 2.0f, AggregateType.AddRaw);
            staffRisePowerUp.BonusPerLevelTable = magicPower % 2 == 0 ? this._staffRiseTableEven : this._staffRiseTableOdd;
            item.BasePowerUpAttributes.Add(staffRisePowerUp);
        }

        item.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.EquippedWeaponCount, 1, AggregateType.AddRaw));

        if (group == (int)ItemGroups.Scepters && number == 5)
        {
            item.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.CrystalSwordIceChance, 1.0f / 20, AggregateType.AddRaw));
        }

        if (group < (int)ItemGroups.Spears && width == 1)
        {
            item.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.DoubleWieldWeaponCount, 1, AggregateType.AddRaw));
        }

        if (group == (int)ItemGroups.Bows)
        {
            item.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.AmmunitionConsumptionRate, 1, AggregateType.AddRaw));
        }

        if (group < (int)ItemGroups.Bows && width == 2)
        {
            item.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.IsTwoHandedWeaponEquipped, 1, AggregateType.AddRaw));
        }
    }

    /// <summary>
    /// Creates the weapons which only the second character classes can use. The values are the same as in season 6.
    /// </summary>
    private void CreateSecondClassWeapons()
    {
        this.CreateWeapon(4, 17, 1, 24, 2, 4, true, LocalizedString.FromResource(() => ItemNames.CelestialBow), 92, 127, 155, 35, 76, 0, 0, 54, 198, 0, 0, CharacterClasses.MuseElf);
        this.CreateWeapon(5, 9, 0, 0, 1, 4, true, LocalizedString.FromResource(() => ItemNames.DragonSoulStaff), 100, 46, 48, 30, 91, 92, 0, 52, 16, 0, 0, CharacterClasses.SoulMaster);
    }

    /// <summary>
    /// Takes the item level bonus tables of the weapons of an existing configuration.
    /// </summary>
    private void UseBonusTablesOfExistingWeapons()
    {
        var powerUps = this.GameConfiguration.Items.Where(item => item.Group <= 5).SelectMany(item => item.BasePowerUpAttributes).ToList();
        this._weaponDamageIncreaseTable = powerUps.FirstOrDefault(p => p.TargetAttribute == Stats.MinimumPhysBaseDmgByWeapon && p.BonusPerLevelTable is not null)?.BonusPerLevelTable;
        var staffRisePowerUps = powerUps.Where(p => p.TargetAttribute == Stats.StaffRise && p.BonusPerLevelTable is not null).ToList();
        this._staffRiseTableEven = staffRisePowerUps.FirstOrDefault(p => p.BaseValue % 1 == 0)?.BonusPerLevelTable;
        this._staffRiseTableOdd = staffRisePowerUps.FirstOrDefault(p => p.BaseValue % 1 != 0)?.BonusPerLevelTable;
    }
}
