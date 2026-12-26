// <copyright file="CharacterReadOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using System.Threading;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Reads characters with everything which is needed to edit them.</summary>
/// <param name="persistence">The persistence provider.</param>
/// <param name="configurations">The configuration source.</param>
/// <param name="guard">The guard which knows if an account is online.</param>
/// <param name="executor">The authorization service.</param>
public sealed class CharacterReadOperations(IPersistenceContextProvider persistence, IDataSource<GameConfiguration> configurations, OfflineAccountGuard guard, AdminOperationExecutor executor)
{
    private static readonly byte[] SingleLevel = [0];

    /// <summary>Reads the saved data of a character and the choices for changing it.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The details of the character.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<CharacterDetails> GetDetailsAsync(string characterName, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        using var context = persistence.CreateNewPlayerContext(configuration);
        var (account, character) = await LoadAsync(context, characterName, cancellationToken).ConfigureAwait(false);
        var (presence, serverId) = await guard.GetPresenceAsync(account.LoginName, cancellationToken).ConfigureAwait(false);
        var safePlace = CharacterPlacement.GetRescueTarget(configuration, character);
        return new CharacterDetails(
            character.GetId(),
            character.Name,
            account.GetId(),
            account.LoginName,
            presence,
            serverId,
            $"{character.CharacterClass?.Name}",
            character.CharacterClass?.NextGenerationClass is { IsActive: true } nextClass ? $"{nextClass.Name}" : null,
            CharacterWriteOperations.GetValues(character).Where(p => p.Value is not null).ToDictionary(p => p.Key, p => (long)double.Parse(p.Value!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture)),
            character.CurrentMap is { } map ? CreateMap(configuration, map, character.PositionX, character.PositionY) : null,
            safePlace is { } place ? CreateMap(configuration, place.Map, place.X, place.Y) : null,
            GetSkills(configuration, character).ToList(),
            GetQuests(configuration, character).ToList(),
            GetItems(account, character).ToList());
    }

    /// <summary>Reads which pieces of the ancient sets a character has equipped, in its inventory and in the vault of its account.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The sets; the ones of which the character owns the most pieces first.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<IReadOnlyList<AncientSetOverview>> GetAncientSetsAsync(string characterName, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        using var context = persistence.CreateNewPlayerContext(configuration);
        var (account, character) = await LoadAsync(context, characterName, cancellationToken).ConfigureAwait(false);
        var inventory = character.Inventory?.Items ?? [];
        var equipped = inventory.Where(item => item.ItemSlot < InventoryConstants.EquippableSlotsCount).ToList();
        var bag = inventory.Except(equipped).ToList();
        var vault = account.Vault?.Items ?? [];
        return configuration.ItemSetGroups
            .Select(set => new AncientSetOverview(
                set.GetId(),
                $"{set.Name}",
                set.Items.Where(piece => piece.AncientSetDiscriminator != 0 && piece.ItemDefinition is not null).Select(CreatePiece).ToList()))
            .Where(set => set.Pieces.Count > 0)
            .OrderByDescending(set => set.OwnedPieces)
            .ThenBy(set => set.Name, StringComparer.CurrentCulture)
            .ToList();

        AncientSetPiece CreatePiece(ItemOfItemSet piece) => new(
            piece.ItemDefinition!.Group,
            piece.ItemDefinition.Number,
            (byte)piece.AncientSetDiscriminator,
            $"{piece.ItemDefinition.Name}",
            Count(equipped, piece),
            Count(bag, piece),
            Count(vault, piece));

        static int Count(IEnumerable<Item> items, ItemOfItemSet piece) => items.Count(item => item.ItemSetGroups.Contains(piece));
    }

    /// <summary>Reads the maps on which an offline character can be placed.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The maps without coordinates.</returns>
    [AdminOperation(AdminRole.Viewer)]
    [NotExposedToAgents("Supports the map picker; agents use map_overview and config_query.")]
    public async ValueTask<IReadOnlyList<CharacterMap>> GetPossibleMapsAsync(CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return configuration.Maps
            .Where(map => CharacterPlacement.IsPossibleMap(configuration, map))
            .OrderBy(map => map.Number)
            .ThenBy(map => map.Discriminator)
            .Select(map => CreateMap(configuration, map, 0, 0))
            .ToList();
    }

    /// <summary>Reads the terrain of a map.</summary>
    /// <param name="mapId">The identifier of the map.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The terrain.</returns>
    [AdminOperation(AdminRole.Viewer)]
    [NotExposedToAgents("Supports the map picker, which draws the terrain.")]
    public async ValueTask<GameMapTerrain> GetTerrainAsync(Guid mapId, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return new GameMapTerrain(configuration.Maps.FirstOrDefault(map => map.GetId() == mapId)
            ?? throw new AdminOperationException("The map doesn't exist.", AdminOperationErrorKind.InvalidInput));
    }

    /// <summary>Finds items by their name.</summary>
    /// <param name="text">A part of the name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Up to 20 matches.</returns>
    [AdminOperation(AdminRole.Viewer)]
    [NotExposedToAgents("Supports the item picker; agents use config_query.")]
    public async ValueTask<IReadOnlyList<ItemChoices>> FindItemsAsync(string text, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return configuration.Items
            .Where(item => item.IsActive && $"{item.Name}".Contains(text.Trim(), StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(item => $"{item.Name}".Length)
            .ThenBy(item => item.Group)
            .ThenBy(item => item.Number)
            .Take(20)
            .Select(CreateChoices)
            .ToList();
    }

    /// <summary>Reads the options which an item definition offers.</summary>
    /// <param name="group">The item group.</param>
    /// <param name="number">The item number.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The options with their values in an item specification.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<ItemChoices> GetItemChoicesAsync(byte group, short number, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return CreateChoices(CharacterItemOperations.GetDefinition(configuration, group, number));
    }

    /// <summary>Reads the boxes, which drop other items when they're dropped by a player, and the tickets of events.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The items with their names by level.</returns>
    [AdminOperation(AdminRole.Viewer)]
    [NotExposedToAgents("Supports the selection of event items; agents use config_query.")]
    public async ValueTask<IReadOnlyList<(string Name, ItemSpecification Item)>> GetEventItemsAsync(CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var tickets = configuration.MiniGameDefinitions
            .SelectMany(game => new[] { (Item: game.TicketItem, Level: (byte)game.TicketItemLevel), (Item: game.FreeTicketItem, Level: (byte)0) })
            .Where(ticket => ticket.Item is not null)
            .Select(ticket => (Item: ticket.Item!, ticket.Level, Name: string.Empty));
        var kalima = configuration.Items
            .Where(item => item.IsSymbolOfKundun() || item.IsLostMap())
            .SelectMany(item => Enumerable.Range(1, item.MaximumItemLevel).Select(level => (Item: item, Level: (byte)level, Name: string.Empty)));

        // The name of an item can be the same for all levels, but the drop groups are named after the box. The other groups of a level just have a suffix.
        var boxes = configuration.Items
            .SelectMany(item => item.DropItems, (item, drop) => (Item: item, Level: drop.SourceItemLevel, Name: $"{drop.Description}"))
            .GroupBy(drop => (drop.Item, drop.Level), (key, drops) => (key.Item, key.Level, Name: drops.Select(drop => drop.Name).MinBy(name => name.Length)!));
        return boxes.Concat(tickets).Concat(kalima)
            .Where(entry => entry.Item.IsActive && entry.Level <= entry.Item.MaximumItemLevel)
            .DistinctBy(entry => (entry.Item, entry.Level))
            .OrderBy(entry => entry.Item.Group)
            .ThenBy(entry => entry.Item.Number)
            .ThenBy(entry => entry.Level)
            .Select(entry => (GetName(entry.Item, entry.Level, entry.Name), new ItemSpecification(entry.Item.Group, entry.Item.Number, entry.Level)))
            .ToList();

        static string GetName(ItemDefinition item, byte level, string name)
        {
            if (level == 0 || name.Length == 0)
            {
                name = item.GetNameForLevel(level);
                return level == 0 ? name : $"{name}+{level}";
            }

            return name;
        }
    }

    /// <summary>Describes how an item with the requested options looks like.</summary>
    /// <param name="item">The requested item.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The description; <c>null</c>, if the definition doesn't allow the options.</returns>
    [AdminOperation(AdminRole.Viewer)]
    [NotExposedToAgents("Supports the live preview of the item editor; agents get the same description in the preview of the change.")]
    public async ValueTask<ItemDescription?> DescribeAsync(ItemSpecification item, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var definition = CharacterItemOperations.GetDefinition(configuration, item.Group, item.Number);
        return GameMasterItemFactory.IsValid(definition, item) ? ItemDescription.Create(GameMasterItemFactory.CreateItem(definition, item)) : null;
    }

    /// <summary>Gets the quests which a character of the class, or of a class from which it evolved, can have.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="characterClass">The class of the character.</param>
    /// <returns>The quests.</returns>
    internal static IEnumerable<QuestDefinition> GetQuests(GameConfiguration configuration, CharacterClass? characterClass)
    {
        var classes = new HashSet<CharacterClass>();
        for (var current = characterClass; current is not null && classes.Add(current);)
        {
            current = configuration.CharacterClasses.FirstOrDefault(c => Equals(c.NextGenerationClass, current));
        }

        return configuration.Monsters
            .SelectMany(monster => monster.Quests)
            .Distinct()
            .Where(quest => quest.QualifiedCharacter is null || classes.Contains(quest.QualifiedCharacter));
    }

    private static async ValueTask<(Account Account, Character Character)> LoadAsync(IPlayerContext context, string characterName, CancellationToken cancellationToken)
    {
        var account = await context.GetAccountByCharacterNameAsync(characterName, cancellationToken).ConfigureAwait(false);
        return account?.Characters.FirstOrDefault(c => c.Name == characterName) is { } character
            ? (account, character)
            : throw new AdminResourceNotFoundException("Character not found. Use accounts_search to find its exact name.", nameof(characterName));
    }

    private static CharacterMap CreateMap(GameConfiguration configuration, GameMapDefinition map, byte x, byte y)
        => new(map.GetId(), map.Number, $"{map.Name}", x, y, CharacterPlacement.IsPossibleMap(configuration, map));

    private static IEnumerable<CharacterSkill> GetSkills(GameConfiguration configuration, Character character)
    {
        var learned = character.LearnedSkills.Where(entry => entry.Skill is not null).DistinctBy(entry => entry.Skill).ToDictionary(entry => entry.Skill!, entry => entry.Level);
        return configuration.Skills
            .Where(skill => learned.ContainsKey(skill)
                            || (skill.IsAvailable() && character.CharacterClass is { } characterClass && skill.QualifiedCharacters.Contains(characterClass)))
            .OrderBy(skill => skill.MasterDefinition is not null)
            .ThenBy(skill => skill.MasterDefinition?.Root?.Name.ToString(), StringComparer.Ordinal)
            .ThenBy(skill => skill.MasterDefinition?.Rank)
            .ThenBy(skill => skill.Number)
            .Select(skill => new CharacterSkill(
                skill.GetId(),
                skill.Number,
                $"{skill.Name}",
                learned.ContainsKey(skill),
                learned.GetValueOrDefault(skill),
                skill.MasterDefinition is { } master ? $"{master.Root?.Name}" : null,
                skill.MasterDefinition?.Rank ?? 0,
                skill.MasterDefinition?.MinimumLevel ?? 0,
                skill.MasterDefinition?.MaximumLevel ?? 0));
    }

    private static IEnumerable<CharacterQuest> GetQuests(GameConfiguration configuration, Character character)
        => GetQuests(configuration, character.CharacterClass)
            .OrderBy(quest => quest.Group)
            .ThenBy(quest => quest.Number)
            .Select(quest => new CharacterQuest(
                quest.GetId(),
                $"{quest.Name}",
                quest.Group,
                quest.Number,
                quest.MinimumCharacterLevel,
                quest.Rewards.Any(reward => reward.RewardType is QuestRewardType.CharacterEvolutionFirstToSecond or QuestRewardType.CharacterEvolutionSecondToThird),
                character.QuestStates.FirstOrDefault(state => state.Group == quest.Group) switch
                {
                    { } state when Equals(state.ActiveQuest, quest) => CharacterQuestStatus.Active,
                    { } state when Equals(state.LastFinishedQuest, quest) => CharacterQuestStatus.Finished,
                    _ => CharacterQuestStatus.None,
                }));

    private static IEnumerable<CharacterItem> GetItems(Account account, Character character)
    {
        return (character.Inventory?.Items ?? []).Select(item => (Item: item, IsInVault: false))
            .Concat((account.Vault?.Items ?? []).Select(item => (Item: item, IsInVault: true)))
            .Where(entry => entry.Item.Definition is not null)
            .OrderBy(entry => entry.IsInVault)
            .ThenBy(entry => entry.Item.ItemSlot)
            .Select(entry => new CharacterItem(
                entry.Item.GetId(),
                entry.Item.Definition!.GetId(),
                entry.Item.ItemSlot,
                !entry.IsInVault && entry.Item.ItemSlot < InventoryConstants.EquippableSlotsCount,
                entry.IsInVault,
                ItemDescription.Create(entry.Item),
                entry.Item.ToSpecification(),
                entry.Item.GetUncoveredOptions().Select(link => ItemDescription.Describe(link, entry.Item.Level)).ToList()));
    }

    private static ItemChoices CreateChoices(ItemDefinition definition)
    {
        var options = definition.PossibleItemOptions.SelectMany(o => o.PossibleOptions).ToList();
        var normal = options.Where(o => o.OptionType == ItemOptionTypes.Option).ToList();
        var hasFixedOptions = normal.Any(o => o.IsFixedOption());
        var normalChoices = hasFixedOptions
            ? normal.Where(o => o.IsFixedOption()).Select(o => new ItemChoice((byte)o.Number, ItemDescription.Describe(o, 0))).ToList()
            : normal.Take(1).SelectMany(o => GetLevels(o).Select(level => new ItemChoice(Math.Max(level, (byte)1), ItemDescription.Describe(o, level)))).ToList();
        return new ItemChoices(
            definition.GetId(),
            definition.Group,
            definition.Number,
            $"{definition.Name}",
            definition.MaximumItemLevel,
            definition.Skill is not null,
            options.Any(o => o.OptionType == ItemOptionTypes.Luck),
            normalChoices,
            hasFixedOptions,
            options.Where(o => o.OptionType == ItemOptionTypes.Excellent && o.Number is >= 1 and <= 8)
                .OrderBy(o => o.Number)
                .Select(o => new ItemChoice((byte)(1 << (o.Number - 1)), ItemDescription.Describe(o, 0)))
                .ToList(),
            definition.PossibleItemSetGroups
                .SelectMany(set => set.Items)
                .Where(piece => piece.AncientSetDiscriminator != 0 && Equals(piece.ItemDefinition, definition))
                .Select(piece => new ItemChoice((byte)piece.AncientSetDiscriminator, $"{piece.ItemSetGroup?.Name}"))
                .ToList(),
            options.Where(o => o.OptionType == ItemOptionTypes.HarmonyOption)
                .OrderBy(o => o.Number)
                .SelectMany(o => o.LevelDependentOptions.OrderBy(l => l.Level).Select(l => new ItemChoice((byte)o.Number, ItemDescription.Describe(o, l.Level), (byte)l.Level, 0, l.RequiredItemLevel)))
                .ToList(),
            definition.MaximumSockets,
            definition.PossibleItemOptions
                .SelectMany(o => o.PossibleOptions, (o, option) => (o.Name, Option: option))
                .Where(o => o.Option.OptionType == ItemOptionTypes.SocketOption)
                .OrderBy(o => o.Option.SubOptionType)
                .ThenBy(o => o.Option.Number)
                .SelectMany(o => GetLevels(o.Option).Select(level => new ItemChoice((byte)o.Option.Number, $"{o.Name}: {ItemDescription.DescribeEffect(o.Option, level)}", level, (byte)o.Option.SubOptionType)))
                .ToList());
    }

    private static IEnumerable<byte> GetLevels(IncreasableItemOption option)
        => option.LevelDependentOptions.Count == 0 ? SingleLevel : option.LevelDependentOptions.Select(l => (byte)l.Level).Order();
}
