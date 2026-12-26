// <copyright file="DatabaseMigrationPostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;
using MUnique.OpenMU.Tests.PostgreSql;
using Npgsql;

/// <summary>
/// Tests the migrations with a PostgreSQL database: all of them apply to an empty database, and they create the
/// database roles with the expected privileges.
/// See <see cref="PostgreSqlTestDatabase"/> for how to run it.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class DatabaseMigrationPostgreSqlTest
{
    private PostgreSqlTestDatabase? _database;

    /// <summary>
    /// Creates the database with all migrations.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync() => this._database = await PostgreSqlTestDatabase.CreateAsync().ConfigureAwait(false);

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
    /// Tests that no migration is pending on the new database.
    /// </summary>
    [Test]
    public async Task AllMigrationsAreAppliedAsync()
    {
        await using var gameContext = new EntityDataContext();
        await using var adminContext = new AdminPanelContext();

        Assert.That(await gameContext.Database.GetAppliedMigrationsAsync().ConfigureAwait(false), Is.EqualTo(gameContext.Database.GetMigrations()).And.Not.Empty);
        Assert.That(await adminContext.Database.GetAppliedMigrationsAsync().ConfigureAwait(false), Is.EqualTo(adminContext.Database.GetMigrations()).And.Not.Empty);
        Assert.That(await new PersistenceContextProvider(new NullLoggerFactory(), null).IsDatabaseUpToDateAsync().ConfigureAwait(false), Is.True);
    }

    /// <summary>
    /// Tests that the server can apply the migrations at every start, without changing an up-to-date database.
    /// </summary>
    [Test]
    public async Task MigratingAgainChangesNothingAsync()
    {
        var expected = await GetColumnsAsync().ConfigureAwait(false);
        Assert.That(expected, Is.Not.Empty);

        await this._database!.MigrateAsync().ConfigureAwait(false);

        Assert.That(await GetColumnsAsync().ConfigureAwait(false), Is.EqualTo(expected));
    }

    /// <summary>
    /// Tests that the role of each context can log in and access the tables of its own schema.
    /// </summary>
    /// <param name="contextType">The type of the context.</param>
    /// <param name="table">A table of the schema of the role.</param>
    [TestCase(typeof(AccountContext), "data.\"Account\"")]
    [TestCase(typeof(ConfigurationContext), "config.\"GameConfiguration\"")]
    [TestCase(typeof(GuildContext), "guild.\"Guild\"")]
    [TestCase(typeof(FriendContext), "friend.\"Friend\"")]
    public async Task RoleCanAccessItsOwnSchemaAsync(Type contextType, string table)
    {
        Assert.That(await this.GetPrivilegesAsync(contextType, table).ConfigureAwait(false), Is.EqualTo("SELECT,INSERT,UPDATE,DELETE"));
    }

    /// <summary>
    /// Tests that the roles get only the privileges which they need in the other schemas.
    /// </summary>
    /// <param name="contextType">The type of the context.</param>
    /// <param name="table">A table of another schema.</param>
    /// <param name="expectedPrivileges">The expected privileges.</param>
    [TestCase(typeof(ConfigurationContext), "data.\"Item\"", "SELECT")]
    [TestCase(typeof(GuildContext), "data.\"Character\"", "SELECT")]
    [TestCase(typeof(FriendContext), "data.\"Character\"", "SELECT")]
    [TestCase(typeof(ConfigurationContext), "data.\"Account\"", "")]
    [TestCase(typeof(GuildContext), "data.\"Account\"", "")]
    [TestCase(typeof(FriendContext), "data.\"Account\"", "")]
    [TestCase(typeof(AccountContext), "config.\"GameConfiguration\"", "")]
    [TestCase(typeof(AccountContext), "admin.\"AdminUser\"", "")]
    [TestCase(typeof(ConfigurationContext), "admin.\"AdminUser\"", "")]
    [TestCase(typeof(GuildContext), "admin.\"AdminUser\"", "")]
    [TestCase(typeof(FriendContext), "admin.\"AdminUser\"", "")]
    public async Task RoleHasOnlyRequiredPrivilegesInOtherSchemasAsync(Type contextType, string table, string expectedPrivileges)
    {
        Assert.That(await this.GetPrivilegesAsync(contextType, table).ConfigureAwait(false), Is.EqualTo(expectedPrivileges));
    }

    private static async Task<string[]> GetColumnsAsync()
    {
        await using var context = new EntityDataContext();
        return await context.Database.SqlQueryRaw<string>(
            """
            SELECT concat_ws('|', table_schema, table_name, column_name, data_type, is_nullable, column_default) AS "Value"
            FROM information_schema.columns
            WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
            ORDER BY 1
            """).ToArrayAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Logs in with the role of the context and gets its privileges on the table. The privileges on a table are only
    /// effective together with the usage of its schema.
    /// </summary>
    private async Task<string> GetPrivilegesAsync(Type contextType, string table)
    {
        await using var connection = new NpgsqlConnection(this._database!.Settings.GetConnectionSetting(contextType).ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = new NpgsqlCommand(
            """
            SELECT coalesce(string_agg(privilege, ',' ORDER BY position) FILTER (WHERE has_schema_privilege(n.oid, 'USAGE') AND has_table_privilege(c.oid, privilege)), '')
            FROM pg_class c
                JOIN pg_namespace n ON n.oid = c.relnamespace
                CROSS JOIN unnest(ARRAY['SELECT', 'INSERT', 'UPDATE', 'DELETE']) WITH ORDINALITY AS privileges(privilege, position)
            WHERE format('%I.%I', n.nspname, c.relname) = @table
            GROUP BY c.oid
            """,
            connection);
        command.Parameters.AddWithValue("table", table);
        var privileges = await command.ExecuteScalarAsync().ConfigureAwait(false);

        // Without this check, a renamed table would look like one without privileges.
        // to_regclass can't be used to find it, because it fails for a role which may not use the schema.
        Assert.That(privileges, Is.Not.Null, $"The table {table} doesn't exist.");
        return (string)privileges!;
    }
}
