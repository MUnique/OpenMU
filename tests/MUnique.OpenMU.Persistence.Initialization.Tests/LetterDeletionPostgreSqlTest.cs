// <copyright file="LetterDeletionPostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.PlayerActions.Messenger;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.Json;
using MUnique.OpenMU.PlugIns;
using AppearanceDataEntity = MUnique.OpenMU.Persistence.EntityFramework.Model.AppearanceData;
using CharacterEntity = MUnique.OpenMU.Persistence.EntityFramework.Model.Character;
using LetterBodyEntity = MUnique.OpenMU.Persistence.EntityFramework.Model.LetterBody;
using LetterHeaderEntity = MUnique.OpenMU.Persistence.EntityFramework.Model.LetterHeader;

/// <summary>
/// Tests the deletion of letters with a PostgreSQL database: the body of the letter references its header,
/// and the header is referenced by the character, so deleting the header without its body fails the save.
/// Set <c>OPENMU_TEST_POSTGRES</c> to the connection string of a disposable PostgreSQL server, with a user which
/// may create databases, to run it. It creates a database with a unique name and drops it afterwards.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class LetterDeletionPostgreSqlTest
{
    private const string LoginName = "deleteltr";

    private readonly string _databaseName = "openmu_letter_deletion_" + Guid.NewGuid().ToString("N");
    private IDisposable? _connectionSettings;
    private PersistenceContextProvider _contextProvider = null!;
    private GameConfiguration _gameConfiguration = null!;

    /// <summary>
    /// Creates the database with all migrations and the data of version Season 6.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("OPENMU_TEST_POSTGRES");
        if (string.IsNullOrEmpty(connectionString))
        {
            Assert.Ignore("Set OPENMU_TEST_POSTGRES to run the PostgreSQL tests of the letter deletion.");
        }

        // The migrations read the role names from 'User Id=...;' and their passwords from 'Password=...;'.
        var server = new NpgsqlConnectionStringBuilder(connectionString);
        var databaseConnection = $"Server={server.Host};Port={server.Port};User Id={server.Username};Password={server.Password};Database={this._databaseName};Command Timeout=120;";
        this._connectionSettings = ConnectionConfigurator.UseTemporarily(new OneDatabaseSettingProvider(databaseConnection));

        // The host registers them as well; the account loader needs them.
        if (!JsonConverterRegistry.Converters.OfType<LocalizedStringJsonConverter>().Any())
        {
            JsonConverterRegistry.RegisterConverter(new LocalizedStringJsonConverter());
        }

        if (!JsonConverterRegistry.Converters.OfType<BinaryAsHexJsonConverter>().Any())
        {
            JsonConverterRegistry.RegisterConverter(new BinaryAsHexJsonConverter());
        }

        this._contextProvider = new PersistenceContextProvider(new NullLoggerFactory(), null);
        await this._contextProvider.ApplyAllPendingUpdatesAsync().ConfigureAwait(false);
        await new VersionSeasonSix.DataInitialization(this._contextProvider, new NullLoggerFactory())
            .CreateInitialDataAsync(1, false).ConfigureAwait(false);

        using var context = this._contextProvider.CreateNewConfigurationContext();
        this._gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    /// <summary>
    /// Drops the database and brings back the previous connection settings.
    /// </summary>
    [OneTimeTearDown]
    public async Task DropDatabaseAsync()
    {
        if (this._connectionSettings is null)
        {
            return;
        }

        try
        {
            await using var context = new EntityDataContext();
            await context.Database.EnsureDeletedAsync().ConfigureAwait(false);
        }
        finally
        {
            this._connectionSettings.Dispose();
        }
    }

    /// <summary>
    /// Deletes a letter whose body isn't loaded into the context of the player, which is the case when the
    /// player deletes a letter he didn't open in this session. The save must not fail on the foreign key of
    /// the body, and the body must not be left behind.
    /// </summary>
    [Test]
    public async Task DeletingALetterWhoseBodyWasNeverLoadedIsSavedAsync()
    {
        Guid headerId;
        Guid bodyId;
        Guid appearanceId;

        using (var context = this._contextProvider.CreateNewPlayerContext(this._gameConfiguration))
        {
            var account = context.CreateNew<Account>();
            account.LoginName = LoginName;
            account.PasswordHash = "hash";

            var characterClass = this._gameConfiguration.CharacterClasses.First(c => c is { CanGetCreated: true, HomeMap: not null });
            var character = (CharacterEntity)context.CreateNew<Character>();
            character.Name = "Receiver";
            character.CharacterClass = characterClass;
            character.CurrentMap = characterClass.HomeMap;
            character.CreateDate = DateTime.UtcNow;
            character.KeyConfiguration = new byte[30];
            account.Characters.Add(character);

            var header = (LetterHeaderEntity)context.CreateNew<LetterHeader>();
            header.SenderName = "Sender";
            header.ReceiverName = character.Name;
            header.Subject = "Subject";
            header.LetterDate = DateTime.UtcNow;
            header.Receiver = character;
            character.Letters.Add(header);

            var senderAppearance = (AppearanceDataEntity)context.CreateNew<AppearanceData>();
            senderAppearance.CharacterClass = characterClass;

            var letterBody = (LetterBodyEntity)context.CreateNew<LetterBody>();
            letterBody.Header = header;
            letterBody.Message = "Message";
            letterBody.SenderAppearance = senderAppearance;

            Assert.That(await context.SaveChangesAsync().ConfigureAwait(false), Is.True);

            headerId = header.Id;
            bodyId = letterBody.Id;
            appearanceId = senderAppearance.Id;
        }

        using (var context = this._contextProvider.CreateNewPlayerContext(this._gameConfiguration))
        {
            var account = await context.GetAccountByLoginNameAsync(LoginName).ConfigureAwait(false);
            var character = account!.Characters.Single();
            Assert.That(character.Letters, Has.Count.EqualTo(1), "The letter should have been loaded with its character.");

            // The body of a letter is loaded separately, when the player opens it - it isn't part of the account.
            var databaseContext = (EntityFrameworkContextBase)context;
            Assert.That(
                databaseContext.Context.ChangeTracker.Entries<LetterBodyEntity>(),
                Is.Empty,
                "The body must not be loaded before the deletion, otherwise the test doesn't cover the reported case.");

            var letterIndex = await LetterDeleteAction.DeleteLetterAsync(context, character.Letters, character.Letters[0]).ConfigureAwait(false);
            Assert.That(letterIndex, Is.Zero);
            Assert.That(character.Letters, Is.Empty);

            // Must not throw a PersistenceConflictException on FK_LetterBody_LetterHeader_HeaderId.
            Assert.That(await context.SaveChangesAsync().ConfigureAwait(false), Is.True);
        }

        await using (var verificationContext = new EntityDataContext())
        {
            Assert.Multiple(() =>
            {
                Assert.That(verificationContext.Set<LetterHeaderEntity>().Count(header => header.Id == headerId), Is.Zero, "The header should be deleted.");
                Assert.That(verificationContext.Set<LetterBodyEntity>().Count(body => body.Id == bodyId), Is.Zero, "The body should be deleted with the letter.");
                Assert.That(verificationContext.Set<AppearanceDataEntity>().Count(appearance => appearance.Id == appearanceId), Is.Zero, "The sender appearance of the body should be deleted with it.");
            });
        }
    }

    /// <summary>
    /// Gives every context the connection to the test database.
    /// </summary>
    private sealed class OneDatabaseSettingProvider : IDatabaseConnectionSettingProvider
    {
        private readonly string _connectionString;

        public OneDatabaseSettingProvider(string connectionString)
        {
            this._connectionString = connectionString;
        }

        public Task? Initialization => null;

        public Task InitializeAsync(CancellationToken cancellationToken)
            => cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;

        public ConnectionSetting GetConnectionSetting<TContextType>()
            where TContextType : DbContext
            => this.GetConnectionSetting(typeof(TContextType));

        public ConnectionSetting GetConnectionSetting(Type contextType)
            => new() { ContextTypeName = contextType.FullName, ConnectionString = this._connectionString, DatabaseEngine = DatabaseEngine.Npgsql };
    }
}
