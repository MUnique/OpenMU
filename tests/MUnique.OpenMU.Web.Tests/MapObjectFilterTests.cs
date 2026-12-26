// <copyright file="MapObjectFilterTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests;

using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using MUnique.OpenMU.Web.Map.Components;
using MUnique.OpenMU.Web.Map.Map;

/// <summary>
/// Tests for the <see cref="MapObjectFilter"/>, which filters the monsters and players of the live map by name.
/// </summary>
[TestFixture]
public class MapObjectFilterTests
{
    private const int ServerId = 2;
    private const string SetFilterFunction = "SetMapObjectFilter";
    private const string GetMatchesFunction = "GetMapObjectFilterMatches";
    private const string SearchInputSelector = ".search-input input[type=search]";

    private static readonly Guid MapId = new("6dbd2e42-1d6b-4c43-9b32-0d1b8d3f1b2a");

    private static readonly ObjectFilterMatch[] Matches =
    [
        new(1108, "Red Dragon", 47, 150, false),
        new(1120, "Golden Dragon", 201, 33, false),
        new(10001, "DragonSlayer", 120, 121, true),
    ];

    private BunitContext _context = null!;

    /// <summary>
    /// Sets up the context with the map scripts, which return <see cref="Matches"/>.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._context = new BunitContext();
        this._context.JSInterop.Mode = JSRuntimeMode.Strict;
        this._context.JSInterop.SetupVoid(SetFilterFunction, _ => true).SetVoidResult();
        this._context.JSInterop.Setup<ObjectFilterMatch[]>(GetMatchesFunction, _ => true).SetResult(Matches);
        this._context.Services.AddSingleton(Mock.Of<ILogger<MapObjectFilter>>());
    }

    /// <summary>
    /// Disposes the context.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        this._context.Dispose();
    }

    /// <summary>
    /// Tests that the filter uses the shared search input and has no mode selection.
    /// </summary>
    [Test]
    public void UsesTheSharedSearchInput()
    {
        var filter = this.RenderFilter();

        Assert.That(filter.FindAll(SearchInputSelector), Has.Count.EqualTo(1));
        Assert.That(filter.FindAll("select"), Is.Empty);
    }

    /// <summary>
    /// Tests that typing sets the filter of the map and lists the matching monsters and players with their position.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task TypingFiltersAndListsTheMatches()
    {
        var filter = this.RenderFilter();

        await filter.Find(SearchInputSelector).InputAsync("dragon").ConfigureAwait(false);

        this.AssertLastFilter("dragon");
        var rows = filter.FindAll("tr.object-filter-match");
        var cells = rows.Select(row => string.Join(" | ", row.QuerySelectorAll("td").Select(cell => cell.TextContent.Trim())));
        Assert.That(cells, Is.EqualTo(new[] { "Red Dragon | (47, 150)", "Golden Dragon | (201, 33)", "DragonSlayer | (120, 121)" }));
    }

    /// <summary>
    /// Tests that players and monsters can be told apart in the list.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task PlayersAreMarkedInTheList()
    {
        var filter = this.RenderFilter();

        await filter.Find(SearchInputSelector).InputAsync("dragon").ConfigureAwait(false);

        var isPlayerIcon = filter.FindAll("tr.object-filter-match").Select(row => row.QuerySelector("i.oi-person") is not null);
        Assert.That(isPlayerIcon, Is.EqualTo(new[] { false, false, true }));
    }

    /// <summary>
    /// Tests that clicking a match selects it on the map.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task ClickingAMatchSelectsTheObject()
    {
        int? selectedId = null;
        var filter = this.RenderFilter(EventCallback.Factory.Create<int>(this, id => selectedId = id));

        await filter.Find(SearchInputSelector).InputAsync("dragon").ConfigureAwait(false);
        await filter.FindAll("tr.object-filter-match")[2]
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs())
            .ConfigureAwait(false);

        Assert.That(selectedId, Is.EqualTo(10001));
    }

    /// <summary>
    /// Tests that emptying the search text shows all objects again and empties the list.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task ClearingTheTextShowsAllObjectsAgain()
    {
        var filter = this.RenderFilter();
        await filter.Find(SearchInputSelector).InputAsync("dragon").ConfigureAwait(false);

        await filter.Find(SearchInputSelector).InputAsync(string.Empty).ConfigureAwait(false);

        this.AssertLastFilter(string.Empty);
        Assert.That(filter.FindAll("tr.object-filter-match"), Is.Empty);
    }

    private IRenderedComponent<MapObjectFilter> RenderFilter(EventCallback<int> onSelectObject = default)
    {
        return this._context.Render<MapObjectFilter>(p => p
            .Add(f => f.ServerId, ServerId)
            .Add(f => f.MapId, MapId)
            .Add(f => f.OnSelectObject, onSelectObject));
    }

    private void AssertLastFilter(string text)
    {
        var invocation = this._context.JSInterop.Invocations[SetFilterFunction].Last();
        Assert.That(invocation.Arguments, Is.EqualTo(new object?[] { ServerId, MapId, text }));
    }
}
