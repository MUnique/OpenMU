// <copyright file="PlayerDropsItemAfterDeathDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the initial configuration of the item drop after death plugin.
/// </summary>
[TestFixture]
internal class PlayerDropsItemAfterDeathDataTest
{
    /// <summary>
    /// Tests that a new database contains the plugin with its default configuration, which allows no
    /// special item categories, excludes the default item groups and excludes no items explicitly.
    /// </summary>
    [Test]
    public async Task NewDatabaseContainsDefaultConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        var plugInConfiguration = gameConfiguration.PlugInConfigurations.Single(c => c.TypeId == typeof(PlayerDropsItemAfterDeathPlugIn).GUID);
        var json = plugInConfiguration.CustomConfiguration;
        TestContext.Out.WriteLine(json);

        Assert.That(plugInConfiguration.IsActive, Is.True);
        Assert.That(json, Does.Contain("\"DropChances\""));
        Assert.That(json, Does.Contain("\"AllowExcellentItems\": false"));
        Assert.That(json, Does.Contain("\"AllowAncientItems\": false"));
        Assert.That(json, Does.Contain("\"AllowHarmonyOptionItems\": false"));
        Assert.That(json, Does.Contain("\"AllowTimeLimitedItems\": false"));
        Assert.That(json, Does.Contain("\"ExcludedItemGroups\""));
        Assert.That(json, Does.Not.Contain("\"AllowOrbItems\""));
        Assert.That(json, Does.Not.Contain("\"AllowMisc1Items\""));
        Assert.That(json, Does.Not.Contain("\"AllowMisc2Items\""));
        Assert.That(json, Does.Not.Contain("\"AllowScrollItems\""));
        Assert.That(json, Does.Not.Contain("\"Name\""), "The default configuration should not reference items.");
        Assert.That(json, Does.Not.Contain("\"AllowWingItems\""));
        Assert.That(GetExcludedItemGroups(json), Is.EqualTo(new byte[] { 12, 13, 14, 15 }));
        Assert.That(CountExcludedItems(json), Is.Zero, "No items should be excluded explicitly by default.");
    }

    private static IReadOnlyList<byte> GetExcludedItemGroups(string? json)
    {
        using var document = JsonDocument.Parse(json!);
        if (!document.RootElement.TryGetProperty(nameof(PlayerDropsItemAfterDeathPlugInConfiguration.ExcludedItemGroups), out var groups))
        {
            return [];
        }

        if (groups.ValueKind == JsonValueKind.Object && groups.TryGetProperty("$values", out var values))
        {
            groups = values;
        }

        return groups.ValueKind == JsonValueKind.Array
            ? groups.EnumerateArray().Select(value => value.GetByte()).ToArray()
            : [];
    }

    private static int CountExcludedItems(string? json)
    {
        using var document = JsonDocument.Parse(json!);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty(nameof(PlayerDropsItemAfterDeathPlugInConfiguration.ExcludedItems), out var excludedItems))
        {
            return 0;
        }

        if (excludedItems.ValueKind == JsonValueKind.Object && excludedItems.TryGetProperty("$values", out var values))
        {
            excludedItems = values;
        }

        return excludedItems.ValueKind == JsonValueKind.Array ? excludedItems.GetArrayLength() : 0;
    }
}
