// <copyright file="SkillsInitializer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version097k;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initialization logic for the <see cref="Skill"/>s of version 0.97k.
/// </summary>
/// <remarks>
/// Compared to version 0.95d, it adds the skills of the second classes and of the magic gladiator which the client of 0.97k supports.
/// They have the same values as in season 6. Different to season 6, the dark wizard can already learn the Soul Barrier,
/// like the client of 0.97k shows it.
/// </remarks>
internal class SkillsInitializer : Version095d.SkillsInitializer
{
    private static readonly IDictionary<SkillNumber, MagicEffectNumber> EffectsOfSkills = new Dictionary<SkillNumber, MagicEffectNumber>
    {
        { SkillNumber.SwellLife, MagicEffectNumber.GreaterFortitude },
        { SkillNumber.SoulBarrier, MagicEffectNumber.SoulBarrier },
        { SkillNumber.FireSlash, MagicEffectNumber.DefenseReduction },
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="SkillsInitializer"/> class.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public SkillsInitializer(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        base.Initialize();

        this.CreateSkill(SkillNumber.TeleportAlly, LocalizedString.FromResource(() => SkillNames.TeleportAlly), CharacterClasses.SoulMaster, distance: 6, abilityConsumption: 25, manaConsumption: 90, energyRequirement: 644, skillType: SkillType.Other);
        this.CreateSkill(SkillNumber.SoulBarrier, LocalizedString.FromResource(() => SkillNames.SoulBarrier), CharacterClasses.DarkWizard, distance: 6, abilityConsumption: 22, manaConsumption: 70, energyRequirement: 408, skillType: SkillType.Buff, implicitTargetRange: 0, targetRestriction: SkillTargetRestriction.Party);
        this.CreateSkill(SkillNumber.SummonSoldier, LocalizedString.FromResource(() => SkillNames.SummonSoldier), CharacterClasses.FairyElf, manaConsumption: 350, energyRequirement: 280, skillType: SkillType.SummonMonster);
        this.CreateSkill(SkillNumber.RagefulBlow, LocalizedString.FromResource(() => SkillNames.RagefulBlow), CharacterClasses.BladeKnight, DamageType.Physical, 60, 3, 20, 25, 170, elementalModifier: ElementalType.Earth, skillType: SkillType.AreaSkillAutomaticHits);
        this.CreateSkill(SkillNumber.DeathStab, LocalizedString.FromResource(() => SkillNames.DeathStab), CharacterClasses.BladeKnight, DamageType.Physical, 70, 2, 12, 15, 160, elementalModifier: ElementalType.Wind, skillType: SkillType.DirectHit, skillTarget: SkillTarget.ExplicitWithImplicitInRange, implicitTargetRange: 1);
        this.CreateSkill(SkillNumber.SwellLife, LocalizedString.FromResource(() => SkillNames.SwellLife), CharacterClasses.DarkKnight, abilityConsumption: 24, manaConsumption: 22, levelRequirement: 120, skillType: SkillType.Buff, skillTarget: SkillTarget.ImplicitParty);
        this.CreateSkill(SkillNumber.IceArrow, LocalizedString.FromResource(() => SkillNames.IceArrow), CharacterClasses.MuseElf, DamageType.Physical, 105, 8, 12, 10, elementalModifier: ElementalType.Ice);
        this.CreateSkill(SkillNumber.Penetration, LocalizedString.FromResource(() => SkillNames.Penetration), CharacterClasses.FairyElf, DamageType.Physical, 70, 6, 9, 7, 130, elementalModifier: ElementalType.Wind, skillType: SkillType.AreaSkillAutomaticHits);
        this.AddAreaSkillSettings(SkillNumber.Penetration, true, 1.1f, 1.2f, 8f, useDeferredHits: true, delayPerOneDistance: TimeSpan.FromMilliseconds(50));
        this.CreateSkill(SkillNumber.FireSlash, LocalizedString.FromResource(() => SkillNames.FireSlash), CharacterClasses.MagicGladiator, DamageType.Physical, 80, 2, 20, 15, elementalModifier: ElementalType.Fire, skillType: SkillType.AreaSkillAutomaticHits);
        this.AddAreaSkillSettings(SkillNumber.FireSlash, true, 1.5f, 2, 2);
        this.CreateSkill(SkillNumber.PowerSlash, LocalizedString.FromResource(() => SkillNames.PowerSlash), CharacterClasses.MagicGladiator, DamageType.Physical, distance: 5, manaConsumption: 15, skillType: SkillType.AreaSkillAutomaticHits);
        this.AddAreaSkillSettings(SkillNumber.PowerSlash, true, 1.0f, 6.0f, 6.0f);

        foreach (var skillNumber in new[] { SkillNumber.IceArrow, SkillNumber.Penetration })
        {
            this.AddAttributeRelationship(skillNumber, Stats.SkillFinalMultiplier, 2.0f, Stats.SkillMultiplier);
            this.AddAttributeRelationship(skillNumber, Stats.SkillExtraManaCost, 1, Stats.SkillExtraManaCost);
        }

        new LifeSwellEffectInitializer(this.Context, this.GameConfiguration).Initialize();
        new SoulBarrierEffectInitializer(this.Context, this.GameConfiguration).Initialize();
        new DefenseReductionEffectInitializer(this.Context, this.GameConfiguration).Initialize();
        foreach (var (skillNumber, effectNumber) in EffectsOfSkills)
        {
            var skill = this.GameConfiguration.Skills.First(s => s.Number == (short)skillNumber);
            var effect = this.GameConfiguration.MagicEffects.First(e => e.Number == (short)effectNumber);
            skill.MagicEffectDef = effect;

            // Like for the skills of version 0.95d, the effects are numbered by their skills.
            effect.Number = skill.Number;
        }

        this.CreateSoldier();
    }

    private void AddAttributeRelationship(SkillNumber skillNumber, AttributeDefinition targetAttribute, float multiplier, AttributeDefinition sourceAttribute)
    {
        var skill = this.GameConfiguration.Skills.First(s => s.Number == (short)skillNumber);
        skill.AttributeRelationships.Add(CharacterClassHelper.CreateAttributeRelationship(this.Context, this.GameConfiguration, targetAttribute, multiplier, sourceAttribute));
    }

    /// <summary>
    /// Creates the soldier, which the fairy elf can summon. It's the same as in season 6.
    /// </summary>
    private void CreateSoldier()
    {
        var monster = this.Context.CreateNew<MonsterDefinition>();
        this.GameConfiguration.Monsters.Add(monster);
        monster.Number = 151;
        monster.Designation = LocalizedString.FromResource(() => MonsterNames.Soldier);
        monster.MoveRange = 3;
        monster.AttackRange = 4;
        monster.ViewRange = 7;
        monster.MoveDelay = new TimeSpan(400 * TimeSpan.TicksPerMillisecond);
        monster.AttackDelay = new TimeSpan(1600 * TimeSpan.TicksPerMillisecond);
        monster.RespawnDelay = new TimeSpan(100 * TimeSpan.TicksPerSecond);
        monster.Attribute = 2;
        monster.NumberOfMaximumItemDrops = 1;
        var attributes = new Dictionary<AttributeDefinition, float>
        {
            { Stats.Level, 58 },
            { Stats.MaximumHealth, 4000 },
            { Stats.MinimumPhysBaseDmg, 175 },
            { Stats.MaximumPhysBaseDmg, 180 },
            { Stats.DefenseBase, 110 },
            { Stats.AttackRatePvm, 290 },
            { Stats.DefenseRatePvm, 86 },
            { Stats.IceResistance, 6 },
            { Stats.PoisonResistance, 6 },
            { Stats.LightningResistance, 6 },
            { Stats.FireResistance, 6 },
        };

        monster.AddAttributes(attributes, this.Context, this.GameConfiguration);
        monster.SetGuid(monster.Number);
    }
}
