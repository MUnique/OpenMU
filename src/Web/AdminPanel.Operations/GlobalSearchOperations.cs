// <copyright file="GlobalSearchOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Search;
using MUnique.OpenMU.Web.AdminPanel.Operations.GlobalSearch;

/// <summary>Finds the objects for the global search of the panel, while somebody types.</summary>
/// <param name="executor">The executor, which checks the role.</param>
/// <param name="names">The repository of the names.</param>
/// <param name="configurations">The data source of the configuration.</param>
/// <param name="persistence">The persistence provider.</param>
/// <param name="itemNames">The names of the items.</param>
public sealed class GlobalSearchOperations(AdminOperationExecutor executor, INameSearchRepository names, IDataSource<GameConfiguration> configurations, IPersistenceContextProvider persistence, ItemNameSnapshot itemNames)
{
    /// <summary>The minimum length of the text. Shorter ones would match nearly everything.</summary>
    public static readonly int MinimumLength = 2;

    /// <summary>The maximum length of the text, which is longer than each name.</summary>
    private const int MaximumLength = 50;

    /// <summary>The maximum number of matches of each kind.</summary>
    private const int Limit = 5;

    /// <summary>Finds accounts, characters and guilds by a part of their name.</summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Up to five matches of each kind. The names which start with the text come first.</returns>
    [AdminOperation(AdminRole.Viewer)]
    [NotExposedToAgents("Supports the search box; agents use accounts_search and guilds_search.")]
    public async ValueTask<IReadOnlyList<NameMatch>> FindNamesAsync(string text, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        return IsSearchable(text) ? await names.SearchAsync(text, Limit, cancellationToken).ConfigureAwait(false) : [];
    }

    /// <summary>Finds item definitions by a part of their translated or neutral name.</summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Up to five matches. The names which start with the text come first.</returns>
    [AdminOperation(AdminRole.Viewer)]
    [NotExposedToAgents("Supports the search box; agents use config_query.")]
    public async ValueTask<IReadOnlyList<ItemMatch>> FindItemsAsync(string text, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        if (!IsSearchable(text))
        {
            return [];
        }

        var term = SearchText.Fold(text.Trim());
        var items = await itemNames.GetAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
        return items
            .Select(item => (Item: item, Position: GetPosition(item.Name, term)))
            .Where(match => match.Position >= 0)
            .OrderBy(match => match.Position > 0)
            .ThenBy(match => $"{match.Item.Name}", StringComparer.CurrentCultureIgnoreCase)
            .Take(Limit)
            .Select(match => new ItemMatch(match.Item.Id, match.Item.Group, match.Item.Number, $"{match.Item.Name}"))
            .ToList();
    }

    private static bool IsSearchable(string text) => text.Trim().Length >= MinimumLength && text.Length <= MaximumLength;

    private static int GetPosition(LocalizedString name, string term)
    {
        var position = SearchText.Fold($"{name}").IndexOf(term, StringComparison.Ordinal);
        return position >= 0 ? position : SearchText.Fold(name.ValueInNeutralLanguage).IndexOf(term, StringComparison.Ordinal);
    }
}
