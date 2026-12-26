// <copyright file="ConfigurationReloadPostgreSqlTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.EntityFramework;

/// <summary>
/// Verifies that the saved configuration can be loaded next to the one which is used by running game servers.
/// </summary>
/// <remarks>
/// Run it alone with OPENMU_TEST_MCP_POSTGRES pointing to an empty disposable PostgreSQL database.
/// </remarks>
[TestFixture]
[Explicit("Requires an empty disposable PostgreSQL database and a separate test process.")]
[NonParallelizable]
public sealed class ConfigurationReloadPostgreSqlTests
{
    private PersistenceContextProvider _provider = null!;
    private GameConfiguration _running = null!;

    /// <summary>Creates the configuration and loads it like a game server.</summary>
    [OneTimeSetUp]
    public async Task CreateConfigurationAsync()
    {
        ConnectionConfigurator.Initialize(new PostgreSqlTestDatabaseSettings(Environment.GetEnvironmentVariable("OPENMU_TEST_MCP_POSTGRES")!));
        await using var schema = new EntityDataContext();
        await schema.GetService<IRelationalDatabaseCreator>().CreateTablesAsync().ConfigureAwait(false);
        using (var setup = new PersistenceContextProvider(NullLoggerFactory.Instance, null).CreateNewContext())
        {
            var configuration = setup.CreateNew<GameConfiguration>();
            configuration.ExperienceRate = 1;
            var monster = setup.CreateNew<MonsterDefinition>();
            configuration.Monsters.Add(monster);
            foreach (var name in new[] { "Changed", "Removed" })
            {
                var group = setup.CreateNew<DropItemGroup>();
                group.Description = name;
                group.Chance = 0.1;
                configuration.DropItemGroups.Add(group);
                monster.DropItemGroups.Add(group);
            }

            await setup.SaveChangesAsync().ConfigureAwait(false);
        }

        PersistenceContextProvider? provider = null;
        var listener = new ConfigurationChangeListener(new Lazy<IPersistenceContextProvider>(() => provider!), Mock.Of<IConfigurationChangePublisher>());
        this._provider = provider = new PersistenceContextProvider(NullLoggerFactory.Instance, listener);
        this._running = await LoadAsync(this._provider).ConfigureAwait(false);
    }

    /// <summary>
    /// Changes which bypass the panel, e.g. by another process, are applied to the drop rules of a running game.
    /// A game server with its own instance of the configuration has them right away, and both get later changes of the panel.
    /// </summary>
    [Test]
    public async Task AppliesSavedConfigurationAsync()
    {
        await SaveAsync(new PersistenceContextProvider(NullLoggerFactory.Instance, null), 5, 0.4, true).ConfigureAwait(false);
        Assert.That(this._running.DropItemGroups.Select(group => group.Chance), Is.EqualTo(new[] { 0.1, 0.1 }));

        var saved = await this._provider.LoadSavedConfigurationAsync(this._running.GetId()).ConfigureAwait(false);
        DropRuleSynchronizer.Synchronize(this._running, saved!);
        this._provider.RefreshConfigurationCaches();

        Assert.That(await LoadAsync(this._provider).ConfigureAwait(false), Is.SameAs(this._running));
        AssertDrops(this._running, 0.4);
        Assert.That(this._running.ExperienceRate, Is.EqualTo(1));

        var independentProvider = this._provider.CreateIndependentProvider();
        var reloaded = await LoadAsync(independentProvider).ConfigureAwait(false);
        Assert.That(reloaded, Is.Not.SameAs(this._running));
        AssertDrops(reloaded, 0.4);
        Assert.That(reloaded.ExperienceRate, Is.EqualTo(5));

        await SaveAsync(this._provider, 5, 0.6, false).ConfigureAwait(false);
        AssertDrops(this._running, 0.6);
        AssertDrops(reloaded, 0.6);

        this._provider.ReleaseIndependentProvider(independentProvider);
        await SaveAsync(this._provider, 5, 0.7, false).ConfigureAwait(false);
        AssertDrops(this._running, 0.7);
        AssertDrops(reloaded, 0.6);
    }

    private static void AssertDrops(GameConfiguration configuration, double chance)
    {
        var group = configuration.DropItemGroups.Single();
        Assert.That((group.Description.ToString(), group.Chance), Is.EqualTo(("Changed", chance)));
        Assert.That(configuration.Monsters.Single().DropItemGroups.Single(), Is.SameAs(group));
    }

    private static async Task<GameConfiguration> LoadAsync(IPersistenceContextProvider provider)
    {
        using var context = provider.CreateNewConfigurationContext();
        return (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    private static async Task SaveAsync(IPersistenceContextProvider provider, float experienceRate, double chance, bool removeSecond)
    {
        // The editing context doesn't use the cached instances, like the one of the panel.
        using var context = provider.CreateNewTypedContext(typeof(GameConfiguration), false);
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        configuration.ExperienceRate = experienceRate;
        configuration.DropItemGroups.Single(group => group.Description == "Changed").Chance = chance;
        if (removeSecond)
        {
            var removed = configuration.DropItemGroups.Single(group => group.Description == "Removed");
            configuration.Monsters.Single().DropItemGroups.Remove(removed);
            configuration.DropItemGroups.Remove(removed);
            await context.DeleteAsync(removed).ConfigureAwait(false);
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
    }
}
