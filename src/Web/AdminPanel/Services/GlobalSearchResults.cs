// <copyright file="GlobalSearchResults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// The results of the global search.
/// </summary>
/// <param name="Items">A few results of each kind.</param>
/// <param name="HasFailed">If set to <c>true</c>, the accounts, characters, guilds and items couldn't be searched.</param>
/// <param name="HasConfigurationFailed">If set to <c>true</c>, the configuration couldn't be searched, although the user has access to it.</param>
public sealed record GlobalSearchResults(IReadOnlyList<GlobalSearchResult> Items, bool HasFailed = false, bool HasConfigurationFailed = false);
