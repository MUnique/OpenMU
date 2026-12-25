// <copyright file="GlobalSearchService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Search;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>
/// Finds pages, accounts, characters, guilds, items and configuration properties by their name.
/// A result only leads to a page which the user can open.
/// </summary>
/// <param name="operations">The operations which find the game objects.</param>
/// <param name="configuration">The search index of the configuration.</param>
/// <param name="policyGuard">The policy guard.</param>
/// <param name="services">The service provider, which tells if a page is available.</param>
/// <param name="logger">The logger.</param>
public sealed class GlobalSearchService(
    GlobalSearchOperations operations,
    ConfigurationSearchIndexCache configuration,
    AdminPolicyGuard policyGuard,
    IServiceProvider services,
    ILogger<GlobalSearchService> logger)
{
    private const int MaximumPages = 5;
    private const int MaximumConfigurationEntries = 10;

    /// <summary>
    /// Searches for the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A few results of each kind, and a value indicating whether all kinds could be searched.</returns>
    public async Task<(IReadOnlyList<GlobalSearchResult> Results, bool IsComplete)> SearchAsync(string text, CancellationToken cancellationToken)
    {
        var term = Normalize(text);
        if (term.Length < GlobalSearchOperations.MinimumLength)
        {
            return ([], true);
        }

        try
        {
            // It's usually loaded by the start of the server, but that could be still running or have failed.
            await configuration.EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "The global search couldn't load the configuration.");
        }

        var isAdministrator = await policyGuard.IsAuthorizedAsync(AdminPolicies.Administrator).ConfigureAwait(false);
        var results = new List<GlobalSearchResult>();
        foreach (var (page, caption) in this.FindPages(term))
        {
            if (isAdministrator || await policyGuard.IsAuthorizedAsync(page.Policy).ConfigureAwait(false))
            {
                results.Add(new(GlobalSearchResultKind.Page, caption, null, page.Url));
            }

            if (results.Count == MaximumPages)
            {
                break;
            }
        }

        if (configuration.IsNotInstalled)
        {
            return (results, true);
        }

        if (!isAdministrator && !await policyGuard.IsAuthorizedAsync(AdminPolicies.Viewer).ConfigureAwait(false))
        {
            // Other roles, e.g. the one for the cash shop, only open their own pages.
            return (results, true);
        }

        var isComplete = configuration.IsLoaded;
        try
        {
            var isOperator = isAdministrator || await policyGuard.IsAuthorizedAsync(AdminPolicies.Operator).ConfigureAwait(false);
            var names = await operations.FindNamesAsync(term, cancellationToken).ConfigureAwait(false);
            results.AddRange(names.Select(match => Create(match, isOperator)));
            var items = await operations.FindItemsAsync(term, cancellationToken).ConfigureAwait(false);
            results.AddRange(items.Select(item => new GlobalSearchResult(
                GlobalSearchResultKind.Item,
                item.Name,
                $"({item.Group}, {item.Number})",
                isAdministrator ? $"edit-config/{typeof(ItemDefinition).FullName}/{item.Id}" : $"item-sources?item={item.Group}-{item.Number}")));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The pages are still useful, e.g. to find the setup.
            logger.LogWarning(ex, "The global search couldn't search for accounts, characters, guilds and items.");
            isComplete = false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (isAdministrator)
        {
            results.AddRange(this.FindConfiguration(term));
        }

        return (results, isComplete);
    }

    private static string Normalize(string text) => SearchText.Fold(string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

    private static GlobalSearchResult Create(NameMatch match, bool isOperator) => match.Kind switch
    {
        NameMatchKind.Guild => new(GlobalSearchResultKind.Guild, match.Name, null, $"guild/{match.Id}"),
        NameMatchKind.Character => new(GlobalSearchResultKind.Character, match.Name, match.AccountName, isOperator ? $"characters/{Uri.EscapeDataString(match.Name)}" : AccountListUrl(match.Name)),
        _ => new(GlobalSearchResultKind.Account, match.Name, null, isOperator ? $"edit-account/{match.Id}/{typeof(Account).FullName}/{match.Id}" : AccountListUrl(match.Name)),
    };

    private static string AccountListUrl(string name) => $"accounts?search={Uri.EscapeDataString(name)}";

    private static int CalculateScore(ConfigurationSearchEntry entry, string term, IReadOnlyList<string> parts)
    {
        if (!parts.All(part => entry.NormalizedHaystack.Contains(part, StringComparison.Ordinal)))
        {
            return int.MaxValue;
        }

        var score = 100;
        if (entry.NormalizedCaption.StartsWith(term, StringComparison.Ordinal))
        {
            score -= 80;
        }
        else if (entry.NormalizedCaption.Contains(term, StringComparison.Ordinal))
        {
            score -= 45;
        }
        else
        {
            // Only the path or an alias contains the term.
        }

        return score + (entry.Path.Length / 64);
    }

    private IEnumerable<(PanelPage Page, string Caption)> FindPages(string term)
        => PanelPages.All
            .Where(page => (!configuration.IsNotInstalled || page.Url == PanelPages.SetupUrl) && page.IsAvailable?.Invoke(services) is not false)
            .Select(page => (Page: page, Caption: page.GetCaption()))
            .Select(page => (page.Page, page.Caption, Position: SearchText.Fold(page.Caption).IndexOf(term, StringComparison.Ordinal)))
            .Where(page => page.Position >= 0)
            .OrderBy(page => page.Position > 0)
            .ThenBy(page => page.Caption, StringComparer.CurrentCultureIgnoreCase)
            .Select(page => (page.Page, page.Caption));

    private IEnumerable<GlobalSearchResult> FindConfiguration(string term)
    {
        var parts = term.Split(' ');
        return configuration.Entries
            .Select(entry => (Entry: entry, Score: CalculateScore(entry, term, parts)))
            .Where(result => result.Score < int.MaxValue)
            .OrderBy(result => result.Score)
            .ThenBy(result => result.Entry.Path, StringComparer.Ordinal)
            .Take(MaximumConfigurationEntries)
            .Select(result => new GlobalSearchResult(GlobalSearchResultKind.Configuration, result.Entry.Caption, result.Entry.Path, result.Entry.Url));
    }
}
