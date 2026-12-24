// <copyright file="CharacterItemOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Adds and changes items of offline characters and the vaults of their accounts.</summary>
/// <param name="editor">The editor for offline characters.</param>
public sealed class CharacterItemOperations(OfflineCharacterEditor editor)
{
    private const int MaximumRequests = 50;

    /// <summary>Adds several items with their options to the bag of an offline character or the vault of its account. Either all of them find a place, or none is added.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="items">The items.</param>
    /// <param name="vault">Whether to use the account vault instead of the bag.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> AddItemsAsync(string characterName, IReadOnlyList<CharacterItemRequest> items, bool vault, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => editor.RunAsync("characters_add_items", characterName, new { characterName, items, vault }, (edit, _) => PrepareItemsAsync(edit, items, vault), apply, confirmationToken, cancellationToken);

    /// <summary>
    /// Changes the level and options of one item of an offline character or the vault of its account.
    /// Options which the specification can't describe, e.g. of wings, are kept.
    /// </summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="itemId">The identifier of the item.</param>
    /// <param name="item">The complete specification of the item, with its unchanged group and number.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> UpdateItemAsync(string characterName, Guid itemId, ItemSpecification item, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => editor.RunAsync("characters_update_item", characterName, new { characterName, itemId, item }, (edit, _) => PrepareUpdateAsync(edit, itemId, item), apply, confirmationToken, cancellationToken);

    /// <summary>Gets an item definition by its group and number.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="group">The item group.</param>
    /// <param name="number">The item number.</param>
    /// <returns>The definition.</returns>
    internal static ItemDefinition GetDefinition(GameConfiguration configuration, byte group, short number)
        => configuration.Items.FirstOrDefault(d => d.Group == group && d.Number == number)
           ?? throw new AdminOperationException($"There is no item {number} in group {group}.", AdminOperationErrorKind.InvalidInput);

    /// <summary>Checks whether several items fit into a storage.</summary>
    /// <param name="edit">The character.</param>
    /// <param name="requests">The items.</param>
    /// <param name="vault">Whether to use the account vault instead of the bag.</param>
    /// <returns>The change which adds the items.</returns>
    internal static async ValueTask<CharacterChange> PrepareItemsAsync(CharacterEdit edit, IReadOnlyList<CharacterItemRequest> requests, bool vault)
    {
        if (requests.Count is 0 or > MaximumRequests || requests.Any(r => r.Count is < 1 or > CharacterItemRequest.MaximumCount))
        {
            throw new AdminOperationException($"Add between 1 and {MaximumRequests} different items, with 1 to {CharacterItemRequest.MaximumCount} pieces each.", AdminOperationErrorKind.InvalidInput);
        }

        var storage = CharacterStorageGrid.GetStorage(edit, vault);
        var grid = CharacterStorageGrid.CreateDetached(storage, vault);
        var added = new List<TemporaryItem>();
        foreach (var item in requests.SelectMany(request => CreateItems(edit.Configuration, request)))
        {
            if (grid.CheckInvSpace(item) is not { } slot || !await grid.AddItemAsync(slot, item).ConfigureAwait(false))
            {
                throw new AdminOperationException($"The base bag or vault has only space for {added.Count} of these items; '{ItemDescription.Create(item).Name}' doesn't fit. Free space first or add fewer items.");
            }

            item.ItemSlot = slot;
            added.Add(item);
        }

        var before = new JsonObject { ["storage"] = CharacterStorageGrid.CreateSnapshot(storage) };
        var after = before.DeepClone().AsObject();
        foreach (var item in added)
        {
            after[$"{(vault ? "vault" : "inventory")} {item.ItemSlot}"] = item.Durability > 1 && item.IsStackable()
                ? $"{item.Durability} x {ItemDescription.Create(item)}"
                : ItemDescription.Create(item).ToString();
        }

        return new CharacterChange(before, after, ApplyAsync);

        ValueTask ApplyAsync()
        {
            foreach (var item in added)
            {
                var persistent = item.MakePersistent(edit.Context);
                persistent.ItemSlot = item.ItemSlot;
                storage.Items.Add(persistent);
            }

            return ValueTask.CompletedTask;
        }
    }

    private static IEnumerable<TemporaryItem> CreateItems(GameConfiguration configuration, CharacterItemRequest request)
    {
        var definition = GetDefinition(configuration, request.Item.Group, request.Item.Number);
        Validate(definition, request.Item);
        var remaining = request.Count;
        while (remaining > 0)
        {
            var item = GameMasterItemFactory.CreateItem(definition, request.Item);
            var pieces = 1;
            if (item.IsStackable() && item.Durability <= 1)
            {
                pieces = Math.Clamp(remaining, 1, Math.Max((int)definition.Durability, 1));
                item.Durability = pieces;
            }

            remaining -= pieces;
            yield return item;
        }
    }

    private static async ValueTask<CharacterChange> PrepareUpdateAsync(CharacterEdit edit, Guid itemId, ItemSpecification specification)
    {
        var item = (edit.Character.Inventory?.Items ?? []).Concat(edit.Account.Vault?.Items ?? []).FirstOrDefault(i => i.GetId() == itemId)
            ?? throw new AdminOperationException("The item is neither in the inventory nor in the vault. Reload the character.");
        if (item.Definition is not { } definition || definition.Group != specification.Group || definition.Number != specification.Number)
        {
            throw new AdminOperationException("The group and number of the item can't be changed.", AdminOperationErrorKind.InvalidInput);
        }

        Validate(definition, specification);
        var target = new TemporaryItem();
        target.AssignValues(item);
        await target.ApplyAsync(specification, () => new ItemOptionLink(), _ => ValueTask.CompletedTask).ConfigureAwait(false);
        return new CharacterChange(
            Describe(item),
            Describe(target),
            () => item.ApplyAsync(specification, () => edit.Context.CreateNew<ItemOptionLink>(), async link => await edit.Context.DeleteAsync(link).ConfigureAwait(false)));

        static JsonObject Describe(Item item)
        {
            var description = ItemDescription.Create(item);
            var values = new JsonObject { ["item"] = description.Name, ["durability"] = item.Durability };

            // The options have no names, so they're compared by their text. A changed one is shown as removed and added.
            foreach (var option in description.Options)
            {
                values[option] = "✓";
            }

            return values;
        }
    }

    private static void Validate(ItemDefinition definition, ItemSpecification item)
    {
        if (!GameMasterItemFactory.IsValid(definition, item))
        {
            throw new AdminOperationException($"The level or an option is outside the definition of '{definition.Name}'.", AdminOperationErrorKind.InvalidInput);
        }
    }
}
