// <copyright file="KanturuEvent.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initialization for the Kanturu event map.
/// </summary>
internal class KanturuEvent : BaseMapInitializer
{
    /// <summary>
    /// The Number of the Map.
    /// </summary>
    internal const byte Number = 39;

    /// <summary>
    /// The monster number of Maya's body.
    /// </summary>
    protected const short MayaBodyNumber = 364;

    private const short MayaLeftHandNumber = 362;

    private const short MayaRightHandNumber = 363;

    private const short NightmareNumber = 361;

    private const short BladeHunterNumber = 354;

    private const short DreadfearNumber = 360;

    private const short TwinTaleNumber = 359;

    private const short GenociderNumber = 357;

    private const short PersonaNumber = 358;

    private const short ElpisNpcNumber = 368;

    private const short LaserTrapNumber = 106;

    /// <summary>
    /// Initializes a new instance of the <see cref="KanturuEvent"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public KanturuEvent(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <summary>
    /// Gets the numbers of the monsters of the event which drop no zen: Maya, her hands and Nightmare
    /// are rewarded by their item drops only.
    /// </summary>
    internal static IReadOnlyCollection<short> MonsterNumbersWithoutZen { get; } = [MayaBodyNumber, MayaLeftHandNumber, MayaRightHandNumber, NightmareNumber];

    /// <summary>
    /// Gets the name of the map.
    /// </summary>
    internal static LocalizedString Name => LocalizedString.FromResource(() => MapNames.KanturuEvent);

    /// <summary>
    /// Gets the spawn areas of the event waves, which are started by the
    /// <c>KanturuContext</c> in the order of their wave number.
    /// </summary>
    /// <remarks>
    /// It's shared with <c>AddKanturuDataUpdatePlugIn</c>, which adds these spawns to
    /// databases which were created before the event existed, including the
    /// Nightmare summon waves 9-11.
    /// Boss positions: Maya Left (202, 83), Maya Right (189, 82), Nightmare (78, 143).
    /// Maya room (bounded by laser traps): X:174-217, Y:54-83. Nightmare zone: X:75-88, Y:97-143.
    /// </remarks>
    protected static IEnumerable<(short Number, short MonsterNumber, byte X1, byte X2, byte Y1, byte Y2, short Quantity, byte WaveNumber)> EventWaveSpawns { get; } =
    [

        // Wave 0: Maya body rises when the battle starts (fixed position below the fight room).
        (299, MayaBodyNumber, 188, 188, 110, 110, 1, 0),

        // Wave 1: Phase 1 — 30 Blade Hunter + 10 Dreadfear (Maya room).
        (200, BladeHunterNumber, 175, 215, 58, 86, 30, 1),
        (201, DreadfearNumber, 175, 215, 58, 86, 10, 1),

        // Wave 2: Phase 1 boss — Maya's left hand.
        (210, MayaLeftHandNumber, 202, 202, 83, 83, 1, 2),

        // Wave 3: Phase 2 — 30 Blade Hunter + 10 Dreadfear (Maya room).
        (220, BladeHunterNumber, 175, 215, 58, 86, 30, 3),
        (221, DreadfearNumber, 175, 215, 58, 86, 10, 3),

        // Wave 4: Phase 2 boss — Maya's right hand.
        (230, MayaRightHandNumber, 189, 189, 82, 82, 1, 4),

        // Wave 5: Phase 3 — 10 Dreadfear + 10 Twin Tale (Maya room).
        (240, DreadfearNumber, 175, 215, 58, 86, 10, 5),
        (241, TwinTaleNumber, 175, 215, 58, 86, 10, 5),

        // Wave 6: Phase 3 bosses — both of Maya's hands.
        (250, MayaLeftHandNumber, 202, 202, 83, 83, 1, 6),
        (251, MayaRightHandNumber, 189, 189, 82, 82, 1, 6),

        // Wave 7: Nightmare preparation — 15 Genocider + 15 Dreadfear + 15 Persona (Nightmare zone).
        (260, GenociderNumber, 75, 88, 97, 137, 15, 7),
        (261, DreadfearNumber, 75, 88, 97, 137, 15, 7),
        (262, PersonaNumber, 75, 88, 97, 137, 15, 7),

        // Wave 8: Nightmare.
        (270, NightmareNumber, 78, 78, 143, 143, 1, 8),

        // Waves 9-11: Nightmare summons — 7 Dread Fear around each teleport target
        // of the health phases ((79, 100), (78, 124), (78, 141)).
        (280, DreadfearNumber, 77, 81, 98, 102, 7, 9),
        (281, DreadfearNumber, 76, 80, 122, 126, 7, 10),
        (282, DreadfearNumber, 76, 80, 139, 143, 7, 11),
    ];

    /// <inheritdoc/>
    protected override byte MapNumber => Number;

    /// <inheritdoc/>
    protected override LocalizedString MapName => Name;

    /// <summary>
    /// Gets the safezone map number. Players who die inside the Kanturu Event map
    /// respawn at Kanturu Relics (map 38).
    /// </summary>
    protected override byte SafezoneMapNumber => KanturuRelics.Number;

    /// <inheritdoc/>
    protected override void CreateMapAttributeRequirements()
    {
        this.CreateRequirement(Stats.MoonstonePendantEquipped, 1);
    }

    /// <inheritdoc/>
    protected override IEnumerable<MonsterSpawnArea> CreateNpcSpawns()
    {
        yield return this.CreateMonsterSpawn(1, this.NpcDictionary[ElpisNpcNumber], 77, 177, Direction.South); // Elpis NPC
    }

    /// <inheritdoc/>
    protected override IEnumerable<MonsterSpawnArea> CreateMonsterSpawns()
    {
        // Laser traps (auto-spawn on map load)
        var laserTrap = this.NpcDictionary[LaserTrapNumber];
        yield return this.CreateMonsterSpawn(100, laserTrap, 60, 108);
        yield return this.CreateMonsterSpawn(101, laserTrap, 173, 61);
        yield return this.CreateMonsterSpawn(102, laserTrap, 173, 64);
        yield return this.CreateMonsterSpawn(103, laserTrap, 173, 67);
        yield return this.CreateMonsterSpawn(104, laserTrap, 173, 70);
        yield return this.CreateMonsterSpawn(105, laserTrap, 173, 73);
        yield return this.CreateMonsterSpawn(106, laserTrap, 173, 76);
        yield return this.CreateMonsterSpawn(107, laserTrap, 173, 79);
        yield return this.CreateMonsterSpawn(108, laserTrap, 179, 89);
        yield return this.CreateMonsterSpawn(109, laserTrap, 176, 86);
        yield return this.CreateMonsterSpawn(110, laserTrap, 173, 82);
        yield return this.CreateMonsterSpawn(111, laserTrap, 201, 94);
        yield return this.CreateMonsterSpawn(112, laserTrap, 204, 92);
        yield return this.CreateMonsterSpawn(113, laserTrap, 207, 91);
        yield return this.CreateMonsterSpawn(114, laserTrap, 210, 89);
        yield return this.CreateMonsterSpawn(115, laserTrap, 212, 88);
        yield return this.CreateMonsterSpawn(116, laserTrap, 215, 86);
        yield return this.CreateMonsterSpawn(117, laserTrap, 217, 84);
        yield return this.CreateMonsterSpawn(118, laserTrap, 218, 81);
        yield return this.CreateMonsterSpawn(119, laserTrap, 218, 78);
        yield return this.CreateMonsterSpawn(120, laserTrap, 218, 73);
        yield return this.CreateMonsterSpawn(121, laserTrap, 218, 70);
        yield return this.CreateMonsterSpawn(122, laserTrap, 218, 67);
        yield return this.CreateMonsterSpawn(123, laserTrap, 218, 64);
        yield return this.CreateMonsterSpawn(124, laserTrap, 217, 60);
        yield return this.CreateMonsterSpawn(125, laserTrap, 214, 57);
        yield return this.CreateMonsterSpawn(126, laserTrap, 211, 54);
        yield return this.CreateMonsterSpawn(127, laserTrap, 208, 54);
        yield return this.CreateMonsterSpawn(128, laserTrap, 205, 54);
        yield return this.CreateMonsterSpawn(129, laserTrap, 201, 54);
        yield return this.CreateMonsterSpawn(130, laserTrap, 198, 54);
        yield return this.CreateMonsterSpawn(131, laserTrap, 193, 54);
        yield return this.CreateMonsterSpawn(132, laserTrap, 190, 54);
        yield return this.CreateMonsterSpawn(133, laserTrap, 185, 54);
        yield return this.CreateMonsterSpawn(134, laserTrap, 182, 54);
        yield return this.CreateMonsterSpawn(135, laserTrap, 178, 56);
        yield return this.CreateMonsterSpawn(136, laserTrap, 176, 58);
        yield return this.CreateMonsterSpawn(137, laserTrap, 174, 59);

        foreach (var (number, monsterNumber, x1, x2, y1, y2, quantity, waveNumber) in EventWaveSpawns)
        {
            yield return this.CreateMonsterSpawn(number, this.NpcDictionary[monsterNumber], x1, x2, y1, y2, quantity, Direction.Undefined, SpawnTrigger.OnceAtWaveStart, waveNumber);
        }
    }

    /// <inheritdoc/>
    protected override void CreateMonsters()
    {
        // Maya (#364) - full body boss, rises at event start
        {
            var monster = this.Context.CreateNew<MonsterDefinition>();
            this.GameConfiguration.Monsters.Add(monster);
            monster.Number = MayaBodyNumber;
            monster.Designation = LocalizedString.FromResource(() => MonsterNames.Maya);
            monster.MoveRange = 3;
            monster.AttackRange = 6;
            monster.ViewRange = 9;
            monster.MoveDelay = new TimeSpan(400 * TimeSpan.TicksPerMillisecond);
            monster.AttackDelay = new TimeSpan(2000 * TimeSpan.TicksPerMillisecond);
            monster.RespawnDelay = new TimeSpan(0);
            monster.Attribute = 2;
            monster.NumberOfMaximumItemDrops = 7;
            var attributes = new Dictionary<AttributeDefinition, float>
            {
                { Stats.Level, 140 },
                { Stats.MaximumHealth, 5_000_000 },
                { Stats.MinimumPhysBaseDmg, 2500 },
                { Stats.MaximumPhysBaseDmg, 3000 },
                { Stats.DefenseBase, 6500 },
                { Stats.AttackRatePvm, 2800 },
                { Stats.DefenseRatePvm, 2200 },
                { Stats.IceResistance, 100 },
                { Stats.PoisonResistance, 100 },
                { Stats.LightningResistance, 100 },
                { Stats.FireResistance, 100 },
            };
            monster.AddAttributes(attributes, this.Context, this.GameConfiguration);
            monster.SetGuid(monster.Number);
        }

        // Nightmare (#361)
        {
            var monster = this.Context.CreateNew<MonsterDefinition>();
            this.GameConfiguration.Monsters.Add(monster);
            monster.Number = NightmareNumber;
            monster.Designation = LocalizedString.FromResource(() => MonsterNames.Nightmare);
            monster.MoveRange = 3;
            monster.AttackRange = 5;
            monster.ViewRange = 9;
            monster.MoveDelay = new TimeSpan(400 * TimeSpan.TicksPerMillisecond);
            monster.AttackDelay = new TimeSpan(1600 * TimeSpan.TicksPerMillisecond);
            monster.RespawnDelay = new TimeSpan(0);
            monster.Attribute = 2;
            monster.NumberOfMaximumItemDrops = 5;

            // Nightmare uses a Decay (poison) area attack — applies poison DoT to players on each hit.
            monster.AttackSkill = this.GameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)SkillNumber.Decay);
            var attributes = new Dictionary<AttributeDefinition, float>
            {
                { Stats.Level, 145 },
                { Stats.MaximumHealth, 1_500_000 },
                { Stats.MinimumPhysBaseDmg, 3000 },
                { Stats.MaximumPhysBaseDmg, 3500 },
                { Stats.DefenseBase, 7500 },
                { Stats.AttackRatePvm, 3000 },
                { Stats.DefenseRatePvm, 2500 },
                { Stats.IceResistance, 150 },
                { Stats.PoisonResistance, 255 },
                { Stats.LightningResistance, 150 },
                { Stats.FireResistance, 150 },
            };
            monster.AddAttributes(attributes, this.Context, this.GameConfiguration);
            monster.SetGuid(monster.Number);
        }

        // Maya Left Hand (#362)
        {
            var monster = this.Context.CreateNew<MonsterDefinition>();
            this.GameConfiguration.Monsters.Add(monster);
            monster.Number = MayaLeftHandNumber;
            monster.Designation = LocalizedString.FromResource(() => MonsterNames.MayaHandLeft);
            monster.MoveRange = 3;
            monster.AttackRange = 5;
            monster.ViewRange = 8;
            monster.MoveDelay = new TimeSpan(400 * TimeSpan.TicksPerMillisecond);
            monster.AttackDelay = new TimeSpan(1600 * TimeSpan.TicksPerMillisecond);
            monster.RespawnDelay = new TimeSpan(0);
            monster.Attribute = 2;
            monster.NumberOfMaximumItemDrops = 3;

            // Maya Left Hand uses IceStorm — AoE ice attack that hits a 3×3 tile area around the target.
            monster.AttackSkill = this.GameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)SkillNumber.IceStorm);
            var attributes = new Dictionary<AttributeDefinition, float>
            {
                { Stats.Level, 130 },
                { Stats.MaximumHealth, 400_000 },
                { Stats.MinimumPhysBaseDmg, 2000 },
                { Stats.MaximumPhysBaseDmg, 2500 },
                { Stats.DefenseBase, 5000 },
                { Stats.AttackRatePvm, 2000 },
                { Stats.DefenseRatePvm, 1500 },
                { Stats.IceResistance, 100 },
                { Stats.PoisonResistance, 100 },
                { Stats.LightningResistance, 100 },
                { Stats.FireResistance, 100 },
            };
            monster.AddAttributes(attributes, this.Context, this.GameConfiguration);
            monster.SetGuid(monster.Number);
        }

        // Maya Right Hand (#363)
        {
            var monster = this.Context.CreateNew<MonsterDefinition>();
            this.GameConfiguration.Monsters.Add(monster);
            monster.Number = MayaRightHandNumber;
            monster.Designation = LocalizedString.FromResource(() => MonsterNames.MayaHandRight);
            monster.MoveRange = 3;
            monster.AttackRange = 5;
            monster.ViewRange = 8;
            monster.MoveDelay = new TimeSpan(400 * TimeSpan.TicksPerMillisecond);
            monster.AttackDelay = new TimeSpan(1600 * TimeSpan.TicksPerMillisecond);
            monster.RespawnDelay = new TimeSpan(0);
            monster.Attribute = 2;
            monster.NumberOfMaximumItemDrops = 3;

            // Maya Right Hand uses IceStorm — same AoE ice attack as the left hand.
            monster.AttackSkill = this.GameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)SkillNumber.IceStorm);
            var attributes = new Dictionary<AttributeDefinition, float>
            {
                { Stats.Level, 130 },
                { Stats.MaximumHealth, 350_000 },
                { Stats.MinimumPhysBaseDmg, 2000 },
                { Stats.MaximumPhysBaseDmg, 2500 },
                { Stats.DefenseBase, 5000 },
                { Stats.AttackRatePvm, 2100 },
                { Stats.DefenseRatePvm, 1600 },
                { Stats.IceResistance, 100 },
                { Stats.PoisonResistance, 100 },
                { Stats.LightningResistance, 100 },
                { Stats.FireResistance, 100 },
            };
            monster.AddAttributes(attributes, this.Context, this.GameConfiguration);
            monster.SetGuid(monster.Number);
        }

        foreach (var monster in this.GameConfiguration.Monsters.Where(monster => MonsterNumbersWithoutZen.Contains(monster.Number)))
        {
            monster.DropsNoZen = true;
        }

        KanturuMonsterSkills.Apply(this.Context, this.GameConfiguration);
    }
}
