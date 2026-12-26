// <copyright file="AccountCharacter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>A character and its account.</summary>
/// <param name="AccountId">The identifier of the account.</param>
/// <param name="LoginName">The login name of the account.</param>
/// <param name="CharacterId">The identifier of the character; <c>null</c>, if the account has none.</param>
/// <param name="CharacterName">The name of the character; <c>null</c>, if the account has none.</param>
/// <param name="Experience">The experience of the character.</param>
/// <param name="LanguageIsoCode">The ISO code of the language of the account.</param>
public sealed record AccountCharacter(Guid AccountId, string LoginName, Guid? CharacterId, string? CharacterName, long Experience, string LanguageIsoCode);
