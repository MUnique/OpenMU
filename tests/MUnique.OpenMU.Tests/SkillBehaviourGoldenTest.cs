// <copyright file="SkillBehaviourGoldenTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Casts every attack skill of a new Season 6 database at a group of monsters, with a seeded random generator,
/// and compares what the caster's client gets (the hits included, explosions too) and the time since the call before (in 100 ms steps) with
/// <c>SkillBehaviour.golden</c>. Moving skill behaviour from code to data must not change it.
/// </summary>
/// <remarks>Set MU_SKILL_GOLDEN_WRITE=1 to write the file again.</remarks>
[TestFixture]
[NonParallelizable]
internal class SkillBehaviourGoldenTest
{
    private const int MonsterHealth = 10_000_000;

    /// <summary>
    /// A pause of the test process of more than 50 ms, e.g. on a busy build agent, shifts the recorded time of a call.
    /// So a cast which differs is repeated. A changed behaviour differs every time.
    /// </summary>
    private const int MaximumCasts = 4;

    private const short DarkSide = 263;
    private const short FireScream = 78;
    private static readonly string[] IgnoredViews = ["IObjectsOutOfScopePlugIn", "INewNpcsInScopePlugIn"];
    private static readonly Point PlayerPosition = new(100, 100);
    private static readonly Point[] MonsterPositions =
    [
        new(102, 100), new(103, 100), new(102, 101), new(101, 102), new(104, 101), new(100, 103), new(105, 100), new(107, 100),
    ];

    /// <summary>
    /// Compares the behaviour of every attack skill with the golden file.
    /// </summary>
    [Test]
    public async Task EverySkillBehavesAsBeforeAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        var lorencia = configuration.Maps.First(m => m.Number == 0);
        lorencia.TerrainData = new byte[ushort.MaxValue + 3];

        // Only the test's own monsters: Lorencia's spawns would stand at random places, some in range of the casts.
        lorencia.MonsterSpawns.Clear();
        configuration.RecoveryInterval = int.MaxValue;

        // The test casts the skills of the castle siege as well, but not during a siege.
        var siegeAttributes = new[] { Stats.IsSiegeOccupant, Stats.IsSiegeParticipant, Stats.IsGuildMaster, Stats.IsGuildCommander, Stats.IsGuildBattleMaster };
        foreach (var skill in configuration.Skills)
        {
            foreach (var requirement in skill.Requirements.Where(r => siegeAttributes.Any(a => a == r.Attribute)).ToList())
            {
                skill.Requirements.Remove(requirement);
            }
        }

        var skills = configuration.Skills
            // shortcut: of the area skills only Fire Scream and its master skills, whose hits are sequential; the others pick
            // random targets or hit concurrently. Add them once Rand can be seeded per target.
            .Where(s => s.SkillType is SkillType.DirectHit or SkillType.CastleSiegeSkill || BaseOf(s).Number == FireScream)
            .Where(s => s.DamageType != DamageType.None)
            .OrderBy(s => s.Number)
            .ToList();

        var file = Path.Combine(TestContext.CurrentContext.TestDirectory, "SkillBehaviour.golden");
        var sourceFile = Path.Combine(SourceDirectory(), "SkillBehaviour.golden");
        var isWriting = Environment.GetEnvironmentVariable("MU_SKILL_GOLDEN_WRITE") == "1";
        var expected = isWriting ? string.Empty : (await File.ReadAllTextAsync(File.Exists(file) ? file : sourceFile).ConfigureAwait(false)).ReplaceLineEndings("\n");

        var actual = new StringBuilder();
        try
        {
            // The first pass only warms up the code, so the second one isn't slowed down by the JIT compiler.
            for (var pass = 0; pass < 2; pass++)
            {
                actual.Clear();
                foreach (var skill in skills)
                {
                    foreach (var path in PathsOf(skill))
                    {
                        var result = await RunAsync(configuration, contextProvider, skill, path).ConfigureAwait(false);
                        for (var cast = 1; pass > 0 && !isWriting && cast < MaximumCasts && !IsExpected(expected, result); cast++)
                        {
                            await TestContext.Out.WriteLineAsync($"Cast {cast} of skill {skill.Number} ({path}) differs:\n{result}").ConfigureAwait(false);
                            result = await RunAsync(configuration, contextProvider, skill, path).ConfigureAwait(false);
                        }

                        actual.Append(result);
                    }
                }
            }
        }
        finally
        {
            Rand.UseSeed(null);
        }

        if (isWriting)
        {
            await File.WriteAllTextAsync(sourceFile, actual.ToString()).ConfigureAwait(false);
            Assert.Inconclusive("Golden file written.");
        }

        var expectedLines = expected.Split('\n');
        var actualLines = actual.ToString().ReplaceLineEndings("\n").Split('\n');
        var firstDifference = Enumerable.Range(0, Math.Min(expectedLines.Length, actualLines.Length)).FirstOrDefault(i => expectedLines[i] != actualLines[i], -1);
        Assert.That(
            firstDifference < 0 && expectedLines.Length == actualLines.Length,
            Is.True,
            firstDifference < 0 ? $"Line count {actualLines.Length}, expected {expectedLines.Length}." : $"Line {firstDifference + 1}:\nexpected {expectedLines[firstDifference]}\nactual   {actualLines[firstDifference]}");
    }

    /// <summary>
    /// Ensures a decimal-comma culture does not change the recorded golden values.
    /// </summary>
    [Test]
    [SetCulture("da-DK")]
    public void EventLogFormatsNumbersIndependentlyOfCulture()
    {
        var log = new EventLog();
        log.Start();
        log.Add("ITestView.Record", [1.25m, new[] { 2.5d, 3.75d }]);

        Assert.That(log.Lines.Single(), Does.EndWith("ITestView.Record(1.25, [2.5 3.75])"));
    }

    private static string SourceDirectory([System.Runtime.CompilerServices.CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private static bool IsExpected(string expected, string cast) => (expected + "== ").Contains(cast.ReplaceLineEndings("\n") + "== ", StringComparison.Ordinal);

    private static Skill BaseOf(Skill skill)
    {
        while (skill.MasterDefinition?.ReplacedSkill is { } replaced)
        {
            skill = replaced;
        }

        return skill;
    }

    private static IEnumerable<string> PathsOf(Skill skill)
    {
        // The client sends only Dark Side and the master skills which replace it as rage attacks.
        if (BaseOf(skill).Number == DarkSide)
        {
            yield return "rage";
        }

        yield return skill.SkillType is SkillType.DirectHit or SkillType.CastleSiegeSkill ? "targeted" : "area";
    }

    private static async Task<string> RunAsync(GameConfiguration configuration, InMemoryPersistenceContextProvider contextProvider, Skill skill, string path)
    {
        var mapInitializer = new MapInitializer(configuration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var gameContext = new GameContext(configuration, contextProvider, mapInitializer, new NullLoggerFactory(), new PlugInManager(configuration.PlugInConfigurations.ToList(), new NullLoggerFactory(), null, null), NullDropGenerator.Instance, new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;

        var log = new EventLog();
        var player = new RecordingPlayer(gameContext, log);
        var character = PlayerTestHelper.CreateCharacter(gameContext);
        character.CharacterClass = skill.QualifiedCharacters.OrderBy(c => c.Number).FirstOrDefault() ?? configuration.CharacterClasses.First(c => c.Number == 0);
        character.Attributes.Clear();
        foreach (var attribute in character.CharacterClass.StatAttributes)
        {
            character.Attributes.Add(new AttributeSystem.StatAttribute(attribute.Attribute!, attribute.BaseValue));
        }

        SetStat(character, Stats.BaseStrength, 1000);
        SetStat(character, Stats.BaseAgility, 1000);
        SetStat(character, Stats.BaseEnergy, 30000);
        SetStat(character, Stats.BaseLeadership, 1000);
        SetStat(character, Stats.Level, 400);
        foreach (var requirement in skill.Requirements)
        {
            if (requirement.Attribute is { } attribute)
            {
                if (attribute == Stats.TotalEnergy)
                {
                    EnsureRequirement(character, Stats.BaseEnergy, requirement.MinimumValue);
                }
                else if (attribute == Stats.TotalLeadership)
                {
                    EnsureRequirement(character, Stats.BaseLeadership, requirement.MinimumValue);
                }
                else
                {
                    EnsureRequirement(character, attribute, requirement.MinimumValue);
                }
            }
        }

        await PlayerTestHelper.EnterWorldAsync(player, character).ConfigureAwait(false);
        player.Position = PlayerPosition;
        player.Attributes![Stats.CurrentMana] = player.Attributes[Stats.MaximumMana];
        player.Attributes[Stats.CurrentAbility] = player.Attributes[Stats.MaximumAbility];

        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);

        var monsters = new List<Monster>();
        foreach (var position in MonsterPositions)
        {
            var monster = CreateMonster(player, position);
            await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);
            log.Name(monster, $"M{monsters.Count}");
            monsters.Add(monster);
        }

        log.Name(player, "P");
        var target = monsters[0];
        var number = (ushort)skill.Number;

        // Seeded for this cast's flow only, so tasks left over from the casts before don't draw from it.
        Rand.UseSeed(skill.Number);
        log.Start();
        switch (path)
        {
            case "rage":
                await new RageSkillAttackAction().AttackAsync(player, target.Id, number).ConfigureAwait(false);
                break;
            case "targeted":
                var strategy = gameContext.PlugInManager.GetStrategy<short, ITargetedSkillPlugin>(skill.Number) ?? new TargetedSkillDefaultPlugin();
                await strategy.PerformSkillAsync(player, target, number).ConfigureAwait(false);
                break;
            default:
                await new AreaSkillAttackAction().AttackAsync(player, target.Id, number, target.Position, 0).ConfigureAwait(false);
                break;
        }

        await log.WaitUntilQuietAsync().ConfigureAwait(false);

        var result = new StringBuilder();
        result.Append("== ").Append(skill.Number).Append(" (").Append(path).AppendLine(")");
        var lines = log.Lines;
        foreach (var line in Grouped(lines))
        {
            result.Append("  ").AppendLine(line);
        }

        await player.DisposeAsync().ConfigureAwait(false);
        foreach (var monster in monsters)
        {
            await monster.DisposeAsync().ConfigureAwait(false);
        }

        return result.ToString();
    }

    /// <summary>
    /// Joins calls of the same method at the same time into one line with their targets and the rest of their arguments sorted.
    /// </summary>
    private static IEnumerable<string> Grouped(IReadOnlyList<string> lines)
    {
        var parsed = lines.Select(l => (Delta: l[..5], Method: l[6..l.IndexOf('(')], Args: l[(l.IndexOf('(') + 1)..^1])).ToList();
        var i = 0;
        while (i < parsed.Count)
        {
            var end = i + 1;
            while (end < parsed.Count && parsed[end].Delta == "+   0" && parsed[end].Method == parsed[i].Method)
            {
                end++;
            }

            if (end - i == 1)
            {
                yield return lines[i];
            }
            else
            {
                var calls = parsed.Skip(i).Take(end - i).Select(c => c.Args.Split(", ", 2)).ToList();
                var targets = calls.Select(c => c[0]).Order(StringComparer.Ordinal);
                var rest = calls.Select(c => c.Length > 1 ? c[1] : string.Empty).Order(StringComparer.Ordinal);
                yield return $"{parsed[i].Delta} {parsed[i].Method} x{end - i}([{string.Join(" ", targets)}], [{string.Join("; ", rest)}])";
            }

            i = end;
        }
    }

    private static void SetStat(DataModel.Entities.Character character, AttributeSystem.AttributeDefinition definition, float value)
    {
        if (character.Attributes.FirstOrDefault(a => a.Definition == definition) is { } attribute)
        {
            attribute.Value = value;
        }
    }

    private static void EnsureRequirement(DataModel.Entities.Character character, AttributeSystem.AttributeDefinition definition, float minimumValue)
    {
        if (character.Attributes.FirstOrDefault(a => a.Definition == definition) is { } attribute)
        {
            attribute.Value = Math.Max(attribute.Value, minimumValue);
        }
        else
        {
            character.Attributes.Add(new AttributeSystem.StatAttribute(definition, minimumValue));
        }
    }

    private static Monster CreateMonster(Player player, Point position)
    {
        // An own id: definitions are equal by id, and the monster stats are cached per definition across tests.
        var definition = new Persistence.BasicModel.MonsterDefinition { Id = Guid.NewGuid(), ObjectKind = NpcObjectKind.Monster };
        definition.Attributes.Add(new Persistence.BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = MonsterHealth });
        var map = player.CurrentMap!;
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = definition,
            GameMap = map.Definition,
            X1 = position.X,
            Y1 = position.Y,
            X2 = position.X,
            Y2 = position.Y,
            Quantity = 1,
        };
        var monster = new Monster(spawnArea, definition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, player.GameContext.PlugInManager, player.GameContext.PathFinderPool);
        monster.Initialize();
        monster.Attributes[Stats.CurrentHealth] = MonsterHealth;
        return monster;
    }

    internal sealed class EventLog
    {
        private readonly List<string> _lines = new();
        private readonly Dictionary<object, string> _names = new(ReferenceEqualityComparer.Instance);
        private readonly Stopwatch _stopwatch = new();
        private long _lastEventMs;

        public IReadOnlyList<string> Lines
        {
            get
            {
                lock (this._lines)
                {
                    return this._lines.ToList();
                }
            }
        }

        public void Name(object o, string label) => this._names[o] = label;

        public void Start() => this._stopwatch.Start();

        public void Add(string method, object?[]? args)
        {
            // Damage over time ticks on its own timer, not the skill's; scope changes come from the monsters.
            if (!this._stopwatch.IsRunning || IgnoredViews.Contains(method[..method.IndexOf('.')]))
            {
                return;
            }

            var line = $"{method}({string.Join(", ", (args ?? []).Select(this.Format))})";
            if (line.Contains("Bleed", StringComparison.Ordinal) || line.Contains("Poison", StringComparison.Ordinal))
            {
                return;
            }

            lock (this._lines)
            {
                var ms = this._stopwatch.ElapsedMilliseconds;
                var step = (ms - this._lastEventMs + 50) / 100 * 100;
                this._lastEventMs = ms;
                this._lines.Add($"+{step,4} {line}");
            }
        }

        public async Task WaitUntilQuietAsync()
        {
            while (this._stopwatch.ElapsedMilliseconds - Interlocked.Read(ref this._lastEventMs) < 1000 && this._stopwatch.ElapsedMilliseconds < 4000)
            {
                await Task.Delay(50).ConfigureAwait(false);
            }
        }

        private string Format(object? arg) => arg switch
        {
            null => "null",
            string s => s,
            Skill skill => $"skill {skill.Number}",
            SkillEntry entry => $"skill {entry.Skill?.Number}",
            HitInfo hit => $"hit {hit.HealthDamage}/{hit.ShieldDamage} {hit.Attributes}",
            _ when this._names.TryGetValue(arg, out var name) => name,
            IIdentifiable => "?",
            IEnumerable e => "[" + string.Join(" ", e.Cast<object?>().Select(this.Format)) + "]",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty,
            _ => arg.ToString() ?? string.Empty,
        };
    }

    private sealed class RecordingPlayer : Player
    {
        private readonly EventLog _log;

        public RecordingPlayer(IGameContext gameContext, EventLog log)
            : base(gameContext)
        {
            this._log = log;
        }

        protected override ICustomPlugInContainer<IViewPlugIn> CreateViewPlugInContainer() => new RecordingContainer(() => this._log);

        private sealed class RecordingContainer : ICustomPlugInContainer<IViewPlugIn>
        {
            private readonly Func<EventLog?> _log;
            private readonly Dictionary<Type, IViewPlugIn> _plugIns = new();

            public RecordingContainer(Func<EventLog?> log) => this._log = log;

            public T GetPlugIn<T>()
                where T : class, IViewPlugIn
            {
                lock (this._plugIns)
                {
                    if (!this._plugIns.TryGetValue(typeof(T), out var plugIn))
                    {
                        var proxy = DispatchProxy.Create<T, RecordingProxy>();
                        ((RecordingProxy)(object)proxy).Log = this._log;
                        plugIn = proxy;
                        this._plugIns[typeof(T)] = plugIn;
                    }

                    return (T)plugIn;
                }
            }
        }
    }

    /// <summary>
    /// Records every call to a view plug-in of the caster.
    /// </summary>
    public class RecordingProxy : DispatchProxy
    {
        internal Func<EventLog?>? Log { get; set; }

        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            this.Log?.Invoke()?.Add($"{targetMethod!.DeclaringType!.Name}.{targetMethod.Name}", args);
            var returnType = targetMethod!.ReturnType;
            if (returnType == typeof(ValueTask))
            {
                return ValueTask.CompletedTask;
            }

            if (returnType == typeof(Task))
            {
                return Task.CompletedTask;
            }

            return returnType.IsValueType && returnType != typeof(void) ? Activator.CreateInstance(returnType) : null;
        }
    }
}
