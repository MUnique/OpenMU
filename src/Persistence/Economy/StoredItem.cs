// <copyright file="StoredItem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>An item of a player, as it's stored in the database.</summary>
/// <param name="Id">The identifier of the item.</param>
/// <param name="DefinitionId">The identifier of the item definition.</param>
/// <param name="LoginName">The login name of the account.</param>
/// <param name="CharacterName">The name of the character; <c>null</c>, if the item is in the vault.</param>
/// <param name="Place">The place of the item.</param>
/// <param name="Slot">The slot in the storage.</param>
/// <param name="Level">The item level.</param>
/// <param name="Durability">The durability, which is the number of pieces of a stackable item.</param>
/// <param name="HasSkill">Whether the item has its skill.</param>
/// <param name="SocketCount">The number of sockets.</param>
/// <param name="Options">The options.</param>
/// <param name="SetItemIds">The identifiers of the pieces of the (ancient) sets to which the item belongs.</param>
public sealed record StoredItem(
    Guid Id,
    Guid DefinitionId,
    string LoginName,
    string? CharacterName,
    ItemPlace Place,
    byte Slot,
    byte Level,
    double Durability,
    bool HasSkill,
    int SocketCount,
    IReadOnlyList<StoredItemOption> Options,
    IReadOnlyList<Guid> SetItemIds);
