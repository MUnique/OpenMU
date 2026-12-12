// <copyright file="ServerPortOffsetTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests for the <see cref="ServerPortOffset"/>.
/// </summary>
[TestFixture]
internal class ServerPortOffsetTest
{
    /// <summary>
    /// Tests that the offset is added to the ports of all connect, game and chat servers.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask OffsetIsAddedToAllServerPortsAsync()
    {
        using var context = await CreateContextAsync().ConfigureAwait(false);

        await ServerPortOffset.ApplyAsync(context, 100).ConfigureAwait(false);

        var connectServer = (await context.GetAsync<ConnectServerDefinition>().ConfigureAwait(false)).Single();
        var gameServerEndpoints = (await context.GetAsync<GameServerDefinition>().ConfigureAwait(false)).Single().Endpoints.OrderBy(e => e.NetworkPort).ToList();
        var chatServerEndpoint = (await context.GetAsync<ChatServerDefinition>().ConfigureAwait(false)).Single().Endpoints.Single();
        Assert.That(connectServer.ClientListenerPort, Is.EqualTo(44505));
        Assert.That(gameServerEndpoints.Select(e => e.NetworkPort), Is.EqualTo(new[] { 46001, 46002 }));
        Assert.That(gameServerEndpoints.Select(e => e.AlternativePublishedPort), Is.EqualTo(new[] { 0, 46100 }));
        Assert.That(chatServerEndpoint.NetworkPort, Is.EqualTo(46080));
    }

    /// <summary>
    /// Tests that an offset which would move a port outside the range of valid ports is rejected, without changing any port.
    /// </summary>
    /// <param name="offset">The offset.</param>
    /// <returns>The task.</returns>
    [TestCase(-45000)]
    [TestCase(20000)]
    public async ValueTask OffsetOutsideOfThePortRangeIsRejectedAsync(int offset)
    {
        using var context = await CreateContextAsync().ConfigureAwait(false);

        Assert.That(async () => await ServerPortOffset.ApplyAsync(context, offset).ConfigureAwait(false), Throws.TypeOf<ArgumentOutOfRangeException>());

        var connectServer = (await context.GetAsync<ConnectServerDefinition>().ConfigureAwait(false)).Single();
        Assert.That(connectServer.ClientListenerPort, Is.EqualTo(44405));
    }

    /// <summary>
    /// Tests that the offset is applied again when the data is created again through the setup service,
    /// e.g. on the setup page of the admin panel.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask OffsetIsAppliedAgainAfterReinitializationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var setupService = new SetupService(contextProvider, new PlugInManager(null, NullLoggerFactory.Instance, null, null));
        ServerPortOffset.ApplyAfterReinitialization(setupService, contextProvider, 100);

        await setupService.CreateDatabaseAsync(async () =>
        {
            using var context = contextProvider.CreateNewConfigurationContext();
            await FillContextAsync(context).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using var resultContext = contextProvider.CreateNewConfigurationContext();
        var connectServer = (await resultContext.GetAsync<ConnectServerDefinition>().ConfigureAwait(false)).Single();
        Assert.That(connectServer.ClientListenerPort, Is.EqualTo(44505));
    }

    /// <summary>
    /// Tests that the offset isn't applied again when a backup is restored through the setup service,
    /// because a backup of an instance with an offset already contains the moved ports.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask OffsetIsNotAppliedAgainAfterBackupRestoreAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var setupService = new SetupService(contextProvider, new PlugInManager(null, NullLoggerFactory.Instance, null, null));
        ServerPortOffset.ApplyAfterReinitialization(setupService, contextProvider, 100);

        await setupService.CreateDatabaseAsync(
            async () =>
            {
                using var context = contextProvider.CreateNewConfigurationContext();
                await FillContextAsync(context, 44505).ConfigureAwait(false);
            },
            restoresBackup: true).ConfigureAwait(false);

        using var resultContext = contextProvider.CreateNewConfigurationContext();
        var connectServer = (await resultContext.GetAsync<ConnectServerDefinition>().ConfigureAwait(false)).Single();
        Assert.That(connectServer.ClientListenerPort, Is.EqualTo(44505));
    }

    /// <summary>
    /// Tests that the offset isn't applied again when a snapshot is restored through the setup service.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask OffsetIsNotAppliedAgainAfterSnapshotRestoreAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var setupService = new SetupService(contextProvider, new PlugInManager(null, NullLoggerFactory.Instance, null, null));
        ServerPortOffset.ApplyAfterReinitialization(setupService, contextProvider, 100);

        await setupService.RestoreDatabaseAsync(async () =>
        {
            using var context = contextProvider.CreateNewConfigurationContext();
            await FillContextAsync(context, 44505).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using var resultContext = contextProvider.CreateNewConfigurationContext();
        var connectServer = (await resultContext.GetAsync<ConnectServerDefinition>().ConfigureAwait(false)).Single();
        Assert.That(connectServer.ClientListenerPort, Is.EqualTo(44505));
    }

    /// <summary>
    /// Tests the parsing of the start parameter.
    /// </summary>
    /// <param name="parameter">The start parameter.</param>
    /// <returns>The parsed offset.</returns>
    [TestCase("-portOffset:100", ExpectedResult = 100)]
    [TestCase("-PORTOFFSET:-5", ExpectedResult = -5)]
    [TestCase("-demo", ExpectedResult = 0)]
    public int StartParameterIsParsed(string parameter)
    {
        return ServerPortOffset.Parse(["-demo", parameter]);
    }

    /// <summary>
    /// Tests that a start parameter which isn't a number is rejected instead of being ignored.
    /// </summary>
    [Test]
    public void InvalidStartParameterIsRejected()
    {
        Assert.That(() => ServerPortOffset.Parse(["-portOffset:abc"]), Throws.ArgumentException);
    }

    private static async ValueTask<IContext> CreateContextAsync()
    {
        var context = new InMemoryPersistenceContextProvider().CreateNewConfigurationContext();
        await FillContextAsync(context).ConfigureAwait(false);
        return context;
    }

    private static ValueTask FillContextAsync(IContext context)
    {
        return FillContextAsync(context, 44405);
    }

    private static async ValueTask FillContextAsync(IContext context, int connectServerPort)
    {
        var connectServer = context.CreateNew<ConnectServerDefinition>();
        connectServer.ClientListenerPort = connectServerPort;

        var gameServer = context.CreateNew<GameServerDefinition>();
        var endpoint = context.CreateNew<GameServerEndpoint>();
        endpoint.NetworkPort = 45901;
        gameServer.Endpoints.Add(endpoint);
        var proxiedEndpoint = context.CreateNew<GameServerEndpoint>();
        proxiedEndpoint.NetworkPort = 45902;
        proxiedEndpoint.AlternativePublishedPort = 46000;
        gameServer.Endpoints.Add(proxiedEndpoint);

        var chatServer = context.CreateNew<ChatServerDefinition>();
        var chatEndpoint = context.CreateNew<ChatServerEndpoint>();
        chatEndpoint.NetworkPort = 45980;
        chatServer.Endpoints.Add(chatEndpoint);

        await context.SaveChangesAsync().ConfigureAwait(false);
    }
}
