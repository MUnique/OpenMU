// <copyright file="NewDatabaseUpdatesTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the updates on a new database (<see cref="NewDatabaseUpdates"/>): they are marked as installed without
/// being applied.
/// </summary>
[TestFixture]
internal class NewDatabaseUpdatesTest
{
    /// <summary>
    /// An update is marked as installed without being applied.
    /// </summary>
    [Test]
    public async Task UpdateIsOnlyMarkedAsync()
    {
        var (context, gameConfiguration) = CreateContext();
        var update = new InitializedTestUpdatePlugIn();

        await NewDatabaseUpdates.InstallAsync(context, [update]).ConfigureAwait(false);

        Assert.That(gameConfiguration.Items, Is.Empty);
        Assert.That(await InstalledVersionAsync(context, update.Key).ConfigureAwait(false), Is.EqualTo(update.Version));
    }

    /// <summary>
    /// The entry of a marked update describes it as an applied one does: its version, name, description and dates.
    /// </summary>
    [Test]
    public async Task MarkedEntryDescribesTheUpdateAsync()
    {
        var (context, _) = CreateContext();
        var update = new InitializedTestUpdatePlugIn();

        await NewDatabaseUpdates.InstallAsync(context, [update]).ConfigureAwait(false);

        var entry = (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Single(e => e.Key == update.Key);
        Assert.That(entry.Version, Is.EqualTo(update.Version));
        Assert.That(entry.Name.Value, Is.EqualTo(update.Name));
        Assert.That(entry.Description.Value, Is.EqualTo(update.Description));
        Assert.That(entry.CreatedAt, Is.EqualTo(update.CreatedAt));
        Assert.That(entry.UpdatedAt, Is.EqualTo(update.UpdatedAt));
        Assert.That(entry.InstalledAt, Is.Not.Null);
    }

    /// <summary>
    /// Without updates, nothing is installed.
    /// </summary>
    [Test]
    public async Task NoUpdatesInstallNothingAsync()
    {
        var (context, _) = CreateContext();

        await NewDatabaseUpdates.InstallAsync(context, []).ConfigureAwait(false);

        Assert.That(await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false), Is.Empty);
    }

    private static (IContext Context, GameConfiguration GameConfiguration) CreateContext()
    {
        var context = new InMemoryPersistenceContextProvider().CreateNewContext();
        return (context, context.CreateNew<GameConfiguration>());
    }

    private static async Task<int?> InstalledVersionAsync(IContext context, Guid key)
    {
        return (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false))
            .FirstOrDefault(entry => entry.Key == key && entry.InstalledAt is not null)?.Version;
    }

    /// <summary>
    /// An update whose changes the initialization contains.
    /// </summary>
    [Guid("2B6E9C40-5A1D-4F83-9E07-C14D8A3B6F25")]
    private sealed class InitializedTestUpdatePlugIn : UpdatePlugInBase
    {
        public override string DataInitializationKey => "test";

        public override string Name => "Initialized test update";

        public override string Description => "An update whose changes the initialization contains.";

        public override bool IsMandatory => true;

        public override DateTime CreatedAt => new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
        {
            throw new InvalidOperationException("An update which is contained in the initialization must not be applied.");
        }
    }
}
