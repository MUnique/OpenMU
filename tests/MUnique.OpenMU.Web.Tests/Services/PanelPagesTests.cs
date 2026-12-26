// <copyright file="PanelPagesTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Services;

using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Tests of the <see cref="PanelPages"/>.
/// </summary>
[TestFixture]
public class PanelPagesTests
{
    /// <summary>
    /// The pages which don't make sense as a result of a search.
    /// </summary>
    private static readonly string[] Excluded = ["/access-denied", "/error", "/login", "/not-found", "/oauth/consent", "/plugins/initial-items"];

    private static IEnumerable<(string Route, Type Type)> Routes => typeof(PanelPages).Assembly.GetTypes()
        .Where(type => type.IsAssignableTo(typeof(IComponent)))
        .SelectMany(type => type.GetCustomAttributes<RouteAttribute>(false).Select(route => (route.Template, type)));

    /// <summary>
    /// Each page without parameters can be found.
    /// </summary>
    [Test]
    public void ContainsAllPages()
    {
        var expected = Routes.Select(route => route.Route).Where(route => !route.Contains('{', StringComparison.Ordinal)).Except(Excluded);
        Assert.That(PanelPages.All.Select(page => "/" + page.Url).Where(url => !url.StartsWith("/edit-config", StringComparison.Ordinal)), Is.EquivalentTo(expected));
    }

    /// <summary>
    /// A page requires the policy of its component, so that the search doesn't lead to a denied access.
    /// </summary>
    [Test]
    public void RequiresPolicyOfPage()
    {
        var policies = Routes.DistinctBy(route => route.Route).ToDictionary(route => route.Route, route => route.Type.GetCustomAttributes<AuthorizeAttribute>().Select(attribute => attribute.Policy).FirstOrDefault(policy => policy is not null));
        foreach (var page in PanelPages.All)
        {
            var route = page.Url.StartsWith("edit-config-grid", StringComparison.Ordinal) ? "/edit-config-grid/{typeString}"
                : page.Url.StartsWith("edit-config/", StringComparison.Ordinal) ? "/edit-config/{typeString}/"
                : "/" + page.Url;
            Assert.That(page.Policy, policies[route] is { } policy ? Is.EqualTo(policy) : Is.Null.Or.EqualTo(AdminPolicies.Viewer), page.Url);
            Assert.That(page.GetCaption(), Is.Not.Empty, page.Url);
        }
    }
}
