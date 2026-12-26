// <copyright file="PostgreSqlTestDatabase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.PostgreSql;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework.Json;
using MUnique.OpenMU.PlugIns;
using Npgsql;

/// <summary>
/// A migrated PostgreSQL database for tests, which is dropped when it's disposed.
/// Until then, all database contexts use it, with the same roles as a real server.
/// Set <c>OPENMU_TEST_POSTGRES</c> to the connection string of a disposable PostgreSQL server, with a user which
/// may create databases and roles, to run these tests. Without it, they're ignored.
/// The migrations also create the login roles <c>account</c>, <c>config</c>, <c>guild</c> and <c>friend</c> with their
/// default passwords. They stay on the server, because roles don't belong to a database and others could use them.
/// </summary>
/// <remarks>
/// The connection settings are static, so the tests which use it have to be <see cref="NonParallelizableAttribute"/>.
/// </remarks>
internal sealed class PostgreSqlTestDatabase : IAsyncDisposable
{
    private const string ServerVariable = "OPENMU_TEST_POSTGRES";
    private const long MigrationLockKey = 905;

    private readonly string _serverConnectionString;
    private readonly IDisposable _previousSettings;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlTestDatabase"/> class, without creating the database.
    /// Tests use <see cref="CreateAsync"/> instead.
    /// </summary>
    /// <param name="serverConnectionString">The connection string of the test server.</param>
    internal PostgreSqlTestDatabase(string serverConnectionString)
    {
        this._serverConnectionString = serverConnectionString;
        this.Settings = new SettingProvider(serverConnectionString, "openmu_test_" + Guid.NewGuid().ToString("N"));
        this._previousSettings = ConnectionConfigurator.UseTemporarily(this.Settings);
    }

    /// <summary>
    /// Gets the connection settings of the database.
    /// </summary>
    public IDatabaseConnectionSettingProvider Settings { get; }

    /// <summary>
    /// Creates a database with a unique name and all migrations. The calling test is ignored, if there is no test server.
    /// </summary>
    /// <returns>The created database.</returns>
    public static async Task<PostgreSqlTestDatabase> CreateAsync()
    {
        var serverConnectionString = Environment.GetEnvironmentVariable(ServerVariable);
        if (string.IsNullOrEmpty(serverConnectionString))
        {
            // Without this check, nobody would notice that the CI doesn't run any PostgreSQL test anymore.
            Assert.That(Environment.GetEnvironmentVariable("CI"), Is.Null.Or.Empty, $"The CI has to set {ServerVariable}.");
            Assert.Ignore($"Set {ServerVariable} to run the PostgreSQL tests.");
        }

        RegisterJsonConverters();
        var database = new PostgreSqlTestDatabase(serverConnectionString);
        try
        {
            await database.MigrateAsync().ConfigureAwait(false);
            return database;
        }
        catch
        {
            await database.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Applies all migrations, in the order of a new installation: the admin panel comes first.
    /// </summary>
    public async Task MigrateAsync()
    {
        // The test projects run at the same time on the same server, and creating a role which another one creates at
        // the same moment fails. The lock belongs to the connection, so it's released together with it.
        await using var lockConnection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(this._serverConnectionString) { Pooling = false, CommandTimeout = 600 }.ConnectionString);
        await lockConnection.OpenAsync().ConfigureAwait(false);
        await using var lockCommand = new NpgsqlCommand($"SELECT pg_advisory_lock({MigrationLockKey})", lockConnection);
        await lockCommand.ExecuteNonQueryAsync().ConfigureAwait(false);

        await using (var adminContext = new AdminPanelContext())
        {
            await adminContext.Database.MigrateAsync().ConfigureAwait(false);
        }

        await new PersistenceContextProvider(NullLoggerFactory.Instance, null).ApplyAllPendingUpdatesAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            await using var context = new EntityDataContext();
            await context.Database.EnsureDeletedAsync().ConfigureAwait(false);
        }
        finally
        {
            this._previousSettings.Dispose();
        }
    }

    /// <summary>
    /// Registers the converters which a real server registers at its start, see <c>Program.cs</c> of the startup project.
    /// Without them, the loading of the data by json queries fails.
    /// </summary>
    private static void RegisterJsonConverters()
    {
        if (!JsonConverterRegistry.Converters.OfType<LocalizedStringJsonConverter>().Any())
        {
            JsonConverterRegistry.RegisterConverter(new LocalizedStringJsonConverter());
        }

        if (!JsonConverterRegistry.Converters.OfType<BinaryAsHexJsonConverter>().Any())
        {
            JsonConverterRegistry.RegisterConverter(new BinaryAsHexJsonConverter());
        }
    }

    /// <summary>
    /// Provides the shipped connection settings, so that every context uses its own role, for a database on the test server.
    /// </summary>
    private sealed class SettingProvider(string serverConnectionString, string databaseName) : IDatabaseConnectionSettingProvider
    {
        private readonly ConfigFileDatabaseConnectionStringProvider _shippedSettings = new();
        private readonly NpgsqlConnectionStringBuilder _server = new(serverConnectionString);

        public Task? Initialization => null;

        public Task InitializeAsync(CancellationToken cancellationToken)
            => cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;

        public ConnectionSetting GetConnectionSetting<TContextType>()
            where TContextType : DbContext
            => this.GetConnectionSetting(typeof(TContextType));

        public ConnectionSetting GetConnectionSetting(Type contextType)
        {
            var adminUser = this.GetShippedSetting(typeof(EntityDataContext)).Username;
            var shipped = this.GetShippedSetting(contextType);
            var (user, password) = shipped.Username == adminUser
                ? (this._server.Username, this._server.Password)
                : (shipped.Username, shipped.Password);

            // The migrations read the role names from 'User Id=...;' and their passwords from 'Password=...;'.
            return new ConnectionSetting
            {
                ContextTypeName = contextType.FullName,
                ConnectionString = $"Server={this._server.Host};Port={this._server.Port};User Id={user};Password={password};Database={databaseName};Command Timeout=120;",
                DatabaseEngine = DatabaseEngine.Npgsql,
            };
        }

        private NpgsqlConnectionStringBuilder GetShippedSetting(Type contextType)
            => new(this._shippedSettings.GetConnectionSetting(contextType).ConnectionString);
    }
}
