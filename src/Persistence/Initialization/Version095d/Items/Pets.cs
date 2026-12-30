// <copyright file="Pets.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version095d.Items;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initializer for pets.
/// </summary>
public class Pets : InitializerBase
{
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
            LocalizedString.FromResource(() => ItemNames.GuardianAngel),
            23,
            true,
            (Stats.DamageReceiveDecrement, 0.8f, AggregateType.Multiplicate),
            (Stats.MaximumHealth, 50f, AggregateType.AddRaw));
        this.AddItemToJewelItemDrop(angel);
        var imp = this.CreatePet(
            1,
            0,
            LocalizedString.FromResource(() => ItemNames.Imp),
            28,
            true,
            (Stats.IsImpEquipped, 1.0f, AggregateType.AddRaw),
            (Stats.AttackDamageIncrease, 1.3f, AggregateType.Multiplicate),
            (Stats.HealthLossAfterDealtHit, 3.0f, AggregateType.AddRaw));
        this.AddItemToJewelItemDrop(imp);
        var uniria = this.CreatePet(
            2,
            0,
            LocalizedString.FromResource(() => ItemNames.HornOfUniria),
            25,
            true,
            (Stats.IsMountEquipped, 1, AggregateType.AddRaw),
            (Stats.IsUniriaEquipped, 1, AggregateType.AddRaw),
            (Stats.MovementSpeed, MovementSpeedConstants.BasicMountMovementSpeed, AggregateType.Maximum),
            (Stats.MovementSpeedUnderwater, MovementSpeedConstants.BasicMountMovementSpeed, AggregateType.Maximum));
        this.AddItemToJewelItemDrop(uniria);

        var dinorant = this.CreatePet(
            3,
            SkillNumber.FireBreath,
            LocalizedString.FromResource(() => ItemNames.HornOfDinorant),
            110,
            false,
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
    }

    private ItemDefinition CreatePet(byte number, SkillNumber skillNumber, LocalizedString name, int dropLevelAndLevelRequirement, bool dropsFromMonsters, params (AttributeDefinition, float, AggregateType)[] basePowerUps)
    {
        var pet = this.Context.CreateNew<ItemDefinition>();
        this.GameConfiguration.Items.Add(pet);
        pet.Group = 13;
        pet.Number = number;
        pet.Width = 1;
        pet.Height = 1;
        pet.Name = name;
        pet.DropLevel = (byte)System.Math.Min(255, dropLevelAndLevelRequirement);
        pet.DropsFromMonsters = dropsFromMonsters;
        pet.Durability = 255;
        pet.ItemSlot = this.GameConfiguration.ItemSlotTypes.First(st => st.ItemSlots.Contains(8));
        if (skillNumber > 0)
        {
            pet.Skill = this.GameConfiguration.Skills.First(skill => skill.Number == (short)skillNumber);
        }

        this.GameConfiguration.DetermineCharacterClasses(CharacterClasses.FairyElf | CharacterClasses.DarkKnight | CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator)
            .ForEach(pet.QualifiedCharacters.Add);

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

        pet.SetGuid(pet.Group, pet.Number);
        return pet;
    }

    private void AddDinorantOptions(ItemDefinition dinorant)
    {
        var dinoOptionDefinition = this.Context.CreateNew<ItemOptionDefinition>();
        this.GameConfiguration.ItemOptions.Add(dinoOptionDefinition);

        dinoOptionDefinition.Name = LocalizedString.FromResource(() => ItemOptionNames.DinorantOptions);
        dinoOptionDefinition.AddChance = 0.3f;
        dinoOptionDefinition.AddsRandomly = true;
        dinoOptionDefinition.MaximumOptionsPerItem = 1;     // There is a second rollout for an additional bonus option to the first

        // The numbers are the bits of the option field which the client expects for each option.
        dinoOptionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.Option, 1, Stats.DamageReceiveDecrement, 0.95f, AggregateType.Multiplicate));
        dinoOptionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.Option, 2, Stats.MaximumAbility, 50f, AggregateType.AddFinal));
        dinoOptionDefinition.PossibleOptions.Add(this.CreateOption(ItemOptionTypes.Option, 4, Stats.AttackSpeedAny, 5f, AggregateType.AddFinal));

        dinorant.PossibleItemOptions.Add(dinoOptionDefinition);
    }

    private IncreasableItemOption CreateOption(ItemOptionType optionType, int number, AttributeDefinition attributeDefinition, float value, AggregateType aggregateType)
    {
        var itemOption = this.Context.CreateNew<IncreasableItemOption>();
        itemOption.OptionType = this.GameConfiguration.ItemOptionTypes.First(t => t == optionType);
        itemOption.Number = number;
        itemOption.PowerUpDefinition = this.CreatePowerUpDefinition(attributeDefinition, value, aggregateType);
        return itemOption;
    }
}
