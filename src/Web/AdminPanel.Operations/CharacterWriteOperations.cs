// <copyright file="CharacterWriteOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>Edits offline characters under an exclusive login-server reservation.</summary>
/// <param name="editor">The editor for offline characters.</param>
public sealed class CharacterWriteOperations(OfflineCharacterEditor editor)
{
    private static readonly IReadOnlyDictionary<string, AttributeDefinition> EditableStats = new Dictionary<string, AttributeDefinition>(StringComparer.Ordinal)
    {
        ["level"] = Stats.Level,
        ["masterLevel"] = Stats.MasterLevel,
        ["resets"] = Stats.Resets,
        ["strength"] = Stats.BaseStrength,
        ["agility"] = Stats.BaseAgility,
        ["vitality"] = Stats.BaseVitality,
        ["energy"] = Stats.BaseEnergy,
        ["leadership"] = Stats.BaseLeadership,
    };

    /// <summary>Updates level, stats, money or position of an offline character after preview.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="patch">JSON object: level, masterLevel, resets, strength, agility, vitality, energy, leadership, levelUpPoints, masterLevelUpPoints, money, mapNumber, x, y.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> UpdateAsync(string characterName, string patch, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => editor.RunAsync("characters_update", characterName, new { characterName, patch }, (edit, _) => ValueTask.FromResult(PrepareUpdate(edit, patch)), apply, confirmationToken, cancellationToken);

    /// <summary>Adds one plain item to an offline character's bag or vault, respecting item dimensions.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="itemId">The item definition identifier.</param>
    /// <param name="level">The item level, bounded by the definition.</param>
    /// <param name="vault">Whether to use the account vault instead of the bag.</param>
    /// <param name="apply">Whether to apply the preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The proposed slot and item, or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> AddItemAsync(string characterName, Guid itemId, byte level, bool vault, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => editor.RunAsync("characters_add_item", characterName, new { characterName, itemId, level, vault }, (edit, _) => ValueTask.FromResult(PrepareItem(edit, itemId, level, vault)), apply, confirmationToken, cancellationToken);

    /// <summary>Gets the current values of the fields which can be updated.</summary>
    /// <param name="character">The character.</param>
    /// <returns>The values by field name; stats which the character doesn't have are missing.</returns>
    internal static JsonObject GetValues(Character character)
    {
        var values = new JsonObject();
        foreach (var (field, definition) in EditableStats)
        {
            if (character.Attributes.FirstOrDefault(a => a.Definition?.Id == definition.Id) is { } attribute)
            {
                values[field] = attribute.Value;
            }
        }

        values["levelUpPoints"] = character.LevelUpPoints;
        values["masterLevelUpPoints"] = character.MasterLevelUpPoints;
        values["money"] = character.Inventory?.Money;
        values["mapNumber"] = character.CurrentMap?.Number;
        values["x"] = character.PositionX;
        values["y"] = character.PositionY;
        return values;
    }

    private static void ValidateStats(JsonObject patch, Character character, GameConfiguration config)
    {
        foreach (var (field, value) in patch)
        {
            if (EditableStats.TryGetValue(field, out var definition))
            {
                var existing = character.Attributes.SingleOrDefault(a => a.Definition.Id == definition.Id);
                var maximum = field == "level" ? config.MaximumLevel : field == "masterLevel" ? config.MaximumMasterLevel : existing?.Definition.MaximumValue ?? int.MaxValue;
                if (value is not JsonValue scalar || !scalar.TryGetValue<int>(out var number) || number < (field == "level" ? 1 : 0) || number > maximum
                    || existing is null)
                {
                    throw new AdminOperationException("A stat is missing or outside its configured range. Use characters_get to inspect it.", AdminOperationErrorKind.InvalidInput);
                }
            }
            else if (field is "levelUpPoints" or "masterLevelUpPoints" or "money" or "mapNumber" or "x" or "y")
            {
                if (value is not JsonValue scalar || !scalar.TryGetValue<int>(out var number) || number < 0
                    || (field is "x" or "y" && number > byte.MaxValue) || (field == "money" && number > config.MaximumInventoryMoney)
                    || (field == "mapNumber" && config.Maps.All(m => m.Number != number)))
                {
                    throw new AdminOperationException("Points, money or position are outside their configured range.", AdminOperationErrorKind.InvalidInput);
                }
            }
            else
            {
                throw new AdminOperationException($"Unknown {nameof(character)} field. Allowed fields: level, masterLevel, resets, strength, agility, vitality, energy, leadership, levelUpPoints, masterLevelUpPoints, money, mapNumber, x, y.", AdminOperationErrorKind.InvalidInput);
            }
        }
    }

    private static CharacterChange PrepareUpdate(CharacterEdit edit, string patch)
    {
        var (character, config) = (edit.Character, edit.Configuration);
        var changes = ConfigurationPatch.Parse(patch);
        ValidateStats(changes, character, config);
        var before = GetValues(character);
        var after = before.DeepClone().AsObject();
        foreach (var (field, value) in changes)
        {
            after[field] = value!.DeepClone();
        }

        var map = changes["mapNumber"]?.GetValue<int>() is { } mapNumber
            ? config.Maps.OrderBy(m => m.Discriminator).First(m => m.Number == mapNumber)
            : character.CurrentMap;
        if (changes.ContainsKey("mapNumber") || changes.ContainsKey("x") || changes.ContainsKey("y"))
        {
            CharacterPlacement.Validate(config, map, (byte)after["x"]!.GetValue<int>(), (byte)after["y"]!.GetValue<int>());
        }

        return new CharacterChange(before, after, ApplyAsync);

        ValueTask ApplyAsync()
        {
            foreach (var (field, value) in changes)
            {
                Apply(character, field, value!.GetValue<int>(), map);
            }

            return ValueTask.CompletedTask;
        }
    }

    private static void Apply(Character character, string field, int number, GameMapDefinition? map)
    {
        if (EditableStats.TryGetValue(field, out var stat))
        {
            character.Attributes.Single(a => a.Definition.Id == stat.Id).Value = number;
            return;
        }

        switch (field)
        {
            case "levelUpPoints":
                character.LevelUpPoints = number;
                break;
            case "masterLevelUpPoints":
                character.MasterLevelUpPoints = number;
                break;
            case "money":
                (character.Inventory ?? throw new AdminOperationException("Inventory is missing.")).Money = number;
                break;
            case "mapNumber":
                character.CurrentMap = map;
                break;
            case "x":
                character.PositionX = (byte)number;
                break;
            case "y":
                character.PositionY = (byte)number;
                break;
            default:
                throw new AdminOperationException("Unknown character field.", AdminOperationErrorKind.InvalidInput);
        }
    }

    private static CharacterChange PrepareItem(CharacterEdit edit, Guid itemId, byte level, bool vault)
    {
        var definition = edit.Configuration.Items.SingleOrDefault(d => d.GetId() == itemId)
            ?? throw new AdminOperationException("Item definition not found.", AdminOperationErrorKind.InvalidInput);
        if (level > definition.MaximumItemLevel)
        {
            throw new AdminOperationException("The requested item level exceeds its definition's maximum.", AdminOperationErrorKind.InvalidInput);
        }

        var storage = CharacterStorageGrid.GetStorage(edit, vault);
        var slot = CharacterStorageGrid.CreateDetached(storage, vault).CheckInvSpace(new Item { Definition = definition, Level = level })
            ?? throw new AdminOperationException("The base bag or vault has no free rectangle for this item. Free space first.");
        var before = new JsonObject { ["storage"] = CharacterStorageGrid.CreateSnapshot(storage) };
        var after = before.DeepClone().AsObject();
        after["addItem"] = JsonSerializer.SerializeToNode(new { itemId, level, vault, slot });
        return new CharacterChange(before, after, ApplyAsync);

        ValueTask ApplyAsync()
        {
            var item = edit.Context.CreateNew<Item>();
            item.Definition = definition;
            item.Level = level;
            item.Durability = definition.Durability;
            item.ItemSlot = slot;
            storage.Items.Add(item);
            return ValueTask.CompletedTask;
        }
    }
}
