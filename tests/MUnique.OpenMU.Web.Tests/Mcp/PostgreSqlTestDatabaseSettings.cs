// <copyright file="PostgreSqlTestDatabaseSettings.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using MUnique.OpenMU.Persistence.EntityFramework;

/// <summary>The connection settings of the explicit tests, which use a disposable PostgreSQL database.</summary>
/// <param name="connection">The connection string.</param>
internal sealed class PostgreSqlTestDatabaseSettings(string connection) : IDatabaseConnectionSettingProvider
{
    public Task? Initialization => null;

    Task IDatabaseConnectionSettingProvider.InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    ConnectionSetting IDatabaseConnectionSettingProvider.GetConnectionSetting<T>() => new() { DatabaseEngine = DatabaseEngine.Npgsql, ConnectionString = connection };

    ConnectionSetting IDatabaseConnectionSettingProvider.GetConnectionSetting(Type contextType)
    {
        if (!typeof(DbContext).IsAssignableFrom(contextType))
        {
            throw new ArgumentException("Expected an EF context type.", nameof(contextType));
        }

        return new ConnectionSetting { DatabaseEngine = DatabaseEngine.Npgsql, ConnectionString = connection };
    }
}
