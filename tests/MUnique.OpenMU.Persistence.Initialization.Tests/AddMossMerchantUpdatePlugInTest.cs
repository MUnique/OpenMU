// <copyright file="AddMossMerchantUpdatePlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the <see cref="AddMossMerchantUpdatePlugIn"/> brings an existing Season 6 database
/// to the state of a new one, without touching customizations of an administrator.
/// </summary>
[TestFixture]
internal class AddMossMerchantUpdatePlugInTest
{
    private const short MossMerchantNumber = 492;

    private const string CustomName = "My gambling item";

    private static readonly ItemIdentifier[] ShopItems =
    [
        MossMerchantItemConstants.MossSwordMaceSpear,
        MossMerchantItemConstants.MossStaff,
        MossMerchantItemConstants.MossBowCrossbow,
        MossMerchantItemConstants.MossScepter,
        MossMerchantItemConstants.MossStick,
    ];

    /// <summary>
    /// Tests that the update is mandatory, belongs to Season 6 and doesn't claim to be from the future.
    /// </summary>
    [Test]
    public void UpdateMetadataFollowsConventions()
    {
        var update = new AddMossMerchantUpdatePlugIn();

        Assert.That(update.DataInitializationKey, Is.EqualTo(VersionSeasonSix.DataInitialization.Id));
        Assert.That(update.IsMandatory, Is.True);
        Assert.That(update.RunsOnNewDatabase, Is.False);
        Assert.That(update.CreatedAt, Is.LessThanOrEqualTo(DateTime.UtcNow));
    }

    /// <summary>
    /// Tests that an existing database which has the merchant, but no moss data, gets items, store, window and a spawn
    /// which is controlled by the Moss Merchant plug-in.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ExistingDatabaseGetsItemsStoreWindowAndScheduledSpawnAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var merchant = GetMerchant(gameConfiguration);
        Assert.That(merchant.NpcWindow, Is.EqualTo(NpcWindow.MossMerchant));
        Assert.That(merchant.MerchantStore, Is.Not.Null);
        Assert.That(
            merchant.MerchantStore!.Items.Select(item => new ItemIdentifier(item.Definition!.Number, item.Definition.Group)),
            Is.EquivalentTo(ShopItems));
        Assert.That(GetShopItems(gameConfiguration), Has.Count.EqualTo(ShopItems.Length));
        Assert.That(GetSpawns(gameConfiguration).Select(spawn => spawn.SpawnTrigger), Has.All.EqualTo(SpawnTrigger.ManuallyForEvent));
    }

    /// <summary>
    /// Tests that the obsolete names of the rare rewards are replaced by the canonical names.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ObsoleteRewardNamesAreCorrectedAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        GetItem(gameConfiguration, MossMerchantItemConstants.Brova).Name = "Beuroba";
        GetItem(gameConfiguration, MossMerchantItemConstants.AileenBow).Name = "Air Lyn Bow";
        GetItem(gameConfiguration, MossMerchantItemConstants.StrikerScepter).Name = "Stryker Scepter";

        await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetItem(gameConfiguration, MossMerchantItemConstants.Brova).Name.ValueInNeutralLanguage, Is.EqualTo("Brova"));
        Assert.That(GetItem(gameConfiguration, MossMerchantItemConstants.AileenBow).Name.ValueInNeutralLanguage, Is.EqualTo("Aileen Bow"));
        Assert.That(GetItem(gameConfiguration, MossMerchantItemConstants.StrikerScepter).Name.ValueInNeutralLanguage, Is.EqualTo("Striker Scepter"));
    }

    /// <summary>
    /// Tests that a corrected reward name has the translations of the resource.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task CorrectedRewardNameHasTranslationsAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        GetItem(gameConfiguration, MossMerchantItemConstants.Brova).Name = "Beuroba";
        var expected = LocalizedString.FromResource(() => ItemNames.Beuroba);

        await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var name = GetItem(gameConfiguration, MossMerchantItemConstants.Brova).Name;
        Assert.That(name, Is.EqualTo(expected));
        foreach (var culture in new[] { new CultureInfo("de"), new CultureInfo("zh-CN") })
        {
            Assert.That(name.GetOwnTranslation(culture), Is.EqualTo(expected.GetOwnTranslation(culture)), culture.Name);
        }
    }

    /// <summary>
    /// Tests that existing shop items keep their names, whatever they are.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ExistingShopItemNamesAreNeverChangedAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        gameConfiguration.Items.Add(CreateShopItem(context, MossMerchantItemConstants.MossSwordMaceSpear, "Sword/Mace/Spear"));
        gameConfiguration.Items.Add(CreateShopItem(context, MossMerchantItemConstants.MossBowCrossbow, CustomName));

        await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetItem(gameConfiguration, MossMerchantItemConstants.MossSwordMaceSpear).Name.ValueInNeutralLanguage, Is.EqualTo("Sword/Mace/Spear"));
        Assert.That(GetItem(gameConfiguration, MossMerchantItemConstants.MossBowCrossbow).Name.ValueInNeutralLanguage, Is.EqualTo(CustomName));
    }

    /// <summary>
    /// Tests that names which were changed by an administrator are kept.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task CustomNamesAreKeptAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        gameConfiguration.Items.Add(CreateShopItem(context, MossMerchantItemConstants.MossStaff, CustomName));
        GetItem(gameConfiguration, MossMerchantItemConstants.Brova).Name = CustomName;

        await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetItem(gameConfiguration, MossMerchantItemConstants.MossStaff).Name.ValueInNeutralLanguage, Is.EqualTo(CustomName));
        Assert.That(GetItem(gameConfiguration, MossMerchantItemConstants.Brova).Name.ValueInNeutralLanguage, Is.EqualTo(CustomName));
    }

    /// <summary>
    /// Tests that an existing store is not replaced.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task CustomStoreIsKeptAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var customStore = context.CreateNew<ItemStorage>();
        GetMerchant(gameConfiguration).MerchantStore = customStore;

        await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetMerchant(gameConfiguration).MerchantStore, Is.SameAs(customStore));
        Assert.That(customStore.Items, Is.Empty);
    }

    /// <summary>
    /// Tests that a window which isn't the plain merchant window is kept.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task CustomWindowIsKeptAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        GetMerchant(gameConfiguration).NpcWindow = NpcWindow.Undefined;

        await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetMerchant(gameConfiguration).NpcWindow, Is.EqualTo(NpcWindow.Undefined));
    }

    /// <summary>
    /// Tests that a spawn trigger which isn't the automatic one is kept.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task CustomSpawnTriggerIsKeptAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        foreach (var spawn in GetSpawns(gameConfiguration))
        {
            spawn.SpawnTrigger = SpawnTrigger.OnceAtEventStart;
        }

        await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetSpawns(gameConfiguration).Select(spawn => spawn.SpawnTrigger), Has.All.EqualTo(SpawnTrigger.OnceAtEventStart));
    }

    /// <summary>
    /// Tests that applying the update twice adds and changes nothing the second time.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ApplyingTwiceChangesNothingAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var update = new AddMossMerchantUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        var store = GetMerchant(gameConfiguration).MerchantStore;
        var itemCount = gameConfiguration.Items.Count;
        var names = ShopItems.Select(identifier => GetItem(gameConfiguration, identifier).Name.Value).ToList();

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(GetMerchant(gameConfiguration).MerchantStore, Is.SameAs(store));
        Assert.That(store!.Items, Has.Count.EqualTo(ShopItems.Length));
        Assert.That(gameConfiguration.Items.Count, Is.EqualTo(itemCount));
        Assert.That(GetShopItems(gameConfiguration), Has.Count.EqualTo(ShopItems.Length));
        Assert.That(ShopItems.Select(identifier => GetItem(gameConfiguration, identifier).Name.Value), Is.EqualTo(names));
        Assert.That(GetSpawns(gameConfiguration).Select(spawn => spawn.SpawnTrigger), Has.All.EqualTo(SpawnTrigger.ManuallyForEvent));
    }

    /// <summary>
    /// Tests that a database without the merchant is left alone, apart from the items.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task DatabaseWithoutMerchantIsNotBrokenAsync()
    {
        var (context, gameConfiguration) = await CreateLegacyConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        gameConfiguration.Monsters.Remove(GetMerchant(gameConfiguration));

        Assert.DoesNotThrowAsync(async () => await new AddMossMerchantUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false));
        Assert.That(GetShopItems(gameConfiguration), Has.Count.EqualTo(ShopItems.Length));
    }

    /// <summary>
    /// Creates a Season 6 configuration, and turns it into the state of a database which was created before
    /// the moss merchant existed: no moss items, no store, the plain merchant window and the static spawn.
    /// </summary>
    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateLegacyConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        foreach (var item in GetShopItems(gameConfiguration).ToList())
        {
            gameConfiguration.Items.Remove(item);
        }

        var merchant = GetMerchant(gameConfiguration);
        merchant.MerchantStore = null;
        merchant.NpcWindow = NpcWindow.Merchant;
        foreach (var spawn in GetSpawns(gameConfiguration))
        {
            spawn.SpawnTrigger = SpawnTrigger.Automatic;
        }

        return (context, gameConfiguration);
    }

    private static MonsterDefinition GetMerchant(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Monsters.Single(monster => monster.Number == MossMerchantNumber);
    }

    private static List<MonsterSpawnArea> GetSpawns(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Maps
            .SelectMany(map => map.MonsterSpawns)
            .Where(spawn => spawn.MonsterDefinition?.Number == MossMerchantNumber)
            .ToList();
    }

    private static List<ItemDefinition> GetShopItems(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.Items
            .Where(item => ShopItems.Any(identifier => identifier.Group == item.Group && identifier.Number == item.Number))
            .ToList();
    }

    private static ItemDefinition GetItem(GameConfiguration gameConfiguration, ItemIdentifier identifier)
    {
        return gameConfiguration.Items.Single(item => item.Group == identifier.Group && item.Number == identifier.Number);
    }

    private static ItemDefinition CreateShopItem(IContext context, ItemIdentifier identifier, string name)
    {
        var item = context.CreateNew<ItemDefinition>();
        item.Group = identifier.Group;
        item.Number = identifier.Number!.Value;
        item.Name = name;
        return item;
    }
}
