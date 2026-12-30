// <copyright file="SkillsInitializer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version095d;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initialization logic for <see cref="Skill"/>s.
/// </summary>
internal class SkillsInitializer : SkillsInitializerBase
{
    /// <summary>
    /// The number of the soldier, which the fairy elf can summon.
    /// </summary>
    internal const short SoldierNumber = 151;

    private static readonly IDictionary<SkillNumber, MagicEffectNumber> EffectsOfSkills = new Dictionary<SkillNumber, MagicEffectNumber>
    {
        { SkillNumber.Defense, MagicEffectNumber.ShieldSkill },
        { SkillNumber.GreaterDefense, MagicEffectNumber.GreaterDefense },
        { SkillNumber.GreaterDamage, MagicEffectNumber.GreaterDamage },
        { SkillNumber.Heal, MagicEffectNumber.Heal },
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

    /// <summary>
    /// Initializes this instance.
    /// </summary>
    public override void Initialize()
    {
        this.CreateSkill(SkillNumber.Poison, LocalizedString.FromResource(() => SkillNames.Poison), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 12, 6, manaConsumption: 42, energyRequirement: 140, elementalModifier: ElementalType.Poison);
        this.CreateSkill(SkillNumber.Meteorite, LocalizedString.FromResource(() => SkillNames.Meteorite), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 21, 6, manaConsumption: 12, energyRequirement: 104, elementalModifier: ElementalType.Earth);
        this.CreateSkill(SkillNumber.Lightning, LocalizedString.FromResource(() => SkillNames.Lightning), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 17, 6, manaConsumption: 15, energyRequirement: 72, elementalModifier: ElementalType.Lightning);
        this.CreateSkill(SkillNumber.FireBall, LocalizedString.FromResource(() => SkillNames.FireBall), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 8, 6, manaConsumption: 3, energyRequirement: 40, elementalModifier: ElementalType.Fire);
        this.CreateSkill(SkillNumber.Flame, LocalizedString.FromResource(() => SkillNames.Flame), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 25, 6, manaConsumption: 50, energyRequirement: 160, elementalModifier: ElementalType.Fire, skillType: SkillType.AreaSkillAutomaticHits);
        this.AddAreaSkillSettings(SkillNumber.Flame, false, default, default, default, true, TimeSpan.Zero, TimeSpan.FromMilliseconds(500), 1, 2, default, default, 0.5f, targetAreaDiameter: 2, useTargetAreaFilter: true);
        this.CreateSkill(SkillNumber.Teleport, LocalizedString.FromResource(() => SkillNames.Teleport), CharacterClasses.DarkWizard, DamageType.Wizardry, distance: 6, manaConsumption: 30, energyRequirement: 88, skillType: SkillType.Other);
        this.CreateSkill(SkillNumber.Ice, LocalizedString.FromResource(() => SkillNames.Ice), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 10, 6, manaConsumption: 38, energyRequirement: 120, elementalModifier: ElementalType.Ice);
        this.CreateSkill(SkillNumber.Twister, LocalizedString.FromResource(() => SkillNames.Twister), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 35, 6, manaConsumption: 60, energyRequirement: 180, elementalModifier: ElementalType.Wind, skillType: SkillType.AreaSkillAutomaticHits);
        this.AddAreaSkillSettings(SkillNumber.Twister, true, 1.5f, 1.5f, 6f, true, TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(1000), 1, 2, default, default, 0.7f);
        this.CreateSkill(SkillNumber.EvilSpirit, LocalizedString.FromResource(() => SkillNames.EvilSpirit), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 45, 6, manaConsumption: 90, energyRequirement: 220, skillType: SkillType.AreaSkillAutomaticHits);
        this.AddAreaSkillSettings(SkillNumber.EvilSpirit, false, default, default, default, true, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(1000), 1, 2, default, default, 0.7f);
        this.CreateSkill(SkillNumber.Hellfire, LocalizedString.FromResource(() => SkillNames.Hellfire), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 120, manaConsumption: 160, energyRequirement: 260, elementalModifier: ElementalType.Fire, skillType: SkillType.AreaSkillAutomaticHits);
        this.CreateSkill(SkillNumber.PowerWave, LocalizedString.FromResource(() => SkillNames.PowerWave), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 14, 6, manaConsumption: 5, energyRequirement: 56);
        this.CreateSkill(SkillNumber.AquaBeam, LocalizedString.FromResource(() => SkillNames.AquaBeam), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 80, 6, manaConsumption: 140, energyRequirement: 345, elementalModifier: ElementalType.Water, skillType: SkillType.AreaSkillAutomaticHits);
        this.AddAreaSkillSettings(SkillNumber.AquaBeam, true, 1.5f, 1.5f, 8f);
        this.CreateSkill(SkillNumber.Cometfall, LocalizedString.FromResource(() => SkillNames.Cometfall), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 70, 3, manaConsumption: 150, energyRequirement: 436, elementalModifier: ElementalType.Lightning);
        this.AddAreaSkillSettings(SkillNumber.Cometfall, false, default, default, default, targetAreaDiameter: 2, useTargetAreaFilter: true);
        this.CreateSkill(SkillNumber.Inferno, LocalizedString.FromResource(() => SkillNames.Inferno), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 100, manaConsumption: 200, energyRequirement: 578, elementalModifier: ElementalType.Fire, skillType: SkillType.AreaSkillAutomaticHits);
        this.CreateSkill(SkillNumber.EnergyBall, LocalizedString.FromResource(() => SkillNames.EnergyBall), CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator, DamageType.Wizardry, 3, 6, manaConsumption: 1);
        this.CreateSkill(SkillNumber.Defense, LocalizedString.FromResource(() => SkillNames.Defense), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, manaConsumption: 30, skillType: SkillType.Buff, skillTarget: SkillTarget.Explicit, implicitTargetRange: 0, targetRestriction: SkillTargetRestriction.Self, castableOnMount: false);
        this.CreateSkill(SkillNumber.FallingSlash, LocalizedString.FromResource(() => SkillNames.FallingSlash), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, DamageType.Physical, distance: 3, manaConsumption: 9, movesToTarget: true, movesTarget: true, castableOnMount: false);
        this.CreateSkill(SkillNumber.Lunge, LocalizedString.FromResource(() => SkillNames.Lunge), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, DamageType.Physical, distance: 2, manaConsumption: 9, movesToTarget: true, movesTarget: true, castableOnMount: false);
        this.CreateSkill(SkillNumber.Uppercut, LocalizedString.FromResource(() => SkillNames.Uppercut), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, DamageType.Physical, distance: 2, manaConsumption: 8, movesToTarget: true, movesTarget: true, castableOnMount: false);
        this.CreateSkill(SkillNumber.Cyclone, LocalizedString.FromResource(() => SkillNames.Cyclone), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, DamageType.Physical, distance: 2, manaConsumption: 9, movesToTarget: true, movesTarget: true, castableOnMount: false);
        this.CreateSkill(SkillNumber.Slash, LocalizedString.FromResource(() => SkillNames.Slash), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, DamageType.Physical, distance: 2, manaConsumption: 10, movesToTarget: true, movesTarget: true, castableOnMount: false);
        this.CreateSkill(SkillNumber.TripleShot, LocalizedString.FromResource(() => SkillNames.TripleShot), CharacterClasses.FairyElf, DamageType.Physical, distance: 6, manaConsumption: 5, skillType: SkillType.AreaSkillAutomaticHits);
        this.AddAreaSkillSettings(SkillNumber.TripleShot, true, 1f, 4.5f, 7f, true, TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(100), maximumHitsPerTarget: 3, maximumHitsPerAttack: 3, projectileCount: 3);
        this.CreateSkill(SkillNumber.Heal, LocalizedString.FromResource(() => SkillNames.Heal), CharacterClasses.FairyElf, distance: 6, manaConsumption: 20, energyRequirement: 52, skillType: SkillType.Regeneration, targetRestriction: SkillTargetRestriction.Player);
        this.CreateSkill(SkillNumber.GreaterDefense, LocalizedString.FromResource(() => SkillNames.GreaterDefense), CharacterClasses.FairyElf, distance: 6, manaConsumption: 30, energyRequirement: 72, skillType: SkillType.Buff, targetRestriction: SkillTargetRestriction.Player);
        this.CreateSkill(SkillNumber.GreaterDamage, LocalizedString.FromResource(() => SkillNames.GreaterDamage), CharacterClasses.FairyElf, distance: 6, manaConsumption: 40, energyRequirement: 92, skillType: SkillType.Buff, targetRestriction: SkillTargetRestriction.Player);
        this.CreateSkill(SkillNumber.SummonGoblin, LocalizedString.FromResource(() => SkillNames.SummonGoblin), CharacterClasses.FairyElf, manaConsumption: 40, energyRequirement: 90, skillType: SkillType.SummonMonster);
        this.CreateSkill(SkillNumber.SummonStoneGolem, LocalizedString.FromResource(() => SkillNames.SummonStoneGolem), CharacterClasses.FairyElf, manaConsumption: 70, energyRequirement: 170, skillType: SkillType.SummonMonster);
        this.CreateSkill(SkillNumber.SummonAssassin, LocalizedString.FromResource(() => SkillNames.SummonAssassin), CharacterClasses.FairyElf, manaConsumption: 110, energyRequirement: 190, skillType: SkillType.SummonMonster);
        this.CreateSkill(SkillNumber.SummonEliteYeti, LocalizedString.FromResource(() => SkillNames.SummonEliteYeti), CharacterClasses.FairyElf, manaConsumption: 160, energyRequirement: 230, skillType: SkillType.SummonMonster);
        this.CreateSkill(SkillNumber.SummonDarkKnight, LocalizedString.FromResource(() => SkillNames.SummonDarkKnight), CharacterClasses.FairyElf, manaConsumption: 200, energyRequirement: 250, skillType: SkillType.SummonMonster);
        this.CreateSkill(SkillNumber.SummonBali, LocalizedString.FromResource(() => SkillNames.SummonBali), CharacterClasses.FairyElf, manaConsumption: 250, energyRequirement: 260, skillType: SkillType.SummonMonster);
        this.CreateSummonSoldierSkill();
        this.CreateSkill(SkillNumber.TwistingSlash, LocalizedString.FromResource(() => SkillNames.TwistingSlash), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, DamageType.Physical, distance: 2, manaConsumption: 10, elementalModifier: ElementalType.Wind, skillType: SkillType.AreaSkillAutomaticHits);
        this.CreateSkill(SkillNumber.Impale, LocalizedString.FromResource(() => SkillNames.Impale), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, DamageType.Physical, 15, 3, manaConsumption: 8, levelRequirement: 28);
        this.CreateSkill(SkillNumber.FireBreath, LocalizedString.FromResource(() => SkillNames.FireBreath), CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator, DamageType.Physical, 30, 3, manaConsumption: 9, levelRequirement: 110);
        this.CreateSkill(SkillNumber.FlameofEvil, LocalizedString.FromResource(() => SkillNames.FlameOfEvilMonster), damage: 120, manaConsumption: 160, levelRequirement: 60, energyRequirement: 100);

        this.InitializeEffects();
        this.AddSkillAttributeRelationships();
        this.MapSkillsToEffects();
        this.CreateSpecialSummonMonsters();
        this.FixMagicEffectNumbers();
    }

    /// <summary>
    /// Adds the Summon Soldier skill and the summoned soldier to a configuration which doesn't have them yet.
    /// </summary>
    internal void AddSummonSoldier()
    {
        if (this.GameConfiguration.Skills.All(s => s.Number != (short)SkillNumber.SummonSoldier))
        {
            this.CreateSummonSoldierSkill();
        }

        if (this.GameConfiguration.Monsters.All(m => m.Number != SoldierNumber))
        {
            this.CreateSoldier();
        }

        SummonedMonsters.Apply(this.GameConfiguration);
    }

    private void FixMagicEffectNumbers()
    {
        foreach (var skill in this.GameConfiguration.Skills.Where(s => s.MagicEffectDef is { }))
        {
            var effect = skill.MagicEffectDef;
            if (effect?.Number >= 0)
            {
                effect.Number = skill.Number;
            }
        }
    }

    private void CreateSpecialSummonMonsters()
    {
        var bali = this.Context.CreateNew<MonsterDefinition>();
        this.GameConfiguration.Monsters.Add(bali);
        bali.Number = 150;
        bali.Designation = LocalizedString.FromResource(() => MonsterNames.Bali);
        bali.MoveRange = 3;
        bali.AttackRange = 1;
        bali.ViewRange = 7;
        bali.MoveDelay = new TimeSpan(400 * TimeSpan.TicksPerMillisecond);
        bali.AttackDelay = new TimeSpan(1600 * TimeSpan.TicksPerMillisecond);
        bali.RespawnDelay = new TimeSpan(100 * TimeSpan.TicksPerSecond);
        bali.Attribute = 2;
        bali.NumberOfMaximumItemDrops = 1;
        var attributes = new Dictionary<AttributeDefinition, float>
        {
            { Stats.Level, 52 },
            { Stats.MaximumHealth, 5000 },
            { Stats.MinimumPhysBaseDmg, 165 },
            { Stats.MaximumPhysBaseDmg, 170 },
            { Stats.DefenseBase, 100 },
            { Stats.AttackRatePvm, 260 },
            { Stats.DefenseRatePvm, 75 },
            { Stats.IceResistance, 6 },
            { Stats.PoisonResistance, 6 },
            { Stats.LightningResistance, 6 },
            { Stats.FireResistance, 6 },
        };

        bali.AddAttributes(attributes, this.Context, this.GameConfiguration);

        this.CreateSoldier();
    }

    private void CreateSummonSoldierSkill()
    {
        this.CreateSkill(SkillNumber.SummonSoldier, LocalizedString.FromResource(() => SkillNames.SummonSoldier), CharacterClasses.FairyElf, manaConsumption: 350, energyRequirement: 280, skillType: SkillType.SummonMonster);
    }

    /// <summary>
    /// Creates the soldier, which the fairy elf summons with the Orb of Summoning +6. It's the same as in season 6.
    /// </summary>
    private void CreateSoldier()
    {
        var monster = this.Context.CreateNew<MonsterDefinition>();
        this.GameConfiguration.Monsters.Add(monster);
        monster.Number = SoldierNumber;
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

    private void InitializeEffects()
    {
        new DefenseEffectInitializer(this.Context, this.GameConfiguration).Initialize();
        new GreaterDamageEffectInitializer(this.Context, this.GameConfiguration).Initialize();
        new GreaterDefenseEffectInitializer(this.Context, this.GameConfiguration).Initialize();
        new HealEffectInitializer(this.Context, this.GameConfiguration).Initialize();
        new AlcoholEffectInitializer(this.Context, this.GameConfiguration).Initialize();
    }

    private void MapSkillsToEffects()
    {
        foreach (var effectOfSkill in EffectsOfSkills)
        {
            var skill = this.GameConfiguration.Skills.First(s => s.Number == (short)effectOfSkill.Key);
            var effect = this.GameConfiguration.MagicEffects.First(e => e.Number == (short)effectOfSkill.Value);
            skill.MagicEffectDef = effect;
        }
    }

    /// <summary>
    /// Adds the skill attribute relationships, e.g. that triple shot uses the extra projectiles pool.
    /// </summary>
    private void AddSkillAttributeRelationships()
    {
        var tripleShot = this.GameConfiguration.Skills.First(s => s.Number == (short)SkillNumber.TripleShot);
        tripleShot.AttributeRelationships.Add(
            CharacterClassHelper.CreateAttributeRelationship(this.Context, this.GameConfiguration, Stats.SkillExtraProjectiles, 1, Stats.ExtraProjectiles));
    }
}