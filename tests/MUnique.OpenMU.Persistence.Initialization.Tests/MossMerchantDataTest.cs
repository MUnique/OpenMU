// <copyright file="MossMerchantDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Persistence.Json;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the data of the moss merchant, its helper items and its store.
/// </summary>
[TestFixture]
internal class MossMerchantDataTest
{
    private const short MossMerchantNumber = 492;

    private static readonly short[] ItemNumbers = [71, 72, 73, 74, 75];

    private static readonly byte[] StoreSlots = [0, 2, 4, 6, 24];

    /// <summary>
    /// Tests that a new season 6 database contains the moss items, the store and the correct window.
    /// </summary>
    [Test]
    public async Task NewDatabaseContainsMossMerchantAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        var items = gameConfiguration.Items.Where(item => item.Group == 13 && ItemNumbers.Contains(item.Number)).ToList();
        Assert.That(items.Select(item => item.Number), Is.EquivalentTo(ItemNumbers));
        Assert.That(
            items,
            Has.All.Matches<ItemDefinition>(item =>
                item.Width == 2
                && item.Height == 3
                && item.Durability == 255
                && item.IsActive
                && item.IntroducedIn == GameVersion.Season4Episode2
                && !item.DropsFromMonsters));
        Assert.That(
            items.OrderBy(item => item.Number).Select(item => item.Name.ValueInNeutralLanguage),
            Is.EqualTo(new[] { "Sword/Mace/Spear", "Staff", "Bow/Crossbow", "Scepter", "Stick" }));

        var merchant = gameConfiguration.Monsters.Single(monster => monster.Number == MossMerchantNumber);
        Assert.That(merchant.NpcWindow, Is.EqualTo(NpcWindow.MossMerchant));
        Assert.That(merchant.MerchantStore, Is.Not.Null);

        var storeItems = merchant.MerchantStore!.Items.OrderBy(item => item.ItemSlot).ToList();
        Assert.That(storeItems.Select(item => item.ItemSlot), Is.EquivalentTo(StoreSlots));
        Assert.That(storeItems.Select(item => (item.Definition!.Group, item.Definition.Number)), Is.EquivalentTo(ItemNumbers.Select(number => ((byte)13, number))));
        Assert.That(storeItems.Select(item => item.Definition!.IsActive), Has.All.True);
    }

    /// <summary>
    /// Tests that the moss merchant has exactly one spawn, which is controlled by the Moss Merchant plug-in
    /// instead of spawning automatically.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task MerchantSpawnIsControlledByScheduleAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        var spawn = gameConfiguration.Maps
            .SelectMany(map => map.MonsterSpawns)
            .Single(spawnArea => spawnArea.MonsterDefinition?.Number == MossMerchantNumber);

        Assert.That(spawn.SpawnTrigger, Is.EqualTo(SpawnTrigger.ManuallyForEvent));
    }

    /// <summary>
    /// Tests that the initialization creates an active default configuration for the purchase plug-in.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task DefaultPlugInConfigurationExistsAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        var plugInConfiguration = gameConfiguration.PlugInConfigurations.Single(configuration => configuration.TypeId == typeof(MossMerchantPlugIn).GUID);
        var configuration = plugInConfiguration.GetConfiguration<MossMerchantConfiguration>(new IdReferenceHandler());

        Assert.That(plugInConfiguration.IsActive, Is.True);
        Assert.That(configuration, Is.Not.Null);
        Assert.That(configuration!.Price, Is.EqualTo(MossMerchantConfiguration.DefaultPrice));
        Assert.That(
            configuration.RewardGroups.Select(group => new ItemIdentifier(group.MossItemNumber, group.MossItemGroup)),
            Is.EquivalentTo(new[]
            {
                MossMerchantItemConstants.MossSwordMaceSpear,
                MossMerchantItemConstants.MossStaff,
                MossMerchantItemConstants.MossBowCrossbow,
                MossMerchantItemConstants.MossScepter,
                MossMerchantItemConstants.MossStick,
            }));
    }

    /// <summary>
    /// Tests that the fixed rare rewards of the moss items have their canonical names.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task RareRewardsHaveCanonicalNamesAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        var expected = new (ItemIdentifier Item, string Name)[]
        {
            (MossMerchantItemConstants.Brova, "Brova"),
            (MossMerchantItemConstants.ChromaticStaff, "Chromatic Staff"),
            (MossMerchantItemConstants.AileenBow, "Aileen Bow"),
            (MossMerchantItemConstants.StrikerScepter, "Striker Scepter"),
            (MossMerchantItemConstants.RavenStick, "Raven Stick"),
        };

        foreach (var (identifier, name) in expected)
        {
            var item = gameConfiguration.Items.Single(i => i.Group == identifier.Group && i.Number == identifier.Number);
            Assert.That(item.Name.ValueInNeutralLanguage, Is.EqualTo(name), $"{identifier.Group},{identifier.Number}");
        }
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateSeason6ConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
