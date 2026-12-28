// <copyright file="Skill.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Configuration;

using MUnique.OpenMU.Annotations;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// Defines the damage type of a skill.
/// </summary>
public enum DamageType
{
    /// <summary>
    /// No damage type.
    /// </summary>
    None = -1,

    /// <summary>
    /// The physical damage type.
    /// </summary>
    Physical = 0,

    /// <summary>
    /// The wizardry damage type.
    /// </summary>
    Wizardry = 1,

    /// <summary>
    /// The curse damage type.
    /// </summary>
    Curse = 2,

    /// <summary>
    /// The damage of the fenrir pet.
    /// </summary>
    Fenrir = 4,
}

/// <summary>
/// The skill types.
/// </summary>
public enum SkillType
{
    /// <summary>
    /// The skill hits its target directly.
    /// </summary>
    DirectHit = 0,

    /// <summary>
    /// The castle siege special skill.
    /// </summary>
    CastleSiegeSpecial = 1,

    /// <summary>
    /// Same as <see cref="DirectHit"/> but only appliable during castle siege event.
    /// </summary>
    CastleSiegeSkill = 2,

    /// <summary>
    /// Area skill damage, which automatically hit all targets in its target area. No declaration of hits by the client.
    /// </summary>
    AreaSkillAutomaticHits = 3,

    /// <summary>
    /// Area skill damage, but the hits have to be declared by the client.
    /// </summary>
    AreaSkillExplicitHits = 4,

    /// <summary>
    /// Area skill, which only hits the explicit target. No declaration of hits by the client.
    /// </summary>
    AreaSkillExplicitTarget = 5,

    /// <summary>
    /// The buff skill type. Applies magic effects on players.
    /// </summary>
    Buff = 10,

    /// <summary>
    /// The regeneration skill type. Regenerates the target attribute of the defined effect.
    /// </summary>
    Regeneration = 11,

    /// <summary>
    /// The passive boost skill type. Applies boosts to the player who has learned this skill, without the need to be casted.
    /// </summary>
    PassiveBoost = 20,

    /// <summary>
    /// The skill type for monster summoning.
    /// </summary>
    SummonMonster = 30,

    /// <summary>
    /// Other skill type.
    /// </summary>
    Other = 40,
}

/// <summary>
/// Defines how the target(s) of a skill are determined.
/// </summary>
public enum SkillTarget
{
    /// <summary>
    /// The target selection is undefined.
    /// </summary>
    Undefined = 0,

    /// <summary>
    /// The skill target is stated explicitly.
    /// </summary>
    Explicit = 1,

    /// <summary>
    /// The targets are implicitly all party member which are in view range of the attacker.
    /// </summary>
    ImplicitParty = 2,

    /// <summary>
    /// The targets are implicitly all players which are in <see cref="Skill.ImplicitTargetRange"/> of the attacker.
    /// </summary>
    ImplicitPlayersInRange = 3,

    /// <summary>
    /// The targets are implicitly all non-player-characters in <see cref="Skill.ImplicitTargetRange"/> of the attacker.
    /// </summary>
    ImplicitNpcsInRange = 4,

    /// <summary>
    /// The targets are implicitly all objects in <see cref="Skill.ImplicitTargetRange"/> of the attacker.
    /// </summary>
    ImplicitAllInRange = 5,

    /// <summary>
    /// The primary target is stated explicitly, additional targets are all objects in the <see cref="Skill.ImplicitTargetRange"/> of the primary target.
    /// </summary>
    ExplicitWithImplicitInRange = 6,

    /// <summary>
    /// The skill target is only the own player implicitly.
    /// </summary>
    ImplicitPlayer = 7,
}

/// <summary>
/// Defines how a skill is restricted to specific targets.
/// </summary>
public enum SkillTargetRestriction
{
    /// <summary>
    /// Undefined restriction. Skill can be applied to all possible entities (players, NPCs, etc.).
    /// </summary>
    Undefined = 0,

    /// <summary>
    /// The skill can only be applied to the executor.
    /// </summary>
    Self = 1,

    /// <summary>
    /// The skill can only be applied to the executor or its party members.
    /// </summary>
    Party = 2,

    /// <summary>
    /// The skill can only be applied to players (and summoned monsters of a player).
    /// </summary>
    Player = 3,
}

/// <summary>
/// Defines a skill.
/// </summary>
[Cloneable]
public partial class Skill
{
    /// <summary>
    /// Gets or sets the skill number.
    /// </summary>
    /// <remarks>
    /// The client is referencing skills by this number.
    /// </remarks>
    [Display(AutoGenerateField = true)]
    public short Number { get; set; }

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public LocalizedString Name { get; set; }

    /// <summary>
    /// Gets or sets the attack damage. Only relevant for attack skills.
    /// </summary>
    public int AttackDamage { get; set; }

    /// <summary>
    /// Gets or sets the requirements to execute the skill.
    /// </summary>
    [MemberOfAggregate]
    public virtual ICollection<AttributeRequirement> Requirements { get; protected set; } = null!;

    /// <summary>
    /// Gets or sets the attributes which values will be consumed by executing this skill.
    /// </summary>
    [MemberOfAggregate]
    public virtual ICollection<AttributeRequirement> ConsumeRequirements { get; protected set; } = null!;

    /// <summary>
    /// Gets or sets the attribute relationships which are applied during damage calculations.
    /// </summary>
    /// <remarks>
    /// For example, horse skill:
    ///  * new AttributeRelationship(Stats.SkillBaseDamageBonus, 1.0f / 10, Stats.TotalStrength)
    ///  * new AttributeRelationship(Stats.SkillBaseDamageBonus, 1.0f / 5, Stats.TotalLeadership)
    ///  * new AttributeRelationship(Stats.SkillBaseDamageBonus, 10, Stats.HorseLevel).
    /// </remarks>
    [MemberOfAggregate]
    public virtual ICollection<AttributeRelationship> AttributeRelationships { get; protected set; } = null!;

    /// <summary>
    /// Gets or sets the maximum range between executor of the skill and the target object.
    /// </summary>
    public short Range { get; set; }

    /// <summary>
    /// Gets or sets the type of the damage.
    /// </summary>
    public DamageType DamageType { get; set; }

    /// <summary>
    /// Gets or sets the type of the skill.
    /// </summary>
    public SkillType SkillType { get; set; }

    /// <summary>
    /// Gets or sets the <see cref="SkillTarget"/> which defines how the target(s) of a skill are determined.
    /// </summary>
    public SkillTarget Target { get; set; }

    /// <summary>
    /// Gets or sets the range for automatic targeting of additional target.
    /// Has only effect if greater than <c>0</c>.
    /// </summary>
    /// <remarks>
    /// Possible use cases: Additional hits for the "Fireburst" or "Deathstab" skills. They use direct targeting, but also hit nearby enemies.
    /// </remarks>
    public short ImplicitTargetRange { get; set; }

    /// <summary>
    /// Gets or sets the target restriction.
    /// </summary>
    public SkillTargetRestriction TargetRestriction { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the skill moves the attacker to the target.
    /// Depending on <see cref="MovesTarget"/>, it either moves the attacker to the target's tile or to an adjacent tile based on <see cref="Direction"/>.
    /// </summary>
    /// <remarks>
    /// Used by dark knight weapon skills, e.g. Slash, and Crescent Moon Slash (CS). Used by magic gladiator skill Spiral Slash (CS).
    /// Used by rage fighter skills Killing Blow, Beast Uppercut, Chain Drive, Dragon Slasher, and Charge (CS).
    /// </remarks>
    public bool MovesToTarget { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the skill moves the target.
    /// </summary>
    /// <remarks>
    /// Used by dark knight weapon skills, e.g. Slash. Used by rage fighter skills Killing Blow, Beast Uppercut, Chain Drive and Phoenix Shot.
    /// The target gets pushed around randomly. This is not a use case for the lightning skill, since resistances play a role there.
    /// </remarks>
    public bool MovesTarget { get; set; }

    /// <summary>
    /// Gets or sets the elemental modifier target attribute.
    /// If this is set, hitting the target (successfully or not) may apply additional effects.
    /// A value of <c>255</c> means, the target is immune to effects of this element.
    /// </summary>
    public virtual AttributeDefinition? ElementalModifierTarget { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the elemental modifier resistance should be ignored, which means the skill uses a specific logic.
    /// </summary>
    /// <remarks>
    /// Not all skills have magic effects corresponding to their element,
    /// e.g. Pollution (book of lagle, lightning) has a 100% chance iceing effect.
    /// Other skills have magic effects which may or may not be related to their element, but which apply regardless of resistance,
    /// e.g. Explosion (book of samut, fire) and Requiem (book of neil, wind) have 100% bleeding effects.
    /// </remarks>
    public bool SkipElementalModifier { get; set; }

    /// <summary>
    /// Gets or sets the magic effect definition. It will be applied for buff skills.
    /// </summary>
    public virtual MagicEffectDefinition? MagicEffectDef { get; set; }

    /// <summary>
    /// Gets or sets the monster which is summoned by this skill. Only relevant for skills of the type <see cref="Configuration.SkillType.SummonMonster"/>.
    /// </summary>
    public virtual MonsterDefinition? SummonedMonster { get; set; }

    /// <summary>
    /// Gets or sets the character classes which are qualified to learn and use this skill.
    /// </summary>
    public virtual ICollection<CharacterClass> QualifiedCharacters { get; protected set; } = null!;

    /// <summary>
    /// Gets or sets the master skill definition. Only relevant for master skills.
    /// </summary>
    [MemberOfAggregate]
    public virtual MasterSkillDefinition? MasterDefinition { get; set; }

    /// <summary>
    /// Gets or sets the area skill settings.
    /// </summary>
    [MemberOfAggregate]
    public virtual AreaSkillSettings? AreaSkillSettings { get; set; }

    /// <summary>
    /// Gets or sets the settings of the explosion around a hit target.
    /// </summary>
    [MemberOfAggregate]
    public virtual SkillExplosionSettings? ExplosionSettings { get; set; }

    /// <summary>
    /// Gets or sets the settings of a rage attack.
    /// </summary>
    [MemberOfAggregate]
    public virtual RageSkillSettings? RageSettings { get; set; }

    /// <summary>
    /// Gets or sets the number of hits per attack.
    /// </summary>
    public short NumberOfHitsPerAttack { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the skill can be cast while equipping a mount.
    /// </summary>
    public bool IsCastableOnMount { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether this skill is active in the game.
    /// </summary>
    /// <remarks>
    /// Inactive skills stay in the configuration, but can't be learned or used, and characters which learned them keep them for when they are active again.
    /// This allows to restrict the game to the features of a certain game version, e.g. a season,
    /// without having to delete them.
    /// </remarks>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Gets or sets the version of the original game which introduced this skill.
    /// </summary>
    /// <remarks>
    /// It's informational and allows to activate or deactivate the content of certain game versions
    /// in batches (see <see cref="IsActive"/>).
    /// </remarks>
    public GameVersion IntroducedIn { get; set; }

    /// <inheritdoc />
    public override string? ToString()
    {
        return this.Name.ToString();
    }
}