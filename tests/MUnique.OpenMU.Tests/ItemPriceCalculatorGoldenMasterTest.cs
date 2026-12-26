// <copyright file="ItemPriceCalculatorGoldenMasterTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Initialization;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;
using EntityFramework = MUnique.OpenMU.Persistence.EntityFramework;

/// <summary>
/// Compares the prices of the <see cref="ItemPriceCalculator"/> with the ones of the <see cref="LegacyItemPriceCalculator"/>,
/// for every item of the initialized configurations, every item level and the combinations of options which the item can have.
/// </summary>
/// <remarks>
/// This proves that moving the price rules from the code into the configuration didn't change any price.
/// </remarks>
[TestFixture]
public class ItemPriceCalculatorGoldenMasterTest
{
    private const int MaximumReportedDifferences = 50;

    private static readonly byte[] OptionLevels = [1, 2, 3, 4];

    /// <summary>
    /// The price definitions which were added on purpose after the price rules became configuration data, so the
    /// prices of their items differ from the <see cref="LegacyItemPriceCalculator"/>, which mustn't be changed: the items
    /// which are rented in the cash shop got the small fixed prices which the client shows, for which they are sold once
    /// they expired. Before, they were priced like accessories. The <c>ItemFormulasEqualTodayTest</c> of the
    /// initialization tests covers their prices.
    /// </summary>
    private static readonly HashSet<string> ChangedOnPurpose = ["Rental items", "Rental items (Skeleton)", "Small wings and capes"];

    /// <summary>
    /// Tests that all prices of all items of the specified version are the same as before.
    /// </summary>
    /// <param name="version">The version of the data initialization.</param>
    /// <returns>The task.</returns>
    [TestCase("075")]
    [TestCase("095d")]
    [TestCase("Season6")]
    public async Task PricesAreUnchangedAsync(string version)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        DataInitializationBase initialization = version switch
        {
            "075" => new MUnique.OpenMU.Persistence.Initialization.Version075.DataInitialization(contextProvider, NullLoggerFactory.Instance),
            "095d" => new MUnique.OpenMU.Persistence.Initialization.Version095d.DataInitialization(contextProvider, NullLoggerFactory.Instance),
            _ => new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, NullLoggerFactory.Instance),
        };
        await initialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();

        AssertPricesAreUnchanged(gameConfiguration);
    }

    /// <summary>
    /// Tests that all prices of all items of the season 6 configuration are the same as before, when the configuration is
    /// loaded from a PostgreSQL database like the game servers load it. This covers the compiled model and the generated
    /// game configuration loader. The prices are compared for a new database, and for an existing database which gets the
    /// price definitions by the update plugin.
    /// </summary>
    /// <returns>The task.</returns>
    /// <remarks>
    /// The database is created again, see <see cref="EntityFramework.PersistenceContextProvider.ReCreateDatabaseAsync"/>.
    /// </remarks>
    [Test]
    [Ignore("This is not a real test which should run automatically. It requires a database.")]
    public async Task PricesAreUnchangedWhenLoadedFromDatabaseAsync()
    {
        // Like at the startup of the server.
        JsonConverterRegistry.RegisterConverter(new LocalizedStringJsonConverter());
        JsonConverterRegistry.RegisterConverter(new EntityFramework.Json.BinaryAsHexJsonConverter());
        var contextProvider = new EntityFramework.PersistenceContextProvider(NullLoggerFactory.Instance, null);
        using var databaseRecreation = await contextProvider.ReCreateDatabaseAsync().ConfigureAwait(false);
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, NullLoggerFactory.Instance).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        AssertPricesAreUnchanged(await LoadConfigurationAsync().ConfigureAwait(false));

        // Simulate a database which was created before the item price definitions existed.
        await using (var entityContext = new EntityFramework.EntityDataContext())
        {
            await entityContext.Database.ExecuteSqlRawAsync("""
                update config."ItemDefinition" set "PriceDefinitionId" = null;
                delete from config."ItemLevelPrice";
                delete from config."ItemPriceDefinition";
                """).ConfigureAwait(false);
        }

        Assert.That((await LoadConfigurationAsync().ConfigureAwait(false)).ItemPriceDefinitions, Is.Empty);
        using (var context = new EntityFramework.PersistenceContextProvider(NullLoggerFactory.Instance, null).CreateNewContext())
        {
            var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            await new AddItemPriceDefinitionsPlugInSeason6().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        AssertPricesAreUnchanged(await LoadConfigurationAsync().ConfigureAwait(false));
    }

    private static async Task<GameConfiguration> LoadConfigurationAsync()
    {
        // A new provider, so that the configuration isn't taken from the cache of a previous load.
        using var context = new EntityFramework.PersistenceContextProvider(NullLoggerFactory.Instance, null).CreateNewConfigurationContext();
        return (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    private static void AssertPricesAreUnchanged(GameConfiguration gameConfiguration)
    {
        Assert.That(gameConfiguration.ItemPriceDefinitions, Is.Not.Empty);
        var calculator = new ItemPriceCalculator(gameConfiguration);
        var legacyCalculator = new LegacyItemPriceCalculator();
        var differences = new List<string>();
        var comparedItems = 0;
        foreach (var definition in gameConfiguration.Items.OrderBy(d => d.Group).ThenBy(d => d.Number))
        {
            if (definition.PriceDefinition?.Name.ValueInNeutralLanguage is { } priceName && ChangedOnPurpose.Contains(priceName))
            {
                continue;
            }

            foreach (var item in CreateItems(definition))
            {
                comparedItems++;
                Compare(item, "unrounded buying", calculator.CalculateBuyingPrice, LegacyItemPriceCalculator.CalculateBuyingPrice, differences);
                Compare(item, "buying", calculator.CalculateFinalBuyingPrice, legacyCalculator.CalculateFinalBuyingPrice, differences);
                Compare(item, "old buying", calculator.CalculateFinalOldBuyingPrice, legacyCalculator.CalculateFinalOldBuyingPrice, differences);
                Compare(item, "selling", i => calculator.CalculateSellingPrice(i, i.Durability()), i => legacyCalculator.CalculateSellingPrice(i, i.Durability()), differences);
                Compare(item, "repair", i => calculator.CalculateRepairPrice(i, true), i => legacyCalculator.CalculateRepairPrice(i, true), differences);
                Compare(item, "repair without npc", i => calculator.CalculateRepairPrice(i, false), i => legacyCalculator.CalculateRepairPrice(i, false), differences);
            }
        }

        Assert.That(comparedItems, Is.GreaterThan(gameConfiguration.Items.Count));
        Assert.That(differences, Is.Empty, $"{differences.Count} differences, the first ones:{Environment.NewLine}{string.Join(Environment.NewLine, differences.Take(MaximumReportedDifferences))}");
    }

    private static void Compare(Item item, string priceName, Func<Item, long> calculate, Func<Item, long> calculateLegacy, List<string> differences)
    {
        var price = calculate(item);
        var legacyPrice = calculateLegacy(item);
        if (price != legacyPrice)
        {
            differences.Add($"{item.Definition} ({item.Definition!.Group}, {item.Definition.Number}) +{item.Level}, durability {item.Durability}, skill {item.HasSkill}, options [{string.Join(", ", item.ItemOptions.Select(o => $"{o.ItemOption?.OptionType?.Name} {o.ItemOption?.PowerUpDefinition?.TargetAttribute?.Designation} {o.Level}"))}]: {priceName} {price} instead of {legacyPrice}");
        }
    }

    private static IEnumerable<Item> CreateItems(ItemDefinition definition)
    {
        var possibleOptions = definition.PossibleItemOptions.SelectMany(o => o.PossibleOptions).ToList();
        var luck = possibleOptions.FirstOrDefault(o => o.OptionType == ItemOptionTypes.Luck);
        var normalOptions = possibleOptions.Where(o => o.OptionType == ItemOptionTypes.Option).ToList();
        var excellentOptions = possibleOptions.Where(o => o.OptionType == ItemOptionTypes.Excellent).Take(2).ToList();
        var wingOptions = possibleOptions.Where(o => o.OptionType == ItemOptionTypes.Wing).Take(2).ToList();
        var guardianOption = possibleOptions.FirstOrDefault(o => o.OptionType == ItemOptionTypes.GuardianOption);
        var hasSkill = definition.Skill is not null;

        var optionCombinations = new List<(bool Skill, List<(IncreasableItemOption Option, byte Level)> Options)>
        {
            (false, []),
        };

        if (hasSkill)
        {
            optionCombinations.Add((true, []));
        }

        if (luck is not null)
        {
            optionCombinations.Add((false, [(luck, 0)]));
        }

        foreach (var normalOption in normalOptions)
        {
            optionCombinations.AddRange(OptionLevels.Select(level => (false, new List<(IncreasableItemOption, byte)> { (normalOption, level) })));
        }

        for (int count = 1; count <= excellentOptions.Count; count++)
        {
            optionCombinations.Add((false, excellentOptions.Take(count).Select(o => (o, (byte)0)).ToList()));
        }

        for (int count = 1; count <= wingOptions.Count; count++)
        {
            optionCombinations.Add((false, wingOptions.Take(count).Select(o => (o, (byte)0)).ToList()));
        }

        if (guardianOption is not null)
        {
            optionCombinations.Add((false, [(guardianOption, 0)]));
        }

        var allOptions = new List<(IncreasableItemOption, byte)>();
        if (luck is not null)
        {
            allOptions.Add((luck, 0));
        }

        if (normalOptions.FirstOrDefault() is { } firstNormalOption)
        {
            allOptions.Add((firstNormalOption, OptionLevels[^1]));
        }

        allOptions.AddRange(excellentOptions.Select(o => (o, (byte)0)));
        allOptions.AddRange(wingOptions.Select(o => (o, (byte)0)));
        if (guardianOption is not null)
        {
            allOptions.Add((guardianOption, 0));
        }

        optionCombinations.Add((hasSkill, allOptions));

        for (byte level = 0; level <= definition.MaximumItemLevel; level++)
        {
            foreach (var (skill, options) in optionCombinations)
            {
                var item = CreateItem(definition, level, skill, options);
                var maximumDurability = Math.Max(item.GetMaximumDurabilityOfOnePiece(), definition.Durability);
                foreach (var durability in new[] { maximumDurability, maximumDurability / 2, 1, 0 }.Distinct())
                {
                    var itemWithDurability = CreateItem(definition, level, skill, options);
                    itemWithDurability.Durability = durability;
                    yield return itemWithDurability;
                }
            }
        }
    }

    private static Item CreateItem(ItemDefinition definition, byte level, bool skill, List<(IncreasableItemOption Option, byte Level)> options)
    {
        var item = new BasicModel.Item();
        item.Definition = definition;
        item.Level = level;
        item.HasSkill = skill;
        foreach (var (option, optionLevel) in options)
        {
            var link = new BasicModel.ItemOptionLink();
            link.ItemOption = option;
            link.Level = optionLevel;
            item.ItemOptions.Add(link);
        }

        return item;
    }
}
