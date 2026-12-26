// <copyright file="CharacterOperationsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>Verifies the support tasks on characters with the data of a new season 6 server and its test accounts.</summary>
[TestFixture]
[NonParallelizable]
public sealed class CharacterOperationsTests
{
    private InMemoryPersistenceContextProvider _persistence = null!;
    private GameConfiguration _configuration = null!;
    private MUnique.OpenMU.LoginServer.LoginServer _login = null!;
    private CharacterReadOperations _reads = null!;
    private CharacterTaskOperations _tasks = null!;
    private CharacterItemOperations _items = null!;
    private CharacterWriteOperations _writes = null!;

    /// <summary>Creates the data of the server once. The tests which change characters use different ones.</summary>
    [OneTimeSetUp]
    public async Task CreateDataAsync()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(this._persistence, NullLoggerFactory.Instance).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = this._persistence.CreateNewContext();
        this._configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
    }

    /// <summary>Creates the operations for an administrator.</summary>
    [SetUp]
    public void SetUp()
    {
        this._login = new MUnique.OpenMU.LoginServer.LoginServer();
        this.CreateOperations(AdminRoles.Administrator);
    }

    /// <summary>A character is moved only to walkable places of maps on which it can stay.</summary>
    [Test]
    public async Task MoveChecksTheTargetAsync()
    {
        var noria = this._configuration.Maps.First(map => map.Number == 3);
        var terrain = new GameMapTerrain(noria);
        var tiles = Enumerable.Range(0, 256 * 256).Select(i => ((byte)(i / 256), (byte)(i % 256))).ToList();
        var (x, y) = tiles.First(tile => terrain.WalkMap[tile.Item1, tile.Item2]);
        var (blockedX, blockedY) = tiles.First(tile => !terrain.WalkMap[tile.Item1, tile.Item2]);
        var eventMap = this._configuration.MiniGameDefinitions.First(game => game.Entrance?.Map is not null).Entrance!.Map!;

        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.MoveAsync("test1Dk", noria.GetId(), blockedX, blockedY, false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.MoveAsync("test1Dk", eventMap.GetId(), x, y, false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.MoveAsync("test1Dk", Guid.NewGuid(), x, y, false, null, default).ConfigureAwait(false));

        await ApplyAsync((apply, token) => this._tasks.MoveAsync("test1Dk", noria.GetId(), x, y, apply, token, default)).ConfigureAwait(false);
        var character = await this.GetCharacterAsync("test1Dk").ConfigureAwait(false);
        Assert.That((character.CurrentMap, character.PositionX, character.PositionY), Is.EqualTo((noria, x, y)));
        Assert.That((await this._reads.GetPossibleMapsAsync(default).ConfigureAwait(false)).Select(map => map.MapId), Does.Contain(noria.GetId()).And.Not.Contain(eventMap.GetId()));
    }

    /// <summary>A character which is stuck on an event map gets back to a walkable tile of a safe zone.</summary>
    [Test]
    public async Task RescueLeavesEventMapAsync()
    {
        var character = await this.GetCharacterAsync("test1Elf").ConfigureAwait(false);
        character.CurrentMap = this._configuration.MiniGameDefinitions.First(game => game.Entrance?.Map is not null).Entrance!.Map;
        var announced = (await this._reads.GetDetailsAsync("test1Elf", default).ConfigureAwait(false)).SafePlace!;
        await ApplyAsync((apply, token) => this._tasks.RescueAsync("test1Elf", apply, token, default)).ConfigureAwait(false);
        Assert.That((character.CurrentMap!.GetId(), character.PositionX, character.PositionY), Is.EqualTo((announced.MapId, announced.X, announced.Y)));
        Assert.That(announced.IsPossible, Is.True);
        Assert.That(new GameMapTerrain(character.CurrentMap!).WalkMap[character.PositionX, character.PositionY], Is.True);
    }

    /// <summary>The fallback of the rescue is never a map of an event, because the game would refuse it.</summary>
    [Test]
    public async Task RescueNeverChoosesAnEventMapAsync()
    {
        var eventMaps = this._configuration.MiniGameDefinitions.Select(game => game.Entrance?.Map).OfType<GameMapDefinition>().ToHashSet();
        var character = await this.GetCharacterAsync("test1Elf").ConfigureAwait(false);
        var possible = this._configuration.Maps.Where(map => !eventMaps.Contains(map) && map.ExitGates.Any(gate => gate.IsSpawnGate)).ToList();
        var last = possible.MaxBy(map => map.Number)!;
        possible.ForEach(map => map.IsActive = map == last);
        character.CurrentMap = eventMaps.First();
        var place = (await this._reads.GetDetailsAsync("test1Elf", default).ConfigureAwait(false)).SafePlace!;
        Assert.That(place.MapId, Is.EqualTo(last.GetId()));

        last.IsActive = false;
        Assert.That((await this._reads.GetDetailsAsync("test1Elf", default).ConfigureAwait(false)).SafePlace, Is.Null);
    }

    /// <summary>The configured name rules and the uniqueness are checked before a character is renamed.</summary>
    [Test]
    public async Task RenameChecksTheNameAsync()
    {
        foreach (var name in new[] { "test1Dl", "test2Dl", "a b", string.Empty, "waytoolongname" })
        {
            Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.RenameAsync("test1Dl", name, false, null, default).ConfigureAwait(false), name);
        }

        await ApplyAsync((apply, token) => this._tasks.RenameAsync("test1Dl", "NewName", apply, token, default)).ConfigureAwait(false);
        Assert.That((await this._reads.GetDetailsAsync("NewName", default).ConfigureAwait(false)).LoginName, Is.EqualTo("test1"));
        Assert.ThrowsAsync<AdminResourceNotFoundException>(async () => await this._reads.GetDetailsAsync("test1Dl", default).ConfigureAwait(false));
    }

    /// <summary>A stat reset returns exactly the spent points.</summary>
    [Test]
    public async Task StatResetReturnsThePointsAsync()
    {
        var character = await this.GetCharacterAsync("test1Dk").ConfigureAwait(false);
        var before = character.LevelUpPoints + GetStats(character);
        await ApplyAsync((apply, token) => this._tasks.ResetStatsAsync("test1Dk", apply, token, default)).ConfigureAwait(false);
        var expected = character.CharacterClass!.StatAttributes.Where(stat => stat.IncreasableByPlayer).Sum(stat => stat.BaseValue);
        Assert.That(GetStats(character), Is.EqualTo(expected));
        Assert.That(character.LevelUpPoints + GetStats(character), Is.EqualTo(before));

        static double GetStats(Character character) => character.Attributes
            .Where(attribute => character.CharacterClass!.StatAttributes.Any(stat => stat.IncreasableByPlayer && Equals(stat.Attribute, attribute.Definition)))
            .Sum(attribute => attribute.Value);
    }

    /// <summary>A preview neither changes the character nor can its token apply something else.</summary>
    [Test]
    public async Task PreviewChangesNothingAsync()
    {
        var character = await this.GetCharacterAsync("test3Dk").ConfigureAwait(false);
        var strength = character.Attributes.Single(attribute => attribute.Definition == Stats.BaseStrength).Value;
        var preview = await this._tasks.ResetStatsAsync("test3Dk", false, null, default).ConfigureAwait(false);
        Assert.That(character.Attributes.Single(attribute => attribute.Definition == Stats.BaseStrength).Value, Is.EqualTo(strength));
        var token = preview["confirmationToken"]!.GetValue<string>();
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.EvolveClassAsync("test3Dk", true, token, default).ConfigureAwait(false));
        Assert.That(character.Attributes.Single(attribute => attribute.Definition == Stats.BaseStrength).Value, Is.EqualTo(strength));
    }

    /// <summary>Only skills of the class can be learned.</summary>
    [Test]
    public async Task SkillsAreLearnedAndForgottenAsync()
    {
        var skill = await this.GetSkillAsync("test1Dk", 41).ConfigureAwait(false);
        var foreign = this._configuration.Skills.First(s => s.Number == 1).GetId();
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.SetSkillAsync("test1Dk", foreign, true, 0, false, null, default).ConfigureAwait(false));
        await ApplyAsync((apply, token) => this._tasks.SetSkillAsync("test1Dk", skill.SkillId, true, 0, apply, token, default)).ConfigureAwait(false);
        Assert.That((await this.GetSkillAsync("test1Dk", 41).ConfigureAwait(false)).IsLearned, Is.True);
        await ApplyAsync((apply, token) => this._tasks.SetSkillAsync("test1Dk", skill.SkillId, false, 0, apply, token, default)).ConfigureAwait(false);
        Assert.That((await this.GetSkillAsync("test1Dk", 41).ConfigureAwait(false)).IsLearned, Is.False);
    }

    /// <summary>Master skills cost master points, need the previous rank, and return the points when they're reset.</summary>
    [Test]
    public async Task MasterSkillsArePaidWithPointsAsync()
    {
        const string name = "test400Dk";
        var character = await this.GetCharacterAsync(name).ConfigureAwait(false);
        character.MasterLevelUpPoints = 0;
        await ApplyAsyncIfPossibleAsync().ConfigureAwait(false);
        character.MasterLevelUpPoints = 15;
        var details = await this._reads.GetDetailsAsync(name, default).ConfigureAwait(false);
        var first = details.Skills.First(skill => skill is { Tree: not null, Rank: 1, MaximumLevel: >= 10 });
        var secondRank = details.Skills.First(skill => skill.Tree == first.Tree && skill.Rank == 2);
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.SetSkillAsync(name, secondRank.SkillId, true, 1, false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.SetSkillAsync(name, first.SkillId, true, 16, false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.SetSkillAsync(name, first.SkillId, true, first.MaximumLevel + 1, false, null, default).ConfigureAwait(false));

        await ApplyAsync((apply, token) => this._tasks.SetSkillAsync(name, first.SkillId, true, 10, apply, token, default)).ConfigureAwait(false);
        Assert.That(character.MasterLevelUpPoints, Is.EqualTo(5));
        await ApplyAsync((apply, token) => this._tasks.SetSkillAsync(name, first.SkillId, true, 7, apply, token, default)).ConfigureAwait(false);
        Assert.That(character.MasterLevelUpPoints, Is.EqualTo(8));
        await ApplyAsync((apply, token) => this._tasks.ResetMasterSkillsAsync(name, apply, token, default)).ConfigureAwait(false);
        Assert.That(character.MasterLevelUpPoints, Is.EqualTo(15));
        Assert.That(character.LearnedSkills.Any(entry => entry.Skill?.MasterDefinition is not null), Is.False);

        async Task ApplyAsyncIfPossibleAsync()
        {
            // The test account may already have master skills, which would change the calculation.
            if (character.LearnedSkills.Any(entry => entry.Skill?.MasterDefinition is not null))
            {
                await ApplyAsync((apply, token) => this._tasks.ResetMasterSkillsAsync(name, apply, token, default)).ConfigureAwait(false);
            }
        }
    }

    /// <summary>A master skill can require the skill of an equipped item, like in the game.</summary>
    [Test]
    public async Task SkillsOfEquippedItemsAreRequiredSkillsAsync()
    {
        const string name = "test400Dk";
        var character = await this.GetCharacterAsync(name).ConfigureAwait(false);
        character.LearnedSkills.Clear();
        character.MasterLevelUpPoints = 100;
        foreach (var equipped in character.Inventory!.Items.Where(entry => entry.ItemSlot < InventoryConstants.EquippableSlotsCount))
        {
            equipped.HasSkill = false;
        }

        var item = character.Inventory.Items.First(entry => entry.ItemSlot < InventoryConstants.EquippableSlotsCount && entry.Definition?.Skill is { } itemSkill && itemSkill.QualifiedCharacters.Contains(character.CharacterClass!));
        var master = this._configuration.Skills.First(skill => skill.QualifiedCharacters.Contains(character.CharacterClass!) && skill.MasterDefinition is { Rank: 1 });
        master.MasterDefinition!.RequiredMasterSkills.Clear();
        master.MasterDefinition.RequiredMasterSkills.Add(item.Definition!.Skill!);
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.SetSkillAsync(name, master.GetId(), true, 1, false, null, default).ConfigureAwait(false));

        item.HasSkill = true;
        await ApplyAsync((apply, token) => this._tasks.SetSkillAsync(name, master.GetId(), true, 1, apply, token, default)).ConfigureAwait(false);
        Assert.That(character.LearnedSkills.Any(entry => entry.Skill == master), Is.True);
    }

    /// <summary>The state of a quest is set for its group; evolving the class adds the stats of the next class.</summary>
    [Test]
    public async Task QuestsAndClassAreChangedAsync()
    {
        const string name = "quest1Dk";
        var quest = (await this._reads.GetDetailsAsync(name, default).ConfigureAwait(false)).Quests.First(q => q.EvolvesClass);
        foreach (var state in new[] { CharacterQuestStatus.Active, CharacterQuestStatus.Finished, CharacterQuestStatus.None })
        {
            await ApplyAsync((apply, token) => this._tasks.SetQuestStateAsync(name, quest.QuestId, state, apply, token, default)).ConfigureAwait(false);
            Assert.That((await this._reads.GetDetailsAsync(name, default).ConfigureAwait(false)).Quests.Single(q => q.QuestId == quest.QuestId).State, Is.EqualTo(state));
            Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.SetQuestStateAsync(name, quest.QuestId, state, false, null, default).ConfigureAwait(false));
        }

        var character = await this.GetCharacterAsync(name).ConfigureAwait(false);
        var nextClass = character.CharacterClass!.NextGenerationClass;
        await ApplyAsync((apply, token) => this._tasks.EvolveClassAsync(name, apply, token, default)).ConfigureAwait(false);
        Assert.That(character.CharacterClass, Is.EqualTo(nextClass));
        Assert.That(CharacterInitialization.GetMissingStats(character, nextClass!), Is.Empty);
    }

    /// <summary>Several items are added together with their options, or none of them.</summary>
    [Test]
    public async Task ItemsAreAddedTogetherAsync()
    {
        const string name = "test2Dk";
        var bronzeArmor = await this._reads.GetItemChoicesAsync(8, 0, default).ConfigureAwait(false);
        var specification = new ItemSpecification(8, 0, 13, Luck: true, OptionLevel: 4, AncientSet: bronzeArmor.AncientSets.First().Value, HarmonyOption: bronzeArmor.Harmony.First().Value, HarmonyLevel: bronzeArmor.Harmony.First().Level);
        var boxes = (await this._reads.GetEventItemsAsync(default).ConfigureAwait(false)).Where(item => item.Name.Contains("Kundun", StringComparison.Ordinal)).ToList();
        Assert.That(boxes.Select(box => box.Name), Does.Contain("Box of Kundun+1").And.Contain("Symbol of Kundun+7"));

        var before = await this.GetVaultCountAsync(name).ConfigureAwait(false);
        var tooMany = new[] { new CharacterItemRequest(specification, 100) };
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._items.AddItemsAsync(name, tooMany, true, false, null, default).ConfigureAwait(false));
        Assert.That(await this.GetVaultCountAsync(name).ConfigureAwait(false), Is.EqualTo(before));

        var requests = boxes.Select(box => new CharacterItemRequest(box.Item)).Prepend(new CharacterItemRequest(specification)).ToList();
        await ApplyAsync((apply, token) => this._items.AddItemsAsync(name, requests, true, apply, token, default)).ConfigureAwait(false);
        Assert.That(await this.GetVaultCountAsync(name).ConfigureAwait(false), Is.EqualTo(before + requests.Count));
        var added = (await this._reads.GetDetailsAsync(name, default).ConfigureAwait(false)).Items.Single(item => item.IsInVault && item.Specification.AncientSet != 0);
        Assert.That(added.Specification, Is.EqualTo(specification with { Sockets = added.Specification.Sockets }));
        var owned = (await this._reads.GetAncientSetsAsync(name, default).ConfigureAwait(false)).First();
        Assert.That(owned.OwnedPieces, Is.EqualTo(1));
        Assert.That(owned.Pieces.Single(piece => piece is { Group: 8, Number: 0 }).InVault, Is.EqualTo(1));
    }

    /// <summary>Stackable items are added as stacks of their maximum size.</summary>
    [Test]
    public async Task StackableItemsAreStackedAsync()
    {
        const string name = "test2Elf";
        var potion = this._configuration.Items.First(item => item is { Group: 14, Number: 3 });
        var before = await this.GetVaultCountAsync(name).ConfigureAwait(false);
        await ApplyAsync((apply, token) => this._items.AddItemsAsync(name, [new CharacterItemRequest(new ItemSpecification(14, 3), potion.Durability + 1)], true, apply, token, default)).ConfigureAwait(false);
        Assert.That(await this.GetVaultCountAsync(name).ConfigureAwait(false), Is.EqualTo(before + 2));
    }

    /// <summary>An unchanged specification keeps an item as it is, for all items of the test accounts.</summary>
    [Test]
    public async Task SpecificationDescribesExistingItemsAsync()
    {
        foreach (var name in new[] { "socketDk", "ancientDk", "test400Dk", "test300Elf" })
        {
            foreach (var item in (await this.GetCharacterAsync(name).ConfigureAwait(false)).Inventory!.Items.Where(item => item.Definition is not null))
            {
                var specification = item.ToSpecification();
                var copy = new TemporaryItem();
                copy.AssignValues(item);
                await copy.ApplyAsync(specification, () => new ItemOptionLink(), _ => ValueTask.CompletedTask).ConfigureAwait(false);
                Assert.That(copy.ToSpecification() with { Sockets = null }, Is.EqualTo(specification with { Sockets = null }), name);
                Assert.That(copy.ToSpecification().Sockets, Is.EqualTo(specification.Sockets), name);

                // A normal option at the level 0 has no effect, so it may be removed.
                var effective = item.ItemOptions.Where(link => link.Level > 0 || link.ItemOption?.OptionType != ItemOptionTypes.Option);
                Assert.That(copy.ItemOptions.Select(link => (link.ItemOption, link.Index)), Is.EquivalentTo(effective.Select(link => (link.ItemOption, link.Index))), $"{item}");
            }
        }
    }

    /// <summary>The socket bonus is kept until the first three sockets don't match it anymore.</summary>
    [Test]
    public async Task SocketBonusIsKeptWhileItsPatternMatchesAsync()
    {
        var existing = (await this.GetCharacterAsync("socketDk").ConfigureAwait(false)).Inventory!.Items.First(entry => entry.SocketCount == 5);
        var options = existing.Definition!.PossibleItemOptions.SelectMany(definition => definition.PossibleOptions).ToList();
        var item = new TemporaryItem { Definition = existing.Definition, SocketCount = 5 };
        var isWeapon = options.Any(option => option.OptionType == ItemOptionTypes.SocketOption && option.SubOptionType == (int)SocketSubOptionType.Fire);
        SocketSubOptionType[] pattern = isWeapon
            ? [SocketSubOptionType.Fire, SocketSubOptionType.Lightning, SocketSubOptionType.Ice, SocketSubOptionType.Fire]
            : [SocketSubOptionType.Water, SocketSubOptionType.Earth, SocketSubOptionType.Wind, SocketSubOptionType.Water];
        for (var index = 0; index < pattern.Length; index++)
        {
            item.ItemOptions.Add(new ItemOptionLink { Index = index, Level = 1, ItemOption = options.Last(option => option.OptionType == ItemOptionTypes.SocketOption && option.SubOptionType == (int)pattern[index]) });
        }

        item.ItemOptions.Add(new ItemOptionLink { ItemOption = item.GetPossibleSocketBonusOption() });
        Assert.That(HasBonus(), Is.True);

        var sockets = item.ToSpecification().Sockets!;
        await item.ApplyAsync(item.ToSpecification() with { Sockets = [sockets[0], sockets[1], sockets[2], null, null] }, () => new ItemOptionLink(), _ => ValueTask.CompletedTask).ConfigureAwait(false);
        Assert.That(HasBonus(), Is.True);
        await item.ApplyAsync(item.ToSpecification() with { Sockets = [sockets[0], null, sockets[2], null, null] }, () => new ItemOptionLink(), _ => ValueTask.CompletedTask).ConfigureAwait(false);
        Assert.That(HasBonus(), Is.False);

        bool HasBonus() => item.ItemOptions.Any(link => link.ItemOption?.OptionType == ItemOptionTypes.SocketBonusOption);
    }

    /// <summary>An excellent option which has no bit in the specification is kept.</summary>
    [Test]
    public async Task ExcellentOptionsWithoutBitAreKeptAsync()
    {
        var definition = this._configuration.Items.First(entry => entry is { Group: 8, Number: 0 });
        var custom = new IncreasableItemOption { Number = 9, OptionType = ItemOptionTypes.Excellent };
        var item = new TemporaryItem { Definition = definition };
        item.ItemOptions.Add(new ItemOptionLink { ItemOption = custom });
        var specification = item.ToSpecification();
        Assert.That(specification.ExcellentOptions, Is.Zero);
        await item.ApplyAsync(specification with { Level = 1 }, () => new ItemOptionLink(), _ => ValueTask.CompletedTask).ConfigureAwait(false);
        Assert.That(item.ItemOptions.Single().ItemOption, Is.SameAs(custom));
    }

    /// <summary>The options of an item are replaced, but the ones which the editor doesn't know are kept.</summary>
    [Test]
    public async Task ItemOptionsAreUpdatedAsync()
    {
        const string name = "socketDk";
        var details = await this._reads.GetDetailsAsync(name, default).ConfigureAwait(false);
        var item = details.Items.First(entry => entry.Specification.Sockets is { Count: 5 });
        var choices = await this._reads.GetItemChoicesAsync(item.Specification.Group, item.Specification.Number, default).ConfigureAwait(false);
        var socket = choices.Sockets.Last();
        var target = item.Specification with { Level = 9, ExcellentOptions = choices.Excellent[0].Value, Sockets = [new SocketSpecification(socket.Element, socket.Value, socket.Level), null] };
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._items.UpdateItemAsync(name, item.ItemId, target with { Level = 16 }, false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._items.UpdateItemAsync(name, item.ItemId, target with { Number = (short)(target.Number + 1) }, false, null, default).ConfigureAwait(false));
        await ApplyAsync((apply, token) => this._items.UpdateItemAsync(name, item.ItemId, target, apply, token, default)).ConfigureAwait(false);
        var updated = (await this._reads.GetDetailsAsync(name, default).ConfigureAwait(false)).Items.Single(entry => entry.ItemId == item.ItemId).Specification;
        Assert.That(updated with { Sockets = null }, Is.EqualTo(target with { Sockets = null }));
        Assert.That(updated.Sockets, Is.EqualTo(target.Sockets));

        var wing = (await this._reads.GetDetailsAsync("test400Dk", default).ConfigureAwait(false)).Items.First(entry => entry.KeptOptions.Count > 0);
        await ApplyAsync((apply, token) => this._items.UpdateItemAsync("test400Dk", wing.ItemId, wing.Specification with { Level = (byte)(wing.Specification.Level == 0 ? 0 : wing.Specification.Level - 1), Luck = false, OptionLevel = 0 }, apply, token, default)).ConfigureAwait(false);
        Assert.That((await this._reads.GetDetailsAsync("test400Dk", default).ConfigureAwait(false)).Items.Single(entry => entry.ItemId == wing.ItemId).KeptOptions, Has.Count.EqualTo(wing.KeptOptions.Count));
    }

    /// <summary>Points and stats are changed together, a blocked position is refused.</summary>
    [Test]
    public async Task ValuesAreUpdatedAsync()
    {
        await ApplyAsync((apply, token) => this._writes.UpdateAsync("test1Dw", """{"levelUpPoints":12,"masterLevelUpPoints":3,"energy":99}""", apply, token, default)).ConfigureAwait(false);
        var values = (await this._reads.GetDetailsAsync("test1Dw", default).ConfigureAwait(false)).Values;
        Assert.That((values["levelUpPoints"], values["masterLevelUpPoints"], values["energy"]), Is.EqualTo((12L, 3L, 99L)));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._writes.UpdateAsync("test1Dw", """{"x":0,"y":0}""", false, null, default).ConfigureAwait(false));
    }

    /// <summary>Nothing is changed while the account is online, and an operator can't change game masters.</summary>
    [Test]
    public async Task OnlineAndPrivilegedCharactersAreRefusedAsync()
    {
        await this._login.TryLoginAsync("test1", 0).ConfigureAwait(false);
        Assert.That((await this._reads.GetDetailsAsync("test1Dk", default).ConfigureAwait(false)).Presence, Is.EqualTo(AccountPresence.Online));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.RescueAsync("test1Dk", false, null, default).ConfigureAwait(false));

        this.CreateOperations(AdminRoles.Operator);
        (await this.GetCharacterAsync("test2Dk").ConfigureAwait(false)).CharacterStatus = CharacterStatus.GameMaster;
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.RescueAsync("test2Dk", false, null, default).ConfigureAwait(false));
        await ApplyAsync((apply, token) => this._tasks.RescueAsync("test2Elf", apply, token, default)).ConfigureAwait(false);

        this.CreateOperations(AdminRoles.Viewer);
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._tasks.RescueAsync("test2Elf", false, null, default).ConfigureAwait(false));
        Assert.That((await this._reads.GetDetailsAsync("test2Elf", default).ConfigureAwait(false)).Name, Is.EqualTo("test2Elf"));
    }

    private static async Task ApplyAsync(Func<bool, string?, ValueTask<JsonObject>> operation)
    {
        var preview = await operation(false, null).ConfigureAwait(false);
        await operation(true, preview["confirmationToken"]!.GetValue<string>()).ConfigureAwait(false);
    }

    private void CreateOperations(string role)
    {
        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer>());
        var guard = new OfflineAccountGuard(this._login, servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        var executor = AdminOperationTestServices.CreateExecutor(actor: () => new AdminActor("test-id", "test", "panel", [role]));
        var editor = new OfflineCharacterEditor(this._persistence, configurations.Object, guard, executor, new AdminChangeConfirmation(TimeProvider.System), new AdminWriteSettings { ReadOnly = false });
        this._reads = new CharacterReadOperations(this._persistence, configurations.Object, guard, executor);
        this._tasks = new CharacterTaskOperations(editor);
        this._items = new CharacterItemOperations(editor);
        this._writes = new CharacterWriteOperations(editor);
    }

    private async Task<Character> GetCharacterAsync(string name)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        return (await context.GetAccountByCharacterNameAsync(name).ConfigureAwait(false))!.Characters.Single(character => character.Name == name);
    }

    private async Task<CharacterSkill> GetSkillAsync(string name, short number)
        => (await this._reads.GetDetailsAsync(name, default).ConfigureAwait(false)).Skills.Single(skill => skill.Number == number);

    private async Task<int> GetVaultCountAsync(string name)
        => (await this._reads.GetDetailsAsync(name, default).ConfigureAwait(false)).Items.Count(item => item.IsInVault);
}
