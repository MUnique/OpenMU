// <copyright file="ArmorInitializerBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Items;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Items;

/// <summary>
/// Base class for an initializer for armor items.
/// </summary>
public abstract class ArmorInitializerBase : InitializerBase
{
    private static readonly float[] DefenseIncreaseByLevel = { 0, 3, 6, 9, 12, 15, 18, 21, 24, 27, 31, 36, 42, 49, 57, 66 };
    private static readonly float[] ShieldDefenseIncreaseByLevel = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 };
    private ItemLevelBonusTable? _defenseIncreaseTable;
    private ItemLevelBonusTable? _shieldDefenseIncreaseTable;
    private ItemLevelBonusTable? _shieldDefenseRateIncreaseTable;
    private ItemLevelBonusTable? _runningMovementSpeedTable;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArmorInitializerBase"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    protected ArmorInitializerBase(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <summary>
    /// Gets the maximum armor level.
    /// </summary>
    protected abstract byte MaximumArmorLevel { get; }

    /// <inheritdoc />
    public override void Initialize()
    {
        this._defenseIncreaseTable = this.CreateItemBonusTable(DefenseIncreaseByLevel, LocalizedString.FromResource(() => LevelBonusNames.DefenseIncreaseArmors), LocalizedString.FromResource(() => LevelBonusDescriptions.ArmorDefenseIncrease));
        this._shieldDefenseIncreaseTable = this.CreateItemBonusTable(ShieldDefenseIncreaseByLevel, LocalizedString.FromResource(() => LevelBonusNames.DefenseIncreaseShields), LocalizedString.FromResource(() => LevelBonusDescriptions.ShieldDefenseIncrease));
        this._shieldDefenseRateIncreaseTable = this.CreateItemBonusTable(DefenseIncreaseByLevel, LocalizedString.FromResource(() => LevelBonusNames.DefenseRateIncreaseShields), LocalizedString.FromResource(() => LevelBonusDescriptions.ShieldDefenseRateIncrease));
        this._runningMovementSpeedTable = this.CreateRunningMovementSpeedTable();
    }

    /// <summary>
    /// Gets the name of the set bonus of a whole set, taken from the name of its first piece.
    /// </summary>
    /// <param name="items">The pieces of the set.</param>
    /// <param name="level">The item level of the defense bonus, or <c>null</c> for the defense rate bonus.</param>
    /// <returns>The name of the set bonus.</returns>
    internal static LocalizedString GetSetName(IEnumerable<ItemDefinition> items, byte? level)
    {
        var group = items.ToList();
        var prefix = group[0].Name.ValueInNeutralLanguage.Split(' ')[0];
        var neutral = level is { } setLevel
            ? $"{prefix} Defense Bonus (Level {setLevel})"
            : prefix + " Defense Rate Bonus";
        var armorSource = group.FirstOrDefault(item => item.Group == 8)?.Name.SourceKey;
        if (armorSource is not null && armorSource.StartsWith("ItemNames/", StringComparison.Ordinal))
        {
            var suffix = level is { } optionLevel ? $"DefenseBonusLevel{optionLevel}" : "DefenseRateBonus";
            var key = armorSource["ItemNames/".Length..] + suffix;
            if (ArmorSetNames.ResourceManager.GetString(key, System.Globalization.CultureInfo.InvariantCulture) == neutral)
            {
                return ArmorSetNames.ResourceManager.GetLocalizedString(key);
            }
        }

        return neutral;
    }

    /// <summary>
    /// Builds the <see cref="ItemSetGroup"/> for whole sets.
    /// </summary>
    protected void BuildSets()
    {
        var (defenseRateBonusDef, defenseBonus) = this.CreateSetBonusOptions();
        this.BuildSets(this.GameConfiguration.Items.Where(item => item.Group is >= 7 and <= 11), defenseRateBonusDef, defenseBonus);
    }

    /// <summary>
    /// Builds the sets of armor pieces which are added to an existing configuration.
    /// The set bonus options which <see cref="BuildSets()"/> created before are used for them.
    /// </summary>
    /// <param name="addedItems">The added armor pieces.</param>
    protected void BuildSetsOfAddedItems(IEnumerable<ItemDefinition> addedItems)
    {
        ItemOptionDefinition GetOption(short number)
        {
            var id = GuidHelper.CreateGuid<ItemOptionDefinition>(number);
            return this.GameConfiguration.ItemOptions.First(option => option.GetId() == id);
        }

        var defenseRateBonusDef = GetOption(ItemOptionDefinitionNumbers.DefenseRateSetBonusOption);
        var defenseBonus = new Dictionary<int, ItemOptionDefinition>();
        for (byte setLevel = 10; setLevel <= this.MaximumArmorLevel; setLevel++)
        {
            defenseBonus.Add(setLevel, GetOption(setLevel));
        }

        this.BuildSets(addedItems.Where(item => item.Group is >= 7 and <= 11), defenseRateBonusDef, defenseBonus);
    }

    /// <summary>
    /// Takes the item level bonus tables of the armors and shields of an existing configuration,
    /// so that armors can be added to it without creating the tables again.
    /// </summary>
    protected void UseBonusTablesOfExistingItems()
    {
        ItemLevelBonusTable? FindTable(Func<ItemDefinition, bool> itemFilter, AttributeDefinition targetAttribute)
        {
            return this.GameConfiguration.Items.Where(itemFilter)
                .SelectMany(item => item.BasePowerUpAttributes)
                .FirstOrDefault(powerUp => powerUp.TargetAttribute == targetAttribute && powerUp.BonusPerLevelTable is not null)?
                .BonusPerLevelTable;
        }

        this._defenseIncreaseTable = FindTable(item => item.Group is >= 7 and <= 11, Stats.DefenseBase);
        this._shieldDefenseIncreaseTable = FindTable(item => item.Group == 6, Stats.DefenseShield);
        this._shieldDefenseRateIncreaseTable = FindTable(item => item.Group == 6, Stats.DefenseRatePvm);
        this._runningMovementSpeedTable = FindTable(item => item.Group == 11, Stats.MovementSpeed);
    }

    /// <summary>
    /// Creates a shield.
    /// </summary>
    /// <param name="number">The item number.</param>
    /// <param name="slot">The equipment slot.</param>
    /// <param name="skill">The skill number.</param>
    /// <param name="width">The item width.</param>
    /// <param name="height">The item height.</param>
    /// <param name="name">The item name.</param>
    /// <param name="dropLevel">The item drop level.</param>
    /// <param name="defense">The defense value.</param>
    /// <param name="defenseRate">The defense rate value.</param>
    /// <param name="durability">The item durability.</param>
    /// <param name="strengthRequirement">The required strength attribute.</param>
    /// <param name="agilityRequirement">The required agility attribute.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    protected void CreateShield(byte number, byte slot, byte skill, byte width, byte height, LocalizedString name, byte dropLevel, int defense, int defenseRate, byte durability, int strengthRequirement, int agilityRequirement, CharacterClasses qualifiedClasses)
    {
        this.CreateShield(number, slot, skill, width, height, name, dropLevel, defense, defenseRate, durability, 0, strengthRequirement, agilityRequirement, 0, 0, 0, qualifiedClasses);
    }

    /// <summary>
    /// Creates a shield.
    /// </summary>
    /// <param name="number">The item number.</param>
    /// <param name="slot">The equipment slot.</param>
    /// <param name="skill">The skill number.</param>
    /// <param name="width">The item width.</param>
    /// <param name="height">The item height.</param>
    /// <param name="name">The item name.</param>
    /// <param name="dropLevel">The item drop level.</param>
    /// <param name="defense">The defense value.</param>
    /// <param name="defenseRate">The defense rate value.</param>
    /// <param name="durability">The item durability.</param>
    /// <param name="levelRequirement">The required character level.</param>
    /// <param name="strengthRequirement">The required strength attribute.</param>
    /// <param name="agilityRequirement">The required agility attribute.</param>
    /// <param name="energyRequirement">The required energy attribute.</param>
    /// <param name="vitalityRequirement">The required vitality attribute.</param>
    /// <param name="leadershipRequirement">The required leadership attribute.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    protected void CreateShield(byte number, byte slot, byte skill, byte width, byte height, LocalizedString name, byte dropLevel, int defense, int defenseRate, byte durability, int levelRequirement, int strengthRequirement, int agilityRequirement, int energyRequirement, int vitalityRequirement, int leadershipRequirement, CharacterClasses qualifiedClasses)
    {
        var shield = this.CreateArmor(number, slot, width, height, name, dropLevel, 0, durability, levelRequirement, strengthRequirement, agilityRequirement, energyRequirement, vitalityRequirement, leadershipRequirement, qualifiedClasses, true);
        if (skill != 0)
        {
            shield.Skill = this.GameConfiguration.Skills.First(s => s.Number == skill);
        }

        if (defense > 0)
        {
            var powerUp = this.CreateItemBasePowerUpDefinition(Stats.DefenseShield, defense, AggregateType.AddRaw);
            powerUp.BonusPerLevelTable = this._shieldDefenseIncreaseTable;
            shield.BasePowerUpAttributes.Add(powerUp);
        }

        if (defenseRate > 0)
        {
            var powerUp = this.CreateItemBasePowerUpDefinition(Stats.DefenseRatePvm, defenseRate, AggregateType.AddRaw);
            powerUp.BonusPerLevelTable = this._shieldDefenseRateIncreaseTable;
            shield.BasePowerUpAttributes.Add(powerUp);
        }

        var isShieldEquipped = this.Context.CreateNew<ItemBasePowerUpDefinition>();
        isShieldEquipped.TargetAttribute = Stats.IsShieldEquipped.GetPersistent(this.GameConfiguration);
        isShieldEquipped.BaseValue = 1;
        shield.BasePowerUpAttributes.Add(isShieldEquipped);

        shield.PossibleItemOptions.Add(this.GameConfiguration.GetDefenseRateOption());
    }

    /// <summary>
    /// Creates gloves.
    /// </summary>
    /// <param name="number">The item number.</param>
    /// <param name="name">The item name.</param>
    /// <param name="dropLevel">The item drop level.</param>
    /// <param name="defense">The defense value.</param>
    /// <param name="attackSpeed">The attack speed bonus.</param>
    /// <param name="durability">The item durability.</param>
    /// <param name="strengthRequirement">The required strength attribute.</param>
    /// <param name="agilityRequirement">The required agility attribute.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    /// <returns>The created item definition.</returns>
    protected ItemDefinition CreateGloves(byte number, LocalizedString name, byte dropLevel, int defense, int attackSpeed, byte durability, int strengthRequirement, int agilityRequirement, CharacterClasses qualifiedClasses)
    {
        var gloves = this.CreateArmor(number, 5, 2, 2, name, dropLevel, defense, durability, strengthRequirement, agilityRequirement, qualifiedClasses);
        if (attackSpeed > 0)
        {
            gloves.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.AttackSpeedAny, attackSpeed, AggregateType.AddRaw));
        }

        this.AddRunningMovementSpeed(gloves, Stats.MovementSpeedUnderwater);
        return gloves;
    }

    /// <summary>
    /// Creates gloves.
    /// </summary>
    /// <param name="number">The item number.</param>
    /// <param name="name">The item name.</param>
    /// <param name="dropLevel">The item drop level.</param>
    /// <param name="defense">The defense value.</param>
    /// <param name="attackSpeed">The attack speed bonus.</param>
    /// <param name="durability">The item durability.</param>
    /// <param name="levelRequirement">The required character level.</param>
    /// <param name="strengthRequirement">The required strength attribute.</param>
    /// <param name="agilityRequirement">The required agility attribute.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    /// <returns>The created item definition.</returns>
    protected ItemDefinition CreateGloves(byte number, LocalizedString name, byte dropLevel, int defense, int attackSpeed, byte durability, int levelRequirement, int strengthRequirement, int agilityRequirement, CharacterClasses qualifiedClasses)
    {
        var gloves = this.CreateArmor(number, 5, 2, 2, name, dropLevel, defense, durability, levelRequirement, strengthRequirement, agilityRequirement, 0, 0, 0, qualifiedClasses);
        if (attackSpeed > 0)
        {
            gloves.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.AttackSpeedAny, attackSpeed, AggregateType.AddRaw));
        }

        this.AddRunningMovementSpeed(gloves, Stats.MovementSpeedUnderwater);
        return gloves;
    }

    /// <summary>
    /// Creates boots.
    /// </summary>
    /// <param name="number">The item number.</param>
    /// <param name="slot">The equipment slot.</param>
    /// <param name="width">The item width.</param>
    /// <param name="height">The item height.</param>
    /// <param name="name">The item name.</param>
    /// <param name="dropLevel">The item drop level.</param>
    /// <param name="defense">The defense value.</param>
    /// <param name="walkSpeed">The walk speed bonus.</param>
    /// <param name="durability">The item durability.</param>
    /// <param name="strengthRequirement">The required strength attribute.</param>
    /// <param name="agilityRequirement">The required agility attribute.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    /// <returns>The created item definition.</returns>
    protected ItemDefinition CreateBoots(byte number, byte slot, byte width, byte height, LocalizedString name, byte dropLevel, int defense, int walkSpeed, byte durability, int strengthRequirement, int agilityRequirement, CharacterClasses qualifiedClasses)
    {
        var boots = this.CreateArmor(number, 6, 2, 2, name, dropLevel, defense, durability, strengthRequirement, agilityRequirement, qualifiedClasses);
        if (walkSpeed > 0)
        {
            boots.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.WalkSpeed, walkSpeed, AggregateType.AddRaw));
        }

        this.AddRunningMovementSpeed(boots, Stats.MovementSpeed);
        return boots;
    }

    /// <summary>
    /// Creates boots.
    /// </summary>
    /// <param name="number">The item number.</param>
    /// <param name="name">The item name.</param>
    /// <param name="dropLevel">The item drop level.</param>
    /// <param name="defense">The defense value.</param>
    /// <param name="walkSpeed">The walk speed bonus.</param>
    /// <param name="durability">The item durability.</param>
    /// <param name="levelRequirement">The required character level.</param>
    /// <param name="strengthRequirement">The required strength attribute.</param>
    /// <param name="agilityRequirement">The required agility attribute.</param>
    /// <param name="energyRequirement">The required energy attribute.</param>
    /// <param name="vitalityRequirement">The required vitality attribute.</param>
    /// <param name="leadershipRequirement">The required leadership attribute.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    /// <returns>The created item definition.</returns>
    protected ItemDefinition CreateBoots(byte number, LocalizedString name, byte dropLevel, int defense, int walkSpeed, byte durability, int levelRequirement, int strengthRequirement, int agilityRequirement, int energyRequirement, int vitalityRequirement, int leadershipRequirement, CharacterClasses qualifiedClasses)
    {
        var boots = this.CreateArmor(number, 6, 2, 2, name, dropLevel, defense, durability, levelRequirement, strengthRequirement, agilityRequirement, energyRequirement, vitalityRequirement, leadershipRequirement, qualifiedClasses);
        if (walkSpeed > 0)
        {
            boots.BasePowerUpAttributes.Add(this.CreateItemBasePowerUpDefinition(Stats.WalkSpeed, walkSpeed, AggregateType.AddRaw));
        }

        this.AddRunningMovementSpeed(boots, Stats.MovementSpeed);
        return boots;
    }

    /// <summary>
    /// Creates armor.
    /// </summary>
    /// <param name="number">The item number.</param>
    /// <param name="slot">The equipment slot.</param>
    /// <param name="width">The item width.</param>
    /// <param name="height">The item height.</param>
    /// <param name="name">The item name.</param>
    /// <param name="dropLevel">The item drop level.</param>
    /// <param name="defense">The defense value.</param>
    /// <param name="durability">The item durability.</param>
    /// <param name="strengthRequirement">The required strength attribute.</param>
    /// <param name="agilityRequirement">The required agility attribute.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    /// <returns>The created item definition.</returns>
    protected ItemDefinition CreateArmor(byte number, byte slot, byte width, byte height, LocalizedString name, byte dropLevel, int defense, byte durability, int strengthRequirement, int agilityRequirement, CharacterClasses qualifiedClasses)
    {
        // Magic gladiators wear everything but helms of dark wizards / dark knights.
        var classes = qualifiedClasses;
        if ((slot + 5) != (int)ItemGroups.Helm
            && (classes & (CharacterClasses.DarkKnight | CharacterClasses.DarkWizard)) != 0)
        {
            classes |= CharacterClasses.AllMGs;
        }

        return this.CreateArmor(number, slot, width, height, name, dropLevel, defense, durability, 0, strengthRequirement, agilityRequirement, 0, 0, 0, classes);
    }

    /// <summary>
    /// Creates armor.
    /// </summary>
    /// <param name="number">The item number.</param>
    /// <param name="slot">The equipment slot.</param>
    /// <param name="width">The item width.</param>
    /// <param name="height">The item height.</param>
    /// <param name="name">The item name.</param>
    /// <param name="dropLevel">The item drop level.</param>
    /// <param name="defense">The defense value.</param>
    /// <param name="durability">The item durability.</param>
    /// <param name="levelRequirement">The required character level.</param>
    /// <param name="strengthRequirement">The required strength attribute.</param>
    /// <param name="agilityRequirement">The required agility attribute.</param>
    /// <param name="energyRequirement">The required energy attribute.</param>
    /// <param name="vitalityRequirement">The required vitality attribute.</param>
    /// <param name="leadershipRequirement">The required leadership attribute.</param>
    /// <param name="qualifiedClasses">The qualified character classes.</param>
    /// <param name="isShield">If set to <c>true</c> the armor is considered a shield.</param>
    /// <returns>The created item definition.</returns>
    protected ItemDefinition CreateArmor(byte number, byte slot, byte width, byte height, LocalizedString name, byte dropLevel, int defense, byte durability, int levelRequirement, int strengthRequirement, int agilityRequirement, int energyRequirement, int vitalityRequirement, int leadershipRequirement, CharacterClasses qualifiedClasses, bool isShield = false)
    {
        var armor = this.Context.CreateNew<ItemDefinition>();
        this.GameConfiguration.Items.Add(armor);
        armor.Group = (byte)(slot + 5);
        armor.Number = number;
        armor.Width = width;
        armor.Height = height;
        armor.Name = name;
        armor.DropLevel = dropLevel;
        armor.MaximumItemLevel = this.MaximumArmorLevel;
        armor.DropsFromMonsters = true;
        armor.Durability = durability;
        armor.ItemSlot = this.GameConfiguration.ItemSlotTypes.First(st => st.ItemSlots.Contains(slot));
        this.CreateItemRequirementIfNeeded(armor, Stats.Level, levelRequirement);
        this.CreateItemRequirementIfNeeded(armor, Stats.TotalStrengthRequirementValue, strengthRequirement);
        this.CreateItemRequirementIfNeeded(armor, Stats.TotalAgilityRequirementValue, agilityRequirement);
        this.CreateItemRequirementIfNeeded(armor, Stats.TotalEnergyRequirementValue, energyRequirement);
        this.CreateItemRequirementIfNeeded(armor, Stats.TotalVitalityRequirementValue, vitalityRequirement);
        this.CreateItemRequirementIfNeeded(armor, Stats.TotalLeadershipRequirementValue, leadershipRequirement);

        if (defense > 0)
        {
            var powerUp = this.CreateItemBasePowerUpDefinition(Stats.DefenseBase, defense, AggregateType.AddRaw);
            powerUp.BonusPerLevelTable = this._defenseIncreaseTable;
            armor.BasePowerUpAttributes.Add(powerUp);
        }

        var classes = this.GameConfiguration.DetermineCharacterClasses(qualifiedClasses, ignoreMissing: true);
        foreach (var characterClass in classes)
        {
            armor.QualifiedCharacters.Add(characterClass);
        }

        armor.PossibleItemOptions.Add(this.GameConfiguration.GetLuck());

        if (!isShield)
        {
            armor.PossibleItemOptions.Add(this.GameConfiguration.GetDefenseOption());
        }

        if (this.GameConfiguration.ItemOptions.FirstOrDefault(o => o.Name.ValueInNeutralLanguage == ExcellentOptions.DefenseOptionsName) is { } excellentOption)
        {
            armor.PossibleItemOptions.Add(excellentOption);
        }

        if (this.GameConfiguration.ItemOptions.FirstOrDefault(o => o.Name.ValueInNeutralLanguage == HarmonyOptions.DefenseOptionsName) is { } harmonyOptionsName)
        {
            armor.PossibleItemOptions.Add(harmonyOptionsName);
        }

        armor.SetGuid(armor.Group, armor.Number);
        return armor;
    }

    private void AddRunningMovementSpeed(ItemDefinition item, AttributeDefinition targetAttribute)
    {
        var powerUp = this.CreateItemBasePowerUpDefinition(targetAttribute, 0, AggregateType.Maximum);
        powerUp.BonusPerLevelTable = this._runningMovementSpeedTable;
        item.BasePowerUpAttributes.Add(powerUp);
    }

    private ItemLevelBonusTable CreateRunningMovementSpeedTable()
    {
        var table = this.Context.CreateNew<ItemLevelBonusTable>();
        this.GameConfiguration.ItemLevelBonusTables.Add(table);
        table.Name = LocalizedString.FromResource(() => LevelBonusNames.RunningMovementSpeed);
        table.Description = LocalizedString.FromResource(() => LevelBonusDescriptions.RunningMovementSpeed);

        for (int level = MovementSpeedConstants.RunningGearMinimumLevel; level <= this.MaximumArmorLevel; level++)
        {
            var levelBonus = this.Context.CreateNew<LevelBonus>();
            levelBonus.Level = level;
            levelBonus.AdditionalValue = MovementSpeedConstants.RunningGearMovementSpeed;
            table.BonusPerLevel.Add(levelBonus);
        }

        return table;
    }

    private IncreasableItemOption BuildDefenseBonusOption(float bonus, short level)
    {
        var defenseBonus = this.Context.CreateNew<IncreasableItemOption>();
        defenseBonus.SetGuid(ItemOptionDefinitionNumbers.DefenseSetBonusOption, level);
        defenseBonus.PowerUpDefinition = this.Context.CreateNew<PowerUpDefinition>();
        defenseBonus.PowerUpDefinition.Boost = this.Context.CreateNew<PowerUpDefinitionValue>();
        defenseBonus.PowerUpDefinition.Boost.ConstantValue.AggregateType = AggregateType.Multiplicate;
        defenseBonus.PowerUpDefinition.Boost.ConstantValue.Value = bonus;
        defenseBonus.PowerUpDefinition.TargetAttribute = Stats.DefenseBase.GetPersistent(this.GameConfiguration);
        return defenseBonus;
    }

    private (ItemOptionDefinition DefenseRateBonus, Dictionary<int, ItemOptionDefinition> DefenseBonus) CreateSetBonusOptions()
    {
        var defenseRateBonusDef = this.Context.CreateNew<ItemOptionDefinition>();
        defenseRateBonusDef.SetGuid(ItemOptionDefinitionNumbers.DefenseRateSetBonusOption);
        defenseRateBonusDef.Name = LocalizedString.FromResource(() => ItemOptionNames.CompleteSetBonusAnyLevel);
        defenseRateBonusDef.AddChance = 0;
        defenseRateBonusDef.AddsRandomly = false;
        this.GameConfiguration.ItemOptions.Add(defenseRateBonusDef);

        var defenseRateBonus = this.Context.CreateNew<IncreasableItemOption>();
        defenseRateBonus.SetGuid(ItemOptionDefinitionNumbers.DefenseRateSetBonusOption);
        defenseRateBonus.PowerUpDefinition = this.Context.CreateNew<PowerUpDefinition>();
        defenseRateBonus.PowerUpDefinition.Boost = this.Context.CreateNew<PowerUpDefinitionValue>();
        defenseRateBonus.PowerUpDefinition.Boost.ConstantValue.AggregateType = AggregateType.Multiplicate;
        defenseRateBonus.PowerUpDefinition.Boost.ConstantValue.Value = 1.1f;
        defenseRateBonus.PowerUpDefinition.TargetAttribute = Stats.DefenseRatePvm.GetPersistent(this.GameConfiguration);
        defenseRateBonusDef.PossibleOptions.Add(defenseRateBonus);

        var defenseBonus = new Dictionary<int, ItemOptionDefinition>();
        for (byte setLevel = 10; setLevel <= this.MaximumArmorLevel; setLevel++)
        {
            var def = this.Context.CreateNew<ItemOptionDefinition>();
            def.SetGuid(setLevel);
            def.Name = setLevel switch
            {
                10 => LocalizedString.FromResource(() => ItemOptionNames.CompleteSetBonusLevel10),
                11 => LocalizedString.FromResource(() => ItemOptionNames.CompleteSetBonusLevel11),
                12 => LocalizedString.FromResource(() => ItemOptionNames.CompleteSetBonusLevel12),
                13 => LocalizedString.FromResource(() => ItemOptionNames.CompleteSetBonusLevel13),
                14 => LocalizedString.FromResource(() => ItemOptionNames.CompleteSetBonusLevel14),
                15 => LocalizedString.FromResource(() => ItemOptionNames.CompleteSetBonusLevel15),
                _ => new LocalizedString($"Complete Set Bonus (Level {setLevel})"),
            };
            def.PossibleOptions.Add(this.BuildDefenseBonusOption(1 + ((setLevel - 9) * 0.05f), setLevel));
            defenseBonus.Add(setLevel, def);
            this.GameConfiguration.ItemOptions.Add(def);
        }

        return (defenseRateBonusDef, defenseBonus);
    }

    private void BuildSets(IEnumerable<ItemDefinition> armorItems, ItemOptionDefinition defenseRateBonusDef, Dictionary<int, ItemOptionDefinition> defenseBonus)
    {
        foreach (var group in armorItems.GroupBy(item => item.Number))
        {
            var setForDefenseRate = this.Context.CreateNew<ItemSetGroup>();
            this.GameConfiguration.ItemSetGroups.Add(setForDefenseRate);
            setForDefenseRate.Name = GetSetName(group, null);
            setForDefenseRate.MinimumItemCount = group.Count();
            setForDefenseRate.Options = defenseRateBonusDef;
            setForDefenseRate.AlwaysApplies = true;
            foreach (var item in group)
            {
                item.PossibleItemSetGroups.Add(setForDefenseRate);
                var itemOfSet = this.Context.CreateNew<ItemOfItemSet>();
                itemOfSet.SetGuid(item.Group, item.Number, 0xFF);
                itemOfSet.ItemDefinition = item;
                itemOfSet.ItemSetGroup = setForDefenseRate;
                setForDefenseRate.Items.Add(itemOfSet);
            }

            for (byte setLevel = 10; setLevel <= this.MaximumArmorLevel; setLevel++)
            {
                this.CreateSetGroup(setLevel, defenseBonus[setLevel], group.ToList());
            }
        }
    }

    private void CreateSetGroup(byte setLevel, ItemOptionDefinition options, ICollection<ItemDefinition> group)
    {
        var setForDefense = this.Context.CreateNew<ItemSetGroup>();
        this.GameConfiguration.ItemSetGroups.Add(setForDefense);
        setForDefense.Name = GetSetName(group, setLevel);
        setForDefense.MinimumItemCount = group.Count;
        setForDefense.Options = options;
        setForDefense.AlwaysApplies = true;
        setForDefense.SetLevel = setLevel;

        foreach (var item in group)
        {
            var itemOfSet = this.Context.CreateNew<ItemOfItemSet>();
            itemOfSet.SetGuid(item.Group, item.Number, setLevel);
            itemOfSet.ItemDefinition = item;
            itemOfSet.ItemSetGroup = setForDefense;
            setForDefense.Items.Add(itemOfSet);
            item.PossibleItemSetGroups.Add(setForDefense);
        }
    }
}