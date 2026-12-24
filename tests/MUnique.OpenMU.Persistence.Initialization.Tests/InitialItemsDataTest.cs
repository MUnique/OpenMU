// <copyright file="InitialItemsDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the default items of the <see cref="InitialItemsPlugIn"/> on new databases, and that the
/// <see cref="MoveInitialItemsToConfigurationPlugInBase"/> updates bring existing databases to the same state.
/// </summary>
[TestFixture]
internal class InitialItemsDataTest
{
    private static readonly Guid SmallAxePlugIn = new("2377C222-4418-4F17-8388-1F8825E6243C");

    /// <summary>
    /// The type ids of the removed plug-ins, which are still in existing databases.
    /// </summary>
    private static readonly Guid[] RemovedPlugIns =
    [
        SmallAxePlugIn,
        new("71B6EB8D-E676-4B22-9E7E-15C7C3969852"),
        new("9EF17296-0436-4059-BC4E-0A71967F36EC"),
        new("3D2790E3-B757-46FD-8618-2441B7E9E2B3"),
        new("74FC7D85-7AA0-4437-88BA-CE008FD31745"),
        new("BAC120D0-D981-4EBB-8F5A-0EC19434AF16"),
        new("CD60BD4A-2BD5-4E36-95D0-EDB6B94CDDD8"),
        new("19B0BB9D-32C9-4DBC-BD95-41801D078962"),
        new("BF9A7B67-9404-4E86-B1A4-77B96C19F55C"),
    ];

    // Class number (* for all): group/number+level @slot xdurability
    private static readonly string[] ItemsOf075 = ["4: 1/0+0 @0 x0", "8: 4/15+0 @0 x255", "8: 4/0+0 @1 x0"];

    private static readonly string[] ItemsOf095d = [.. ItemsOf075, "12: 0/1+0 @0 x0", "12: 6/0+0 @1 x0"];

    private static readonly string[] ItemsOfSeason6 = [.. ItemsOf095d, "16: 0/1+0 @0 x0", "16: 6/0+0 @1 x0", "*: 13/20+1 @12 x0", "*: 13/20+2 @13 x0"];

    /// <summary>
    /// Tests that a new database contains the default items which exist in its version.
    /// </summary>
    /// <param name="version">The version of the data.</param>
    [TestCase("075")]
    [TestCase("095d")]
    [TestCase("season6")]
    public async Task NewDatabaseContainsDefaultItemsAsync(string version)
    {
        var (contextProvider, context, gameConfiguration) = await CreateAsync(version).ConfigureAwait(false);
        using var _ = context;

        Assert.That(await DescribeAsync(contextProvider, gameConfiguration).ConfigureAwait(false), Is.EqualTo(ExpectedItems(version)));
        Assert.That(GetPlugInConfiguration(gameConfiguration).IsActive, Is.True);
    }

    /// <summary>
    /// Tests that the plug-in adds all items which are configured for a class, so that none is skipped as invalid.
    /// </summary>
    /// <param name="classNumber">The number of the character class.</param>
    /// <param name="expectedCount">The expected number of items.</param>
    [TestCase(0, 2)]
    [TestCase(4, 3)]
    [TestCase(8, 4)]
    [TestCase(12, 4)]
    [TestCase(16, 4)]
    public async Task NewCharacterGetsDefaultItemsAsync(byte classNumber, int expectedCount)
    {
        var (contextProvider, context, gameConfiguration) = await CreateAsync("season6").ConfigureAwait(false);
        using var _ = context;
        var plugIn = new InitialItemsPlugIn { Configuration = await LoadAsync(contextProvider, gameConfiguration).ConfigureAwait(false) };
        var character = context.CreateNew<Character>();
        character.CharacterClass = gameConfiguration.CharacterClasses.Single(c => c.Number == classNumber);
        character.Inventory = context.CreateNew<ItemStorage>();

        plugIn.CharacterCreated(context.CreateNew<Account>(), character, context, gameConfiguration, NullLogger.Instance);

        Assert.That(character.Inventory.Items, Has.Count.EqualTo(expectedCount));
        Assert.That(character.Inventory.Items.Select(i => i.Durability), Has.All.GreaterThan(0));
    }

    /// <summary>
    /// Tests that the update brings a database with the old plug-ins to the state of a new one,
    /// and that applying it twice doesn't change the result.
    /// </summary>
    /// <param name="version">The version of the data.</param>
    /// <param name="hasOldConfigurations">If set to <c>true</c>, the database has configurations of the old plug-ins. Without them, they were active.</param>
    [TestCase("075", true)]
    [TestCase("095d", true)]
    [TestCase("season6", true)]
    [TestCase("season6", false)]
    public async Task UpdatedEqualsNewAsync(string version, bool hasOldConfigurations)
    {
        var (contextProvider, context, gameConfiguration) = await CreateAsync(version).ConfigureAwait(false);
        using var _ = context;
        await RevertAsync(context, gameConfiguration, hasOldConfigurations).ConfigureAwait(false);

        for (var i = 0; i < 2; i++)
        {
            await CreateUpdate(version).ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

            Assert.That(await DescribeAsync(contextProvider, gameConfiguration).ConfigureAwait(false), Is.EqualTo(ExpectedItems(version)));
            Assert.That(GetPlugInConfiguration(gameConfiguration).IsActive, Is.True);
            Assert.That(gameConfiguration.PlugInConfigurations.Select(c => c.TypeId).Intersect(RemovedPlugIns), Is.Empty);
        }
    }

    /// <summary>
    /// Tests that the update doesn't add the item of a deactivated plug-in.
    /// </summary>
    [Test]
    public async Task ItemOfDeactivatedPlugInIsNotAddedAsync()
    {
        var (contextProvider, context, gameConfiguration) = await CreateAsync("season6").ConfigureAwait(false);
        using var _ = context;
        await RevertAsync(context, gameConfiguration, true).ConfigureAwait(false);
        gameConfiguration.PlugInConfigurations.Single(c => c.TypeId == SmallAxePlugIn).IsActive = false;

        await CreateUpdate("season6").ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(await DescribeAsync(contextProvider, gameConfiguration).ConfigureAwait(false), Is.EqualTo(ItemsOfSeason6.Skip(1)));
        Assert.That(gameConfiguration.PlugInConfigurations.Any(c => c.TypeId == SmallAxePlugIn), Is.False);
    }

    /// <summary>
    /// Tests that the update keeps the items which are already configured, and the activation of the plug-in.
    /// </summary>
    [Test]
    public async Task ConfiguredItemsAreKeptAsync()
    {
        var (contextProvider, context, gameConfiguration) = await CreateAsync("season6").ConfigureAwait(false);
        using var _ = context;
        var configuration = GetPlugInConfiguration(gameConfiguration);
        await RevertAsync(context, gameConfiguration, true).ConfigureAwait(false);
        var configured = new InitialItemsConfiguration();
        configured.Items.Add(new InitialItem
        {
            CharacterClass = gameConfiguration.CharacterClasses.Single(c => c.Number == 0),
            Item = gameConfiguration.Items.Single(i => i.Group == 14 && i.Number == 3),
            Durability = 7,
        });
        configuration.SetConfiguration(configured, await CreateReferenceHandlerAsync(contextProvider, gameConfiguration).ConfigureAwait(false));
        configuration.IsActive = false;
        gameConfiguration.PlugInConfigurations.Add(configuration);

        await CreateUpdate("season6").ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(await DescribeAsync(contextProvider, gameConfiguration).ConfigureAwait(false), Is.EqualTo(ItemsOfSeason6.Prepend("0: 14/3+0 @ x7")));
        Assert.That(GetPlugInConfiguration(gameConfiguration).IsActive, Is.False);
    }

    private static string[] ExpectedItems(string version) => version switch
    {
        "075" => ItemsOf075,
        "095d" => ItemsOf095d,
        _ => ItemsOfSeason6,
    };

    private static UpdatePlugInBase CreateUpdate(string version) => version switch
    {
        "075" => new MoveInitialItemsToConfigurationPlugIn075(),
        "095d" => new MoveInitialItemsToConfigurationPlugIn095D(),
        _ => new MoveInitialItemsToConfigurationPlugInSeason6(),
    };

    private static PlugInConfiguration GetPlugInConfiguration(GameConfiguration gameConfiguration)
        => gameConfiguration.PlugInConfigurations.Single(c => c.TypeId == typeof(InitialItemsPlugIn).GUID);

    /// <summary>
    /// Brings the database to the state before the update: without the new plug-in, and with the old ones.
    /// </summary>
    private static async Task RevertAsync(IContext context, GameConfiguration gameConfiguration, bool addOldConfigurations)
    {
        gameConfiguration.PlugInConfigurations.Remove(GetPlugInConfiguration(gameConfiguration));

        var updateKeys = new[] { "075", "095d", "season6" }.Select(version => CreateUpdate(version).Key).ToList();
        foreach (var entry in (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Where(e => updateKeys.Contains(e.Key)).ToList())
        {
            await context.DeleteAsync(entry).ConfigureAwait(false);
        }

        foreach (var typeId in addOldConfigurations ? RemovedPlugIns : [])
        {
            var configuration = context.CreateNew<PlugInConfiguration>();
            configuration.TypeId = typeId;
            configuration.IsActive = true;
            gameConfiguration.PlugInConfigurations.Add(configuration);
        }
    }

    private static async Task<ByDataSourceReferenceHandler> CreateReferenceHandlerAsync(IPersistenceContextProvider contextProvider, GameConfiguration gameConfiguration)
    {
        var dataSource = new GameConfigurationDataSource(new NullLogger<GameConfigurationDataSource>(), contextProvider);
        await dataSource.GetOwnerAsync(gameConfiguration.GetId()).ConfigureAwait(false);
        return new ByDataSourceReferenceHandler(dataSource);
    }

    private static async Task<InitialItemsConfiguration> LoadAsync(IPersistenceContextProvider contextProvider, GameConfiguration gameConfiguration)
    {
        var referenceHandler = await CreateReferenceHandlerAsync(contextProvider, gameConfiguration).ConfigureAwait(false);
        return GetPlugInConfiguration(gameConfiguration).GetConfiguration<InitialItemsConfiguration>(referenceHandler)!;
    }

    private static async Task<string[]> DescribeAsync(IPersistenceContextProvider contextProvider, GameConfiguration gameConfiguration)
    {
        var configuration = await LoadAsync(contextProvider, gameConfiguration).ConfigureAwait(false);
        return configuration.Items
            .Select(i => $"{i.CharacterClass?.Number.ToString() ?? "*"}: {i.Item?.Group}/{i.Item?.Number}+{i.Level} @{i.ItemSlot} x{i.Durability}")
            .ToArray();
    }

    private static async Task<(IPersistenceContextProvider ContextProvider, IContext Context, GameConfiguration GameConfiguration)> CreateAsync(string version)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        DataInitializationBase dataInitialization = version switch
        {
            "075" => new Version075.DataInitialization(contextProvider, new NullLoggerFactory()),
            "095d" => new Version095d.DataInitialization(contextProvider, new NullLoggerFactory()),
            _ => new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()),
        };
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (contextProvider, context, gameConfiguration);
    }
}
