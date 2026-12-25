// <copyright file="GlobalSearchResult.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// A result of the global search.
/// </summary>
/// <param name="Kind">The kind of the result.</param>
/// <param name="Caption">The caption.</param>
/// <param name="Details">The details, e.g. the account of a character.</param>
/// <param name="Url">The relative url of the page to which the result leads.</param>
public sealed record GlobalSearchResult(GlobalSearchResultKind Kind, string Caption, string? Details, string Url);
