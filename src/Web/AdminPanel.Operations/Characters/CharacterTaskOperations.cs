// <copyright file="CharacterTaskOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Quests;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Runs the common support tasks on offline characters.</summary>
/// <param name="editor">The editor for offline characters.</param>
public sealed class CharacterTaskOperations(OfflineCharacterEditor editor)
{
    /// <summary>Moves an offline character to a walkable place on a map which isn't inactive or part of an event.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="mapId">The identifier of the map.</param>
    /// <param name="x">The horizontal coordinate.</param>
    /// <param name="y">The vertical coordinate.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> MoveAsync(string characterName, Guid mapId, byte x, byte y, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("characters_move", characterName, new { characterName, mapId, x, y }, edit => PrepareMove(edit, edit.Configuration.Maps.FirstOrDefault(map => map.GetId() == mapId), x, y), apply, confirmationToken, cancellationToken);

    /// <summary>Moves a stuck offline character to the safe zone to which it would return when it dies.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> RescueAsync(string characterName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync(
            "characters_rescue",
            characterName,
            new { characterName },
            edit =>
            {
                var (map, x, y) = CharacterPlacement.GetRescueTarget(edit.Configuration, edit.Character)
                    ?? throw new AdminOperationException("There is no active map with a safe zone.");
                return PrepareMove(edit, map, x, y);
            },
            apply,
            confirmationToken,
            cancellationToken);

    /// <summary>Renames an offline character according to the rules for character names.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="newName">The new name.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> RenameAsync(string characterName, string newName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => editor.RunAsync("characters_rename", characterName, new { characterName, newName }, (edit, token) => PrepareRenameAsync(edit, newName, token), apply, confirmationToken, cancellationToken);

    /// <summary>Resets the stats of an offline character to the base values of its class and returns the spent points.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> ResetStatsAsync(string characterName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("characters_reset_stats", characterName, new { characterName }, PrepareStatReset, apply, confirmationToken, cancellationToken);

    /// <summary>
    /// Lets an offline character learn or forget a skill. The levels of master skills are paid with master points,
    /// and given back when they're lowered.
    /// </summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="skillId">The identifier of the skill.</param>
    /// <param name="learned">Whether the character should have the skill.</param>
    /// <param name="level">The level of a master skill; it's ignored for other skills.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> SetSkillAsync(string characterName, Guid skillId, bool learned, int level, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("characters_set_skill", characterName, new { characterName, skillId, learned, level }, edit => PrepareSkill(edit, skillId, learned, level), apply, confirmationToken, cancellationToken);

    /// <summary>Lets an offline character forget all master skills and returns the spent master points.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> ResetMasterSkillsAsync(string characterName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync(
            "characters_reset_master_skills",
            characterName,
            new { characterName },
            edit => PrepareSkills(edit, edit.Character.LearnedSkills.Where(entry => entry.Skill?.MasterDefinition is null).ToList(), null),
            apply,
            confirmationToken,
            cancellationToken);

    /// <summary>
    /// Sets the state of a quest of an offline character. It neither takes the requirements of the quest nor gives its rewards.
    /// </summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="questId">The identifier of the quest.</param>
    /// <param name="status">The new state. <see cref="CharacterQuestStatus.None"/> resets the whole group of the quest.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> SetQuestStateAsync(string characterName, Guid questId, CharacterQuestStatus status, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("characters_set_quest_state", characterName, new { characterName, questId, status = status.ToString() }, edit => PrepareQuest(edit, questId, status), apply, confirmationToken, cancellationToken);

    /// <summary>Evolves an offline character into the next generation of its class, without the quests for it.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> EvolveClassAsync(string characterName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("characters_evolve_class", characterName, new { characterName }, PrepareEvolution, apply, confirmationToken, cancellationToken);

    private static CharacterChange PrepareMove(CharacterEdit edit, GameMapDefinition? map, byte x, byte y)
    {
        CharacterPlacement.Validate(edit.Configuration, map, x, y);
        var character = edit.Character;
        return new CharacterChange(
            new JsonObject { ["map"] = CharacterPlacement.Describe(character.CurrentMap), ["x"] = character.PositionX, ["y"] = character.PositionY },
            new JsonObject { ["map"] = CharacterPlacement.Describe(map), ["x"] = x, ["y"] = y },
            ApplyAsync);

        ValueTask ApplyAsync()
        {
            character.CurrentMap = map;
            character.PositionX = x;
            character.PositionY = y;
            return ValueTask.CompletedTask;
        }
    }

    private static async ValueTask<CharacterChange> PrepareRenameAsync(CharacterEdit edit, string newName, CancellationToken cancellationToken)
    {
        var character = edit.Character;
        if (newName == character.Name)
        {
            throw new AdminOperationException("The character already has this name.", AdminOperationErrorKind.InvalidInput);
        }

        if (!edit.Configuration.IsValidCharacterName(newName))
        {
            throw new AdminOperationException("The name doesn't match the rules for character names in the game configuration.", AdminOperationErrorKind.InvalidInput);
        }

        if (await edit.Context.GetAccountIdByCharacterNameAsync(newName, cancellationToken).ConfigureAwait(false) is not null)
        {
            throw new AdminOperationException("Another character already has this name.", AdminOperationErrorKind.Conflict);
        }

        var links = (await edit.Context.GetAccountExternalLinksAsync(edit.Account.GetId(), cancellationToken).ConfigureAwait(false))
            .Where(link => link.CharacterName == character.Name)
            .ToList();
        return new CharacterChange(new JsonObject { ["name"] = character.Name }, new JsonObject { ["name"] = newName }, ApplyAsync);

        ValueTask ApplyAsync()
        {
            character.Name = newName;
            links.ForEach(link => link.CharacterName = newName);
            return ValueTask.CompletedTask;
        }
    }

    private static CharacterChange PrepareStatReset(CharacterEdit edit)
    {
        var character = edit.Character;
        var stats = (character.CharacterClass?.StatAttributes ?? [])
            .Where(stat => stat.IncreasableByPlayer && stat.Attribute is not null)
            .DistinctBy(stat => stat.Attribute)
            .Select(stat => (Definition: stat, Attribute: character.Attributes.FirstOrDefault(a => Equals(a.Definition, stat.Attribute))))
            .Where(stat => stat.Attribute is not null)
            .ToList();
        var points = character.LevelUpPoints + (int)stats.Sum(stat => stat.Attribute!.Value - stat.Definition.BaseValue);
        if (points < 0)
        {
            throw new AdminOperationException("The stats are below the base values of the class. Set them one by one instead.");
        }

        var before = new JsonObject { ["levelUpPoints"] = character.LevelUpPoints };
        var after = new JsonObject { ["levelUpPoints"] = points };
        foreach (var (definition, attribute) in stats)
        {
            before[$"{definition.Attribute!.Designation}"] = attribute!.Value;
            after[$"{definition.Attribute.Designation}"] = definition.BaseValue;
        }

        return new CharacterChange(before, after, ApplyAsync);

        ValueTask ApplyAsync()
        {
            stats.ForEach(stat => stat.Attribute!.Value = stat.Definition.BaseValue);
            character.LevelUpPoints = points;
            return ValueTask.CompletedTask;
        }
    }

    private static CharacterChange PrepareSkill(CharacterEdit edit, Guid skillId, bool learned, int level)
    {
        var character = edit.Character;
        var skill = edit.Configuration.Skills.FirstOrDefault(s => s.GetId() == skillId)
            ?? throw new AdminOperationException("The skill doesn't exist.", AdminOperationErrorKind.InvalidInput);
        var others = character.LearnedSkills.Where(entry => !Equals(entry.Skill, skill)).ToList();
        var isKnown = others.Count < character.LearnedSkills.Count;
        if (!learned)
        {
            return isKnown
                ? PrepareSkills(edit, others, null)
                : throw new AdminOperationException("The character doesn't have this skill.", AdminOperationErrorKind.InvalidInput);
        }

        if (!isKnown && (!skill.IsAvailable() || !skill.QualifiedCharacters.Contains(character.CharacterClass!)))
        {
            throw new AdminOperationException("The skill is inactive or not available for the class of the character.", AdminOperationErrorKind.InvalidInput);
        }

        if (skill.MasterDefinition is not { } master)
        {
            return isKnown
                ? throw new AdminOperationException("The character already has this skill.", AdminOperationErrorKind.InvalidInput)
                : PrepareSkills(edit, others, new SkillEntry { Skill = skill });
        }

        return level >= Math.Max((int)master.MinimumLevel, 1) && level <= master.MaximumLevel
            ? PrepareSkills(edit, others, new SkillEntry { Skill = skill, Level = level })
            : throw new AdminOperationException($"The level of this master skill must be between {Math.Max((int)master.MinimumLevel, 1)} and {master.MaximumLevel}.", AdminOperationErrorKind.InvalidInput);
    }

    /// <summary>Prepares the change to the kept skills and the changed one, which may be new or have another level.</summary>
    private static CharacterChange PrepareSkills(CharacterEdit edit, IReadOnlyList<SkillEntry> kept, SkillEntry? changed)
    {
        var character = edit.Character;
        var current = character.LearnedSkills.ToList();
        var target = changed is null ? kept.ToList() : [.. kept, changed];
        var points = character.MasterLevelUpPoints + GetSpentPoints(current) - GetSpentPoints(target);
        if (points < 0)
        {
            throw new AdminOperationException($"The character has not enough master points; {-points} are missing. Set the master points first.");
        }

        // Requirements which were already violated before don't block the change.
        if (target.Except(GetUnmet(character, current), SkillComparer.Instance).Intersect(GetUnmet(character, target), SkillComparer.Instance).FirstOrDefault() is { } unmet)
        {
            throw new AdminOperationException($"The master skill '{unmet.Skill!.Name}' would miss a required skill or a skill of the previous rank at level {MasterSkillExtensions.MinimumLevelOfRequiredSkill}.", AdminOperationErrorKind.InvalidInput);
        }

        return new CharacterChange(Describe(current, character.MasterLevelUpPoints), Describe(target, points), ApplyAsync);

        async ValueTask ApplyAsync()
        {
            foreach (var removed in current.Except(target, SkillComparer.Instance).ToList())
            {
                character.LearnedSkills.Remove(removed);
                await edit.Context.DeleteAsync(removed).ConfigureAwait(false);
            }

            if (changed is not null)
            {
                var entry = current.FirstOrDefault(e => Equals(e.Skill, changed.Skill));
                if (entry is null)
                {
                    entry = edit.Context.CreateNew<SkillEntry>();
                    entry.Skill = changed.Skill;
                    character.LearnedSkills.Add(entry);
                }

                entry.Level = changed.Level;
            }

            character.MasterLevelUpPoints = points;
        }

        static JsonObject Describe(IEnumerable<SkillEntry> skills, int masterPoints)
        {
            var values = new JsonObject { ["masterLevelUpPoints"] = masterPoints };
            foreach (var entry in skills.Where(entry => entry.Skill is not null).OrderBy(entry => entry.Skill!.Number))
            {
                // Different skills can have the same name.
                values[$"{entry.Skill!.Name} ({entry.Skill.Number})"] = entry.Skill.MasterDefinition is null ? "✓" : entry.Level;
            }

            return values;
        }

        static int GetSpentPoints(IEnumerable<SkillEntry> skills)
            => skills.Where(entry => entry.Skill?.MasterDefinition is not null).Sum(entry => entry.Level);
    }

    private static IEnumerable<SkillEntry> GetUnmet(Character character, IReadOnlyList<SkillEntry> skills)
    {
        var itemSkills = GetItemSkills(character).ToList();
        return skills.Where(entry => entry.Skill?.MasterDefinition is { } master
                                     && (!master.HasRequiredRank(skills)
                                         || !master.HasRequiredSkills(character.CharacterClass!, skills, IsKnown)));

        bool IsKnown(Skill skill) => skills.Any(e => Equals(e.Skill, skill)) || itemSkills.Contains(skill);
    }

    /// <summary>Gets the skills of the equipped items, which the character can use like learned ones in the game.</summary>
    private static IEnumerable<Skill> GetItemSkills(Character character)
        => (character.Inventory?.Items ?? [])
            .Where(item => item.ItemSlot < InventoryConstants.EquippableSlotsCount && item.HasSkill && item.HasEffect(DateTime.UtcNow))
            .Select(item => item.Definition?.Skill)
            .OfType<Skill>()
            .Where(skill => skill.IsAvailable() && skill.QualifiedCharacters.Contains(character.CharacterClass!));

    private static CharacterChange PrepareQuest(CharacterEdit edit, Guid questId, CharacterQuestStatus status)
    {
        var character = edit.Character;
        var quest = CharacterReadOperations.GetQuests(edit.Configuration, character.CharacterClass).FirstOrDefault(q => q.GetId() == questId)
            ?? throw new AdminOperationException("The quest doesn't exist for the class of the character.", AdminOperationErrorKind.InvalidInput);
        var state = character.QuestStates.FirstOrDefault(s => s.Group == quest.Group);
        var active = status == CharacterQuestStatus.Active ? quest : null;
        var finished = status switch
        {
            CharacterQuestStatus.Finished => quest,
            CharacterQuestStatus.Active => state?.LastFinishedQuest,
            _ => null,
        };
        if (Equals(state?.ActiveQuest, active) && Equals(state?.LastFinishedQuest, finished))
        {
            throw new AdminOperationException("The quest already has this state.", AdminOperationErrorKind.InvalidInput);
        }

        return new CharacterChange(Describe(quest.Group, state?.ActiveQuest, state?.LastFinishedQuest), Describe(quest.Group, active, finished), ApplyAsync);

        async ValueTask ApplyAsync()
        {
            if (state is null)
            {
                state = edit.Context.CreateNew<CharacterQuestState>();
                state.Group = quest.Group;
                character.QuestStates.Add(state);
            }

            await state.ClearAsync(edit.Context).ConfigureAwait(false);
            state.ActiveQuest = active;
            state.LastFinishedQuest = finished;
        }

        static JsonObject Describe(short group, QuestDefinition? active, QuestDefinition? finished) => new()
        {
            ["group"] = group,
            ["activeQuest"] = $"{active?.Name}",
            ["lastFinishedQuest"] = $"{finished?.Name}",
        };
    }

    private static CharacterChange PrepareEvolution(CharacterEdit edit)
    {
        var character = edit.Character;
        if (character.CharacterClass?.NextGenerationClass is not { } nextClass)
        {
            throw new AdminOperationException("The character already has the last class.");
        }

        if (!nextClass.IsActive)
        {
            throw new AdminOperationException("The next class is inactive. Activate it in the game configuration first.");
        }

        var addedStats = CharacterInitialization.GetMissingStats(character, nextClass).Select(stat => $"{stat.Attribute!.Designation}").ToList();
        return new CharacterChange(
            new JsonObject { ["characterClass"] = $"{character.CharacterClass.Name}", ["addedStats"] = string.Empty },
            new JsonObject { ["characterClass"] = $"{nextClass.Name}", ["addedStats"] = string.Join(", ", addedStats) },
            ApplyAsync);

        ValueTask ApplyAsync()
        {
            character.CharacterClass = nextClass;
            edit.Context.AddMissingStats(character, nextClass);
            return ValueTask.CompletedTask;
        }
    }

    private ValueTask<JsonObject> RunAsync(string operation, string characterName, object arguments, Func<CharacterEdit, CharacterChange> prepare, bool apply, string? token, CancellationToken cancellationToken)
        => editor.RunAsync(operation, characterName, arguments, (edit, _) => ValueTask.FromResult(prepare(edit)), apply, token, cancellationToken);

    private sealed class SkillComparer : IEqualityComparer<SkillEntry>
    {
        public static SkillComparer Instance { get; } = new();

        /// <inheritdoc />
        public bool Equals(SkillEntry? x, SkillEntry? y) => Equals(x?.Skill, y?.Skill);

        /// <inheritdoc />
        public int GetHashCode(SkillEntry obj) => obj.Skill?.GetHashCode() ?? 0;
    }
}
