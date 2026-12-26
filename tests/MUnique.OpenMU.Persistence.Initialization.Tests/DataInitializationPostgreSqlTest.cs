// <copyright file="DataInitializationPostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Tests.PostgreSql;

/// <summary>
/// Tests the initial data of all game versions, and the configuration updates on it, with a PostgreSQL database.
/// See <see cref="PostgreSqlTestDatabase"/> for how to run it.
/// </summary>
[TestFixture("0.75", true)]
[TestFixture("0.95d", true)]
[TestFixture("0.97k", false)]
[TestFixture("season6", true)]
[NonParallelizable]
internal class DataInitializationPostgreSqlTest
{
    /// <summary>
    /// The updates which change a new database or fail on it. That's harmless for a new database, because the updates
    /// are only marked as installed there. They were made before this test existed: most of them add objects which a new
    /// database already has, or set values which a later update sets again.
    /// Don't add new updates here: the initial data has to contain the changes of an update, and an update must be
    /// able to run twice (see the coding rules).
    /// </summary>
    private static readonly HashSet<Type> KnownExceptions =
    [
        typeof(AddAreaSkillSettingsUpdatePlugIn),
        typeof(AddAreaSkillSettingsUpdatePlugIn075),
        typeof(AddAreaSkillSettingsUpdatePlugIn095d),
        typeof(AddCrestOfMonarchDropGroupUpdateSeason6),
        typeof(AddCrystalSwordIceChanceUpdatePlugIn075),
        typeof(AddCrystalSwordIceChanceUpdatePlugIn095D),
        typeof(AddCrystalSwordIceChanceUpdatePlugInSeasonSix),
        typeof(AddDragonSlasherShieldDamagePlugIn),
        typeof(AddGuardsDataPlugIn),
        typeof(AddHitShockSettingsPlugIn075),
        typeof(AddHitShockSettingsPlugIn095D),
        typeof(AddHitShockSettingsPlugInSeason6),
        typeof(AddKalimaPlugIn),
        typeof(AddMaximumAllianceSizeUpdatePlugInSeason6),
        typeof(AddMovementSpeedAttributesPlugIn075),
        typeof(AddMovementSpeedAttributesPlugIn095D),
        typeof(AddMovementSpeedAttributesPlugInSeason6),
        typeof(AddPointsPerResetAttributePlugIn),
        typeof(AddShieldRatioAttributesPlugIn),
        typeof(AddSummonerBuffSkillsPlugIn),
        typeof(FinishDarkKnightMasterTreePlugIn075),
        typeof(FinishDarkKnightMasterTreePlugIn095D),
        typeof(FinishDarkKnightMasterTreePlugInSeason6),
        typeof(FinishDarkLordMasterTreePlugIn),
        typeof(FinishDarkWizardMasterTreePlugIn),
        typeof(FinishElfMasterTreePlugIn),
        typeof(FinishRageFighterMasterTreePlugIn),
        typeof(FinishSummonerMasterTreePlugIn),
        typeof(FixAttackSpeedCalculationUpdate),
        typeof(FixChaosMixesPlugIn095D),
        typeof(FixCharStatsForceWavePlugInSeason6),
        typeof(FixDamageAbsorbItemsUpdatePlugIn),
        typeof(FixDamageCalcsPlugIn075),
        typeof(FixDamageCalcsPlugIn095D),
        typeof(FixDamageCalcsPlugInSeason6),
        typeof(FixDefenseCalcsPlugIn075),
        typeof(FixDefenseCalcsPlugIn095D),
        typeof(FixDefenseCalcsPlugInSeason6),
        typeof(FixEventItemsDropFromMonstersUpdatePlugIn095d),
        typeof(FixEventItemsDropFromMonstersUpdatePlugInSeason6),
        typeof(FixHorseFenrirOptionsSoulBarrierPlugIn),
        typeof(FixItemOptionsAndAttackSpeedPlugIn075),
        typeof(FixJeweleryPetsDamageCalcsPlugIn075),
        typeof(FixJeweleryPetsDamageCalcsPlugIn095D),
        typeof(FixLifeSwellEffectUpdatePlugIn),
        typeof(FixRageFighterMultipleHitSkillsPlugIn),
        typeof(FixSkillMultipliersPlugIn),
        typeof(FixSummonerCurseSkillsPlugIn),
        typeof(FixWeaponRisePercentagePlugIn075),
        typeof(FixWeaponRisePercentagePlugIn095D),
        typeof(FixWeaponRisePercentagePlugInSeason6),
        typeof(FixWingsDmgRatesUpdatePlugIn075),
        typeof(FixWingsDmgRatesUpdatePlugIn095D),
        typeof(FixWingsDmgRatesUpdatePlugInSeason6),
        typeof(ItemDurabilityRefactorPlugIn075),
        typeof(ItemDurabilityRefactorPlugIn095D),
        typeof(ItemDurabilityRefactorPlugInSeason6),
        typeof(RegenerationsRefactorPlugIn075),
        typeof(RegenerationsRefactorPlugIn095D),
        typeof(RegenerationsRefactorPlugInSeason6),
        typeof(ScopeExtraProjectilesPlugIn),
        typeof(SpawnFixesUpdatePlugIn),
        typeof(UpdatePotionConsumeHandlerConfigurationsPlugIn075),
        typeof(UpdatePotionConsumeHandlerConfigurationsPlugIn095D),
        typeof(UpdatePotionConsumeHandlerConfigurationsPlugInSeason6),
        typeof(UpdateWingAndPetHitTollsPlugIn075),
        typeof(UpdateWingAndPetHitTollsPlugIn095D),
        typeof(UpdateWingAndPetHitTollsPlugInSeasonSix),
    ];

    private readonly string _initializationKey;
    private readonly bool _hasUpdates;
    private PostgreSqlTestDatabase? _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="DataInitializationPostgreSqlTest"/> class.
    /// </summary>
    /// <param name="initializationKey">The key of the data initialization.</param>
    /// <param name="hasUpdates">If set to <c>true</c>, there are configuration updates for the data initialization.
    /// A new one, like 0.97k, doesn't have any yet.</param>
    public DataInitializationPostgreSqlTest(string initializationKey, bool hasUpdates)
    {
        this._initializationKey = initializationKey;
        this._hasUpdates = hasUpdates;
    }

    /// <summary>
    /// Creates the database with the initial data.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        this._database = await PostgreSqlTestDatabase.CreateAsync().ConfigureAwait(false);
        await this.CreateInitialDataAsync(CreateContextProvider()).ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the database.
    /// </summary>
    [OneTimeTearDown]
    public async Task DropDatabaseAsync()
    {
        if (this._database is { } database)
        {
            await database.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that the configuration and the test accounts are loaded with the same values as they were created.
    /// </summary>
    [Test]
    public async Task DataIsLoadedAsCreatedAsync()
    {
        var expectedProvider = new InMemoryPersistenceContextProvider();
        await this.CreateInitialDataAsync(expectedProvider).ConfigureAwait(false);
        var actualProvider = CreateContextProvider();
        var expected = await LoadConfigurationAsync(expectedProvider).ConfigureAwait(false);
        var actual = await LoadConfigurationAsync(actualProvider).ConfigureAwait(false);

        Assert.That(DataModelDescription.GetDifferences(DataModelDescription.Describe(expected), DataModelDescription.Describe(actual)), Is.Empty);

        using var expectedContext = expectedProvider.CreateNewPlayerContext(expected);
        using var actualContext = actualProvider.CreateNewPlayerContext(actual);
        var accounts = (await expectedContext.GetAccountsOrderedByLoginNameAsync(0, int.MaxValue).ConfigureAwait(false)).ToList();
        Assert.That(accounts, Is.Not.Empty);
        foreach (var loginName in accounts.Select(account => account.LoginName))
        {
            // The password of the test accounts is the login name.
            var expectedAccount = await expectedContext.GetAccountByLoginNameAsync(loginName, loginName).ConfigureAwait(false);
            var actualAccount = await actualContext.GetAccountByLoginNameAsync(loginName, loginName).ConfigureAwait(false);

            Assert.That(expectedAccount, Is.Not.Null, loginName);
            Assert.That(actualAccount, Is.Not.Null, loginName);
            Assert.That(DataModelDescription.GetDifferences(DataModelDescription.Describe(expectedAccount!), DataModelDescription.Describe(actualAccount!)), Is.Empty, loginName);
        }
    }

    /// <summary>
    /// Tests that the updates change nothing on a new database: its initial data contains their changes already,
    /// and an update which runs again must not add or change anything.
    /// </summary>
    [Test]
    public async Task UpdatesChangeNothingAsync()
    {
        var contextProvider = CreateContextProvider();
        var problems = new List<string>();
        var context = contextProvider.CreateNewContext();
        try
        {
            var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var updates = this.GetUpdates();
            if (this._hasUpdates)
            {
                Assert.That(updates, Is.Not.Empty);
            }
            foreach (var update in updates.Where(update => !KnownExceptions.Contains(update.GetType())))
            {
                var changes = await ApplyAsync(update, context, configuration).ConfigureAwait(false);
                if (changes.Count == 0)
                {
                    continue;
                }

                problems.Add($"{update.GetType().Name}: {string.Join("; ", changes.Take(5))}");

                // The next update needs the original data again.
                context.Dispose();
                context = contextProvider.CreateNewContext();
                configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            }
        }
        finally
        {
            context.Dispose();
        }

        Assert.That(problems, Is.Empty);
    }

    private static async Task<IReadOnlyList<string>> ApplyAsync(IConfigurationUpdatePlugIn update, IContext context, GameConfiguration configuration)
    {
        try
        {
            await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        }
        catch (InvalidOperationException exception)
        {
            return [exception.Message];
        }

        // The entry of the installed update gets a new date.
        return ((IPendingChangesContext)context).GetPendingChanges()
            .Where(change => change.ObjectType != typeof(ConfigurationUpdate))
            .Select(change => $"{change.Kind} {change.RootName}/{change.ObjectName} {change.Property}: {change.Before} -> {change.After}")
            .ToList();
    }

    private static PersistenceContextProvider CreateContextProvider() => new(new NullLoggerFactory(), null);

    private static async Task<GameConfiguration> LoadConfigurationAsync(IPersistenceContextProvider contextProvider)
    {
        using var context = contextProvider.CreateNewConfigurationContext();
        return (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    private async Task CreateInitialDataAsync(IPersistenceContextProvider contextProvider)
    {
        DataInitializationBase[] initializations =
        [
            new Version075.DataInitialization(contextProvider, new NullLoggerFactory()),
            new Version095d.DataInitialization(contextProvider, new NullLoggerFactory()),
            new Version097k.DataInitialization(contextProvider, new NullLoggerFactory()),
            new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()),
        ];
        var initialization = initializations.Single(candidate => candidate.Key == this._initializationKey);
        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
    }

    private IReadOnlyList<IConfigurationUpdatePlugIn> GetUpdates()
    {
        var plugInManager = new PlugInManager(null, new NullLoggerFactory(), null, null);
        plugInManager.DiscoverAndRegisterPlugInsOf<IConfigurationUpdatePlugIn>();
        var updates = plugInManager.GetStrategyProvider<Guid, IConfigurationUpdatePlugIn>()!.AvailableStrategies
            .Where(update => update.DataInitializationKey == this._initializationKey && update.GetType().Assembly == typeof(UpdatePlugInBase).Assembly)
            .ToList();
        return DataUpdateService.OrderByDependencies(updates, new Dictionary<Guid, int>());
    }
}
