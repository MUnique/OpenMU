// <copyright file="NameMatch.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Search;

/// <summary>An account, character or guild which was found by its name.</summary>
/// <param name="Kind">The kind of the object.</param>
/// <param name="Id">The identifier of the object.</param>
/// <param name="Name">The name.</param>
/// <param name="AccountName">The login name of the account of a character.</param>
public sealed record NameMatch(NameMatchKind Kind, Guid Id, string Name, string? AccountName);
