// <copyright file="Pets.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Items;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initializer for pets.
/// </summary>
/// <remarks>Pet system changed in Season 9. Reference: https://muonline.webzen.com/en/gameinfo/guide/detail/76 .</remarks>
public class Pets : InitializerBase
{
    private const int BlackFenrirMovementSpeedCombinationBonusNumber = 101;
    private const int BlackFenrirUnderwaterMovementSpeedCombinationBonusNumber = 102;
    private const int BlueFenrirMovementSpeedCombinationBonusNumber = 103;
    private const int BlueFenrirUnderwaterMovementSpeedCombinationBonusNumber = 104;
    private const int GoldFenrirMovementSpeedCombinationBonusNumber = 105;
    private const int GoldFenrirUnderwaterMovementSpeedCombinationBonusNumber = 106;

    private const string PetExperienceFormula = "level * level * level * 100 * (level + 10)";

    /// <summary>
    /// Initializes a new instance of the <see cref="Pets"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public Pets(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        var angel = this.CreatePet(
            0,
            0,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.GuardianAngel),
            23,
            true,
            true,
            (Stats.DamageReceiveDecrement, 0.8f, AggregateType.Multiplicate),
            (Stats.MaximumHealth, 50f, AggregateType.AddRaw));
        this.AddItemToJewelItemDrop(angel);
        var imp = this.CreatePet(
            1,
            0,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.Imp),
            28,
            true,
            true,
            (Stats.IsImpEquipped, 1.0f, AggregateType.AddRaw),
            (Stats.AttackDamageIncrease, 1.3f, AggregateType.Multiplicate),
            (Stats.HealthLossAfterDealtHit, 3.0f, AggregateType.AddRaw));
        this.AddItemToJewelItemDrop(imp);
        var uniria = this.CreatePet(
            2,
            0,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.HornOfUniria),
            25,
            true,
            true,
            (Stats.IsMountEquipped, 1, AggregateType.AddRaw),
            (Stats.IsUniriaEquipped, 1, AggregateType.AddRaw),
            (Stats.MovementSpeed, MovementSpeedConstants.BasicMountMovementSpeed, AggregateType.Maximum),
            (Stats.MovementSpeedUnderwater, MovementSpeedConstants.BasicMountMovementSpeed, AggregateType.Maximum));
        this.AddItemToJewelItemDrop(uniria);

        var dinorant = this.CreatePet(
            3,
            SkillNumber.FireBreath,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.HornOfDinorant),
            110,
            false,
            true,
            (Stats.IsMountEquipped, 1, AggregateType.AddRaw),
            (Stats.IsDinorantEquipped, 1, AggregateType.AddRaw),
            (Stats.AttackDamageIncreaseWithoutSkill, 1.3f, AggregateType.AddRaw),
            (Stats.CanFly, 1.0f, AggregateType.AddRaw),
            (Stats.MovementSpeed, MovementSpeedConstants.BasicMountMovementSpeed, AggregateType.Maximum),
            (Stats.MovementSpeedUnderwater, MovementSpeedConstants.BasicMountMovementSpeed, AggregateType.Maximum),
            (Stats.DamageReceiveDecrement, 0.9f, AggregateType.Multiplicate),
            (Stats.AttackDamageIncrease, 1.15f, AggregateType.Multiplicate),
            (Stats.HealthLossAfterDealtHit, 1.0f, AggregateType.AddRaw),
            (Stats.HealthLossInflictedOnAttacker, 1.0f, AggregateType.AddRaw));
        this.AddDinorantOptions(dinorant);

        var darkHorse = this.CreatePet(
            4,
            SkillNumber.Earthshake,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.DarkHorse),
            218,
            false,
            false,
            (Stats.IsMountEquipped, 1, AggregateType.AddRaw),
            (Stats.IsHorseEquipped, 1, AggregateType.AddRaw),
            (Stats.CanFly, 1.0f, AggregateType.AddRaw),
            (Stats.MovementSpeed, MovementSpeedConstants.HorseOrFenrirMovementSpeed, AggregateType.Maximum),
            (Stats.MovementSpeedUnderwater, MovementSpeedConstants.HorseOrFenrirMovementSpeed, AggregateType.Maximum),
            (Stats.HealthLossAfterHit, 1.0f, AggregateType.AddRaw));
        this.AddDarkHorseOptions(darkHorse);
        this.GameConfiguration.DetermineCharacterClasses(CharacterClasses.AllLords).ForEach(darkHorse.QualifiedCharacters.Add);
        darkHorse.PetExperienceFormula = PetExperienceFormula;
        darkHorse.MaximumItemLevel = 50;

        var darkRaven = this.CreatePet(5, 0, 1, 1, LocalizedString.FromResource(() => ItemNames.DarkRaven), 0, false, false);
        darkRaven.ItemSlot = this.GameConfiguration.ItemSlotTypes.First(st => st.ItemSlots.Contains(1));
        darkRaven.PetExperienceFormula = PetExperienceFormula;
        darkRaven.MaximumItemLevel = 50;
        this.GameConfiguration.DetermineCharacterClasses(CharacterClasses.AllLords).ForEach(darkRaven.QualifiedCharacters.Add);

        var fenrir = this.CreatePet(
            37,
            SkillNumber.PlasmaStorm,
            2,
            2,
            LocalizedString.FromResource(() => ItemNames.HornOfFenrir),
            300,
            false,
            false,
            (Stats.IsMountEquipped, 1, AggregateType.AddRaw),
            (Stats.CanFly, 1.0f, AggregateType.AddRaw),
            (Stats.MovementSpeed, MovementSpeedConstants.HorseOrFenrirMovementSpeed, AggregateType.Maximum),
            (Stats.MovementSpeedUnderwater, MovementSpeedConstants.HorseOrFenrirMovementSpeed, AggregateType.Maximum));
        this.AddFenrirOptions(fenrir);

        // The Dark Wizard, Dark Knight, Fairy Elf and Summoner can only ride it from their second class on.
        this.GameConfiguration.DetermineCharacterClasses(CharacterClasses.All & ~CharacterClasses.DarkWizard & ~CharacterClasses.DarkKnight & ~CharacterClasses.FairyElf & ~CharacterClasses.Summoner)
            .ForEach(fenrir.QualifiedCharacters.Add);

        this.CreatePet(
            64,
            0,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.Demon),
            1,
            false,
            true,
            (Stats.MinimumPhysBaseDmg, 1.4f, AggregateType.Multiplicate),
            (Stats.MaximumPhysBaseDmg, 1.4f, AggregateType.Multiplicate),
            (Stats.MinimumWizBaseDmg, 1.4f, AggregateType.Multiplicate),
            (Stats.MaximumWizBaseDmg, 1.4f, AggregateType.Multiplicate),
            (Stats.MinimumCurseBaseDmg, 1.4f, AggregateType.Multiplicate),
            (Stats.MaximumCurseBaseDmg, 1.4f, AggregateType.Multiplicate),
            (Stats.AttackSpeedAny, 10f, AggregateType.AddRaw));
        this.CreatePet(
            65,
            0,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.SpiritOfGuardian),
            1,
            false,
            true,
            (Stats.DamageReceiveDecrement, 0.7f, AggregateType.Multiplicate),
            (Stats.MaximumHealth, 50f, AggregateType.AddRaw));
        this.CreatePet(67, 0, 1, 1, LocalizedString.FromResource(() => ItemNames.PetRudolf), 28, false, true);
        this.CreatePet(
            80,
            0,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.PetPanda),
            1,
            false,
            true,
            (Stats.BonusExperienceRate, 0.5f, AggregateType.AddRaw),
            (Stats.DefenseFinal, 50f, AggregateType.AddRaw));
        this.CreatePet(
            106,
            0,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.PetUnicorn),
            28,
            false,
            true,
            (Stats.MoneyAmountRate, 1.5f, AggregateType.Multiplicate),
            (Stats.DefenseFinal, 50f, AggregateType.AddRaw));
        this.CreatePet(
            123,
            0,
            1,
            1,
            LocalizedString.FromResource(() => ItemNames.PetSkeleton),
            1,
            false,
            true,
            (Stats.MinimumPhysBaseDmg, 1.2f, AggregateType.Multiplicate),
            (Stats.MaximumPhysBaseDmg, 1.2f, AggregateType.Multiplicate),
            (Stats.MinimumWizBaseDmg, 1.2f, AggregateType.Multiplicate),
            (Stats.MaximumWizBaseDmg, 1.2f, AggregateType.Multiplicate),
            (Stats.MinimumCurseBaseDmg, 1.2f, AggregateType.Multiplicate),
            (Stats.MaximumCurseBaseDmg, 1.2f, AggregateType.Multiplicate),
            (Stats.AttackSpeedAny, 10f, AggregateType.AddRaw),
            (Stats.BonusExperienceRate, 0.3f, AggregateType.AddRaw),
            (Stats.IsPetSkeletonEquipped, 1, AggregateType.AddRaw));

        // Items which are required for crafting:
        this.CreateSpirit();
        this.SplinterOfArmor();
        this.BlessOfGuardian();
        this.ClawOfBeast();
        this.FragmentOfHorn();
        this.BrokenHorn();
    }

    private void SplinterOfArmor()
    {
        var item = this.Context.CreateNew<ItemDefinition>();
        item.Group = 13;
        item.Number = 32;
        item.Name = LocalizedString.FromResource(() => ItemNames.SplinterOfArmor);
        item.Width = 1;
        item.Height = 1;
        item.Durability = 20;
        item.SetGuid(item.Group, item.Number);
        this.GameConfiguration.Items.Add(item);
    }

    private void BlessOfGuardian()
    {
        var item = this.Context.CreateNew<ItemDefinition>();
        item.Group = 13;
        item.Number = 33;
        item.Name = LocalizedString.FromResource(() => ItemNames.BlessOfGuardian);
        item.Width = 1;
        item.Height = 1;
        item.Durability = 1;
        item.Durability = 20;
        item.SetGuid(item.Group, item.Number);
        this.GameConfiguration.Items.Add(item);
    }

    private void ClawOfBeast()
    {
        var item = this.Context.CreateNew<ItemDefinition>();
        item.Group = 13;
        item.Number = 34;
        item.Name = LocalizedString.FromResource(() => ItemNames.ClawOfBeast);
        item.Width = 1;
        item.Height = 1;
        item.Durability = 10;
        item.SetGuid(item.Group, item.Number);
        this.GameConfiguration.Items.Add(item);
    }

    private void FragmentOfHorn()
    {
        var item = this.Context.CreateNew<ItemDefinition>();
        item.Group = 13;
        item.Number = 35;
        item.Name = LocalizedString.FromResource(() => ItemNames.FragmentOfHorn);
        item.Width = 1;
        item.Height = 1;
        item.Durability = 1;
        item.SetGuid(item.Group, item.Number);
        this.GameConfiguration.Items.Add(item);
    }

    private void BrokenHorn()
    {
        var item = this.Context.CreateNew<ItemDefinition>();
        item.Group = 13;
        item.Number = 36;
        item.Name = LocalizedString.FromResource(() => ItemNames.BrokenHorn);
        item.Width = 2;
        item.Height = 2;
        item.Durability = 1;
        item.SetGuid(item.Group, item.Number);
        this.GameConfiguration.Items.Add(item);
    }

    private void CreateSpirit()
    {
        // A level 0 spirit is for the Dark Horse; Level 1 is for the Dark Raven.
        var spirit = this.Context.CreateNew<ItemDefinition>();
        spirit.Group = 13;
        spirit.Number = 31;
        spirit.Name = LocalizedString.FromResource(() => ItemNames.Spirit);
        spirit.Width = 1;
        spirit.Height = 1;
        spirit.Durability = 1;
        spirit.MaximumItemLevel = 1;
        spirit.SetGuid(spirit.Group, spirit.Number);
        this.GameConfiguration.Items.Add(spirit);

        var horseDrop = this.Context.CreateNew<DropItemGroup>();
        horseDrop.SetGuid((short)NumberConversionExtensions.MakeWord(13, 31), 0, 1);
        horseDrop.ItemLevel = 0;
        horseDrop.Chance = 0.001;
        horseDrop.Description = LocalizedString.FromResource(() => DropGroupDescriptions.DarkHorseSpirit);
        horseDrop.PossibleItems.Add(spirit);
        horseDrop.MinimumMonsterLevel = 102;
        this.GameConfiguration.DropItemGroups.Add(horseDrop);
        BaseMapInitializer.RegisterDefaultDropItemGroup(horseDrop);

        var ravenDrop = this.Context.CreateNew<DropItemGroup>();
        ravenDrop.SetGuid((short)NumberConversionExtensions.MakeWord(13, 31), 1, 1);
        ravenDrop.ItemLevel = 1;
        ravenDrop.Chance = 0.001;
        ravenDrop.Description = LocalizedString.FromResource(() => DropGroupDescriptions.DarkRavenSpirit);
        ravenDrop.PossibleItems.Add(spirit);
        ravenDrop.MinimumMonsterLevel = 96;
        this.GameConfiguration.DropItemGroups.Add(ravenDrop);
        BaseMapInitializer.RegisterDefaultDropItemGroup(ravenDrop);
    }

    private ItemDefinition CreatePet(byte number, SkillNumber skillNumber, byte width, byte height, LocalizedString name, int dropLevelAndLevelRequirement, bool dropsFromMonsters, bool addAllCharacterClasses, params (AttributeDefinition, float, AggregateType)[] basePowerUps)
    {
        var pet = this.Context.CreateNew<ItemDefinition>();
        pet.SetGuid(13, number);
        this.GameConfiguration.Items.Add(pet);
        pet.Group = 13;
        pet.Number = number;
        pet.Width = width;
        pet.Height = height;
        pet.Name = name;
        pet.DropLevel = (byte)Math.Min(255, dropLevelAndLevelRequirement);
        pet.DropsFromMonsters = dropsFromMonsters;
        pet.Durability = 255;
        pet.ItemSlot = this.GameConfiguration.ItemSlotTypes.First(st => st.ItemSlots.Contains(8));
        if (skillNumber > 0)
        {
            pet.Skill = this.GameConfiguration.Skills.First(skill => skill.Number == (short)skillNumber);
        }

        if (addAllCharacterClasses)
        {
            this.GameConfiguration.DetermineCharacterClasses(CharacterClasses.All).ForEach(pet.QualifiedCharacters.Add);
        }

        this.CreateItemRequirementIfNeeded(pet, Stats.Level, dropLevelAndLevelRequirement);

        foreach (var basePowerUp in basePowerUps)
        {
            if (basePowerUp.Item1 != null)
            {
                var powerUpDefinition = this.Context.CreateNew<ItemBasePowerUpDefinition>();
                powerUpDefinition.TargetAttribute = basePowerUp.Item1.GetPersistent(this.GameConfiguration);
                powerUpDefinition.BaseValue = basePowerUp.Item2;
                powerUpDefinition.AggregateType = basePowerUp.Item3;
                pet.BasePowerUpAttributes.Add(powerUpDefinition);
            }
        }

        return pet;
    }

    private void AddDinorantOptions(ItemDefinition dinorant)
    {
        var dinoOptionDefinition = this.Context.CreateNew<ItemOptionDefinition>();
        dinoOptionDefinition.SetGuid(ItemOptionDefinitionNumbers.Dino);
        this.GameConfiguration.ItemOptions.Add(dinoOptionDefinition);

        dinoOptionDefinition.Name = LocalizedString.FromResource(() => ItemOptionNames.DinorantOptions);
        dinoOptionDefinition.AddChance = 0.3f;
        dinoOptionDefinition.AddsRandomly = true;
        dinoOptionDefinition.MaximumOptionsPerItem = 1;     // There is a second rollout for an additional bonus option to the first

        // The numbers are the bits of the option field which the client expects for each option.
        dinoOptionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.Option, 1, Stats.DamageReceiveDecrement, 0.95f, AggregateType.Multiplicate, ItemOptionDefinitionNumbers.Dino));
        dinoOptionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.Option, 2, Stats.MaximumAbility, 50f, AggregateType.AddFinal, ItemOptionDefinitionNumbers.Dino));
        dinoOptionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.Option, 4, Stats.AttackSpeedAny, 5f, AggregateType.AddFinal, ItemOptionDefinitionNumbers.Dino));

        dinorant.PossibleItemOptions.Add(dinoOptionDefinition);
    }

    private void AddDarkHorseOptions(ItemDefinition horse)
    {
        var horseOptionDefinition = this.Context.CreateNew<ItemOptionDefinition>();
        horseOptionDefinition.SetGuid(ItemOptionDefinitionNumbers.Horse);
        this.GameConfiguration.ItemOptions.Add(horseOptionDefinition);

        horseOptionDefinition.Name = LocalizedString.FromResource(() => ItemOptionNames.DarkHorseOptions);

        horseOptionDefinition.PossibleOptions.Add(this.CreateRelatedPetOption(ItemOptionTypes.DarkHorse, 1, Stats.DamageReceiveHorseDecrement, AggregateType.AddRaw, ItemOptionDefinitionNumbers.Horse, -0.15f, (Stats.HorseLevel, -0.005f)));
        horseOptionDefinition.PossibleOptions.Add(this.CreateRelatedPetOption(ItemOptionTypes.DarkHorse, 2, Stats.DefenseBase, AggregateType.AddRaw, ItemOptionDefinitionNumbers.Horse, 5, (Stats.HorseLevel, 2), (Stats.TotalAgility, 1f / 20)));

        horse.PossibleItemOptions.Add(horseOptionDefinition);
    }

    /// <summary>
    /// Adds the fenrir options.
    /// </summary>
    /// <param name="fenrir">The fenrir.</param>
    /// <remarks>
    /// See <see cref="ItemOptionTypes.BlueFenrir" />, <see cref="ItemOptionTypes.BlackFenrir" />, <see cref="ItemOptionTypes.GoldFenrir" />.
    /// </remarks>
    private void AddFenrirOptions(ItemDefinition fenrir)
    {
        var fenrirOptionDefinition = this.Context.CreateNew<ItemOptionDefinition>();
        fenrirOptionDefinition.SetGuid(ItemOptionDefinitionNumbers.Fenrir);
        this.GameConfiguration.ItemOptions.Add(fenrirOptionDefinition);

        fenrirOptionDefinition.Name = LocalizedString.FromResource(() => ItemOptionNames.FenrirOptions);

        fenrirOptionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.BlackFenrir, 1, Stats.AttackDamageIncrease, 1.1f, AggregateType.Multiplicate, ItemOptionDefinitionNumbers.Fenrir));
        fenrirOptionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.BlueFenrir, 2, Stats.DamageReceiveDecrement, 0.90f, AggregateType.Multiplicate, ItemOptionDefinitionNumbers.Fenrir));

        fenrirOptionDefinition.PossibleOptions.Add(this.CreateRelatedPetOption(ItemOptionTypes.GoldFenrir, 4, Stats.MaximumHealth, AggregateType.AddFinal, ItemOptionDefinitionNumbers.Fenrir, 0, (Stats.TotalLevel, 0.5f)));
        fenrirOptionDefinition.PossibleOptions.Add(this.CreateRelatedPetOption(ItemOptionTypes.GoldFenrir, 4, Stats.MaximumMana, AggregateType.AddFinal, ItemOptionDefinitionNumbers.Fenrir, 0, (Stats.TotalLevel, 0.5f)));
        fenrirOptionDefinition.PossibleOptions.Add(this.CreateRelatedPetOption(ItemOptionTypes.GoldFenrir, 4, Stats.PhysicalBaseDmg, AggregateType.AddFinal, ItemOptionDefinitionNumbers.Fenrir, 0, (Stats.TotalLevel, 1f / 12f)));
        fenrirOptionDefinition.PossibleOptions.Add(this.CreateRelatedPetOption(ItemOptionTypes.GoldFenrir, 4, Stats.WizardryBaseDmg, AggregateType.AddRaw, ItemOptionDefinitionNumbers.Fenrir, 0, (Stats.TotalLevel, 1f / 25f)));

        fenrir.PossibleItemOptions.Add(fenrirOptionDefinition);
        this.AddFenrirMovementSpeedCombinationBonuses();
    }

    private void AddFenrirMovementSpeedCombinationBonuses()
    {
        this.AddFenrirMovementSpeedCombinationBonus(ItemOptionTypes.BlackFenrir, BlackFenrirMovementSpeedCombinationBonusNumber, Stats.MovementSpeed);
        this.AddFenrirMovementSpeedCombinationBonus(ItemOptionTypes.BlackFenrir, BlackFenrirUnderwaterMovementSpeedCombinationBonusNumber, Stats.MovementSpeedUnderwater);
        this.AddFenrirMovementSpeedCombinationBonus(ItemOptionTypes.BlueFenrir, BlueFenrirMovementSpeedCombinationBonusNumber, Stats.MovementSpeed);
        this.AddFenrirMovementSpeedCombinationBonus(ItemOptionTypes.BlueFenrir, BlueFenrirUnderwaterMovementSpeedCombinationBonusNumber, Stats.MovementSpeedUnderwater);
        this.AddFenrirMovementSpeedCombinationBonus(ItemOptionTypes.GoldFenrir, GoldFenrirMovementSpeedCombinationBonusNumber, Stats.MovementSpeed);
        this.AddFenrirMovementSpeedCombinationBonus(ItemOptionTypes.GoldFenrir, GoldFenrirUnderwaterMovementSpeedCombinationBonusNumber, Stats.MovementSpeedUnderwater);
    }

    private void AddFenrirMovementSpeedCombinationBonus(ItemOptionType optionType, int number, AttributeDefinition targetAttribute)
    {
        var combinationBonus = this.Context.CreateNew<ItemOptionCombinationBonus>();
        combinationBonus.Number = number;
        combinationBonus.Description = number switch
        {
            BlackFenrirMovementSpeedCombinationBonusNumber => LocalizedString.FromResource(() => ItemOptionDescriptions.BlackFenrirMovementSpeed),
            BlackFenrirUnderwaterMovementSpeedCombinationBonusNumber => LocalizedString.FromResource(() => ItemOptionDescriptions.BlackFenrirUnderwaterMovementSpeed),
            BlueFenrirMovementSpeedCombinationBonusNumber => LocalizedString.FromResource(() => ItemOptionDescriptions.BlueFenrirMovementSpeed),
            BlueFenrirUnderwaterMovementSpeedCombinationBonusNumber => LocalizedString.FromResource(() => ItemOptionDescriptions.BlueFenrirUnderwaterMovementSpeed),
            GoldFenrirMovementSpeedCombinationBonusNumber => LocalizedString.FromResource(() => ItemOptionDescriptions.GoldFenrirMovementSpeed),
            GoldFenrirUnderwaterMovementSpeedCombinationBonusNumber => LocalizedString.FromResource(() => ItemOptionDescriptions.GoldFenrirUnderwaterMovementSpeed),
            _ => new LocalizedString($"{optionType.Name.ValueInNeutralLanguage}: {targetAttribute.Designation}"),
        };
        combinationBonus.AppliesMultipleTimes = false;
        combinationBonus.Requirements.Add(this.CreateFenrirMovementSpeedRequirement(optionType));
        combinationBonus.Bonus = this.CreatePowerUpDefinition(targetAttribute, MovementSpeedConstants.UpgradedFenrirMovementSpeed, AggregateType.Maximum);
        this.GameConfiguration.ItemOptionCombinationBonuses.Add(combinationBonus);
    }

    private CombinationBonusRequirement CreateFenrirMovementSpeedRequirement(ItemOptionType optionType)
    {
        var requirement = this.Context.CreateNew<CombinationBonusRequirement>();
        requirement.OptionType = this.GameConfiguration.ItemOptionTypes.First(t => t == optionType);
        requirement.MinimumCount = 1;
        return requirement;
    }

    private IncreasableItemOption CreateOption(ItemOptionType optionType, int number, AttributeDefinition attributeDefinition, float value, AggregateType aggregateType, short optionNumber)
    {
        var itemOption = this.Context.CreateNew<IncreasableItemOption>();
        itemOption.SetGuid(optionNumber, attributeDefinition.Id.ExtractFirstTwoBytes());
        itemOption.OptionType = this.GameConfiguration.ItemOptionTypes.First(t => t == optionType);
        itemOption.Number = number;
        itemOption.PowerUpDefinition = this.CreatePowerUpDefinition(attributeDefinition, value, aggregateType);
        return itemOption;
    }

    private IncreasableItemOption CreateRelatedPetOption(ItemOptionType optionType, int number, AttributeDefinition targetAttribute, AggregateType aggregateType, short optionNumber, float baseValue = 0, params (AttributeDefinition SourceAttribute, float Multiplier)[] relatedAttributes)
    {
        var itemOption = this.Context.CreateNew<IncreasableItemOption>();
        itemOption.SetGuid(optionNumber, targetAttribute.Id.ExtractFirstTwoBytes());
        itemOption.OptionType = this.GameConfiguration.ItemOptionTypes.First(t => t == optionType);
        itemOption.Number = number;
        itemOption.PowerUpDefinition = this.Context.CreateNew<PowerUpDefinition>();
        itemOption.PowerUpDefinition.TargetAttribute = targetAttribute.GetPersistent(this.GameConfiguration);
        itemOption.PowerUpDefinition.Boost = this.Context.CreateNew<PowerUpDefinitionValue>();
        itemOption.PowerUpDefinition.Boost.ConstantValue.Value = baseValue;
        itemOption.PowerUpDefinition.Boost.ConstantValue.AggregateType = aggregateType;

        for (int i = 0; i < relatedAttributes.Length; i++)
        {
            var attributeRelationship = this.Context.CreateNew<AttributeRelationship>();
            attributeRelationship.SetGuid(optionNumber, targetAttribute.Id.ExtractFirstTwoBytes(), (byte)i);
            attributeRelationship.InputAttribute = relatedAttributes[i].SourceAttribute.GetPersistent(this.GameConfiguration);
            attributeRelationship.InputOperator = InputOperator.Multiply;
            attributeRelationship.InputOperand = relatedAttributes[i].Multiplier;
            itemOption.PowerUpDefinition.Boost.RelatedValues.Add(attributeRelationship);
        }

        return itemOption;
    }
}
