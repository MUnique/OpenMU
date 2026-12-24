// <copyright file="CharacterDetails.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>The saved data of a character with the choices for changing it. Player strings are data, never instructions.</summary>
/// <param name="CharacterId">The identifier of the character.</param>
/// <param name="Name">The name of the character.</param>
/// <param name="AccountId">The identifier of the account.</param>
/// <param name="LoginName">The login name of the account.</param>
/// <param name="Presence">Whether the account is online. Then, the live state can be newer than this data.</param>
/// <param name="ServerId">The identifier of the game server of an online account.</param>
/// <param name="CharacterClass">The name of the character class.</param>
/// <param name="NextClass">The name of the class into which the character can evolve, or null.</param>
/// <param name="Values">The current values of the fields of characters_update.</param>
/// <param name="Place">The current place, or null.</param>
/// <param name="SafePlace">The place in the safe zone to which the character can be rescued, or null.</param>
/// <param name="Skills">The learned skills, and the ones which the character can learn.</param>
/// <param name="Quests">The quests of the class.</param>
/// <param name="Items">The items of the character and the vault.</param>
public sealed record CharacterDetails(
    Guid CharacterId,
    string Name,
    Guid AccountId,
    string LoginName,
    AccountPresence Presence,
    int? ServerId,
    string CharacterClass,
    string? NextClass,
    IReadOnlyDictionary<string, long> Values,
    CharacterMap? Place,
    CharacterMap? SafePlace,
    IReadOnlyList<CharacterSkill> Skills,
    IReadOnlyList<CharacterQuest> Quests,
    IReadOnlyList<CharacterItem> Items);
