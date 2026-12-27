// <copyright file="TestServer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using System.Net.NetworkInformation;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.Initialization;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.Startup;

/// <summary>
/// The complete all-in-one server, running in the process of the tests without the admin panel.
/// It's started by the same code as the real one, so the tests cover the wiring of the servers as well.
/// </summary>
internal sealed class TestServer : IDisposable
{
    private const int DefaultConnectServerPort = 44405;
    private const int MaximumStartAttempts = 20;
    private const byte GameServerCount = 3;

    /// <summary>
    /// The default ports of the demo data: two connect servers, three game servers with two endpoints each, and the chat server.
    /// </summary>
    private static readonly int[] DefaultPorts = [44405, 44406, 45901, 45902, 45903, 45904, 45905, 45906, 45980];

    private readonly Program _program;

    private TestServer(Program program, TestClientVersion clientVersion, int portOffset)
    {
        this.ClientVersion = clientVersion;
        this._program = program;
        this.ConnectServerPort = DefaultConnectServerPort + portOffset;
    }

    /// <summary>
    /// Gets the version of the clients which can play on this server.
    /// </summary>
    public TestClientVersion ClientVersion { get; }

    /// <summary>
    /// Gets the port of the connect server for the clients of the <see cref="ClientVersion"/>.
    /// </summary>
    public int ConnectServerPort { get; }

    /// <summary>
    /// Starts the server with in-memory data, on free ports of the loopback interface.
    /// </summary>
    /// <param name="clientVersion">The version of the clients which will play on it.</param>
    /// <returns>The started server.</returns>
    public static Task<TestServer> StartWithDemoDataAsync(TestClientVersion clientVersion)
    {
        var offset = FindFreePortOffset();
        return StartAsync(clientVersion, offset, "-demo", $"-version:{clientVersion.DataVersion}", $"-portOffset:{offset}");
    }

    /// <summary>
    /// Creates the data of a new server in the current database, with free ports of the loopback interface.
    /// </summary>
    /// <returns>The offset of the ports, which is needed to start the server.</returns>
    public static async Task<int> InitializeDatabaseAsync()
    {
        var offset = FindFreePortOffset();
        var contextProvider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        await new DataInitialization(contextProvider, NullLoggerFactory.Instance).CreateInitialDataAsync(GameServerCount, true).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        await ServerPortOffset.ApplyAsync(context, offset).ConfigureAwait(false);
        return offset;
    }

    /// <summary>
    /// Starts the server with the data of the current database.
    /// </summary>
    /// <param name="portOffset">The offset of the ports, see <see cref="InitializeDatabaseAsync"/>.</param>
    /// <returns>The started server.</returns>
    public static Task<TestServer> StartWithDatabaseAsync(int portOffset) => StartAsync(TestClientVersion.Season6, portOffset);

    /// <inheritdoc />
    public void Dispose() => this._program.Dispose();

    private static async Task<TestServer> StartAsync(TestClientVersion clientVersion, int portOffset, params string[] args)
    {
        var program = new Program();
        try
        {
            await program.InitializeAsync(
            [
                "-autostart",
                "-adminpanel:disabled",
                "-resolveIP:loopback",
                "--urls=http://127.0.0.1:0",
                .. args,
            ]).ConfigureAwait(false);
            return new TestServer(program, clientVersion, portOffset);
        }
        catch
        {
            program.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Finds an offset with which all ports are free. It moves them below the range which operating systems use for
    /// outgoing connections, so that no connection of another test takes one of them in the meantime.
    /// </summary>
    private static int FindFreePortOffset()
    {
        var usedPorts = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(endPoint => endPoint.Port).ToHashSet();
        for (var i = 0; i < MaximumStartAttempts; i++)
        {
            var offset = Random.Shared.Next(-34000, -14000);
            if (!DefaultPorts.Any(port => usedPorts.Contains(port + offset)))
            {
                return offset;
            }
        }

        throw new InvalidOperationException("No free ports found for the test server.");
    }
}
