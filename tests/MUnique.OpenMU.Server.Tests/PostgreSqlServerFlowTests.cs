// <copyright file="PostgreSqlServerFlowTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Tests.PostgreSql;

/// <summary>
/// Plays the same flows as <see cref="ServerFlowTests"/> with a PostgreSQL database, and the ones which need one.
/// They're ignored without a test database server, see <see cref="PostgreSqlTestDatabase"/>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class PostgreSqlServerFlowTests : ServerFlowTests
{
    private PostgreSqlTestDatabase? _database;
    private int _portOffset;

    /// <summary>
    /// Tests that the progress of a player is still there after a restart of the server, even if the player was
    /// in the game when the server stopped.
    /// </summary>
    [Test]
    public async Task ProgressSurvivesServerRestartAsync()
    {
        const string account = "testgm2";
        const string character = "testgm2Sum";
        ushort strength;
        await using (var client = await TestClient.LoginAsync(this.Server, account).ConfigureAwait(false))
        {
            strength = (await client.EnterGameAsync(character).ConfigureAwait(false)).Strength;
            await client.Connection.SendIncreaseCharacterStatPointAsync(CharacterStatAttribute.Strength).ConfigureAwait(false);
            CharacterStatIncreaseResponse response = await client.WaitForAsync(CharacterStatIncreaseResponse.Code, CharacterStatIncreaseResponse.SubCode).ConfigureAwait(false);
            Assert.That(response.Success, Is.True);

            await this.RestartServerAsync().ConfigureAwait(false);
        }

        await using var clientAfterRestart = await TestClient.LoginAsync(this.Server, account).ConfigureAwait(false);
        var information = await clientAfterRestart.EnterGameAsync(character).ConfigureAwait(false);
        Assert.That(information.Strength, Is.EqualTo(strength + 1));
    }

    /// <inheritdoc />
    protected override async Task<TestServer> CreateServerAsync()
    {
        if (this._database is null)
        {
            this._database = await PostgreSqlTestDatabase.CreateAsync().ConfigureAwait(false);
            this._portOffset = await TestServer.InitializeDatabaseAsync().ConfigureAwait(false);
        }

        return await TestServer.StartWithDatabaseAsync(this._portOffset).ConfigureAwait(false);
    }
    /// <inheritdoc />
    protected override async Task CleanUpDataAsync()
    {
        if (this._database is { } database)
        {
            await database.DisposeAsync().ConfigureAwait(false);
        }
    }
}
