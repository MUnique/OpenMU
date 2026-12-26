// <copyright file="TestServer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Server.Tests;

using System.Net;
using System.Net.NetworkInformation;
using MUnique.OpenMU.Startup;

/// <summary>
/// The complete all-in-one server, running in the process of the tests with in-memory data and without the admin panel.
/// It's started by the same code as the real one, so the tests cover the wiring of the servers as well.
/// </summary>
internal sealed class TestServer : IDisposable
{
    private const int DefaultConnectServerPort = 44405;
    private const int MaximumStartAttempts = 20;

    /// <summary>
    /// The default ports of the demo data: two connect servers, three game servers with two endpoints each, and the chat server.
    /// </summary>
    private static readonly int[] DefaultPorts = [44405, 44406, 45901, 45902, 45903, 45904, 45905, 45906, 45980];

    private readonly Program _program;

    private TestServer(Program program, int portOffset)
    {
        this._program = program;
        this.ConnectServerPort = DefaultConnectServerPort + portOffset;
    }

    /// <summary>
    /// Gets the port of the connect server for the english client of season 6 episode 3.
    /// </summary>
    public int ConnectServerPort { get; }

    /// <summary>
    /// Starts the server on free ports of the loopback interface.
    /// </summary>
    /// <returns>The started server.</returns>
    public static async Task<TestServer> StartAsync()
    {
        var offset = FindFreePortOffset();
        var program = new Program();
        try
        {
            await program.InitializeAsync(
            [
                "-demo",
                "-autostart",
                "-adminpanel:disabled",
                "-resolveIP:loopback",
                $"-portOffset:{offset}",
                "--urls=http://127.0.0.1:0",
            ]).ConfigureAwait(false);
            return new TestServer(program, offset);
        }
        catch
        {
            program.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public void Dispose() => this._program.Dispose();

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
