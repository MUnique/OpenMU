// <copyright file="NameMatchRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Search;

/// <summary>A row of the result of <see cref="NameSearchRepository"/>.</summary>
/// <param name="Kind">The number of the kind.</param>
/// <param name="Id">The identifier.</param>
/// <param name="Name">The name.</param>
/// <param name="AccountName">The login name of the account of a character.</param>
internal sealed record NameMatchRow(int Kind, Guid Id, string Name, string? AccountName);
