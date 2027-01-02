// <copyright file="GameServerContainer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Startup;

using System.Threading;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Analyzer.Archive;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Initialization;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.Shared;
using Nito.AsyncEx;

/// <summary>
/// A container which keeps all <see cref="IGameServer"/>s in one <see cref="IHostedService"/>.
/// </summary>
public sealed class GameServerContainer : ServerContainerBase, IGameServerInstanceManager, IDisposable
{
    private readonly ILogger<GameServerContainer> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ManageableServerList _servers;
    private readonly IPersistenceContextProvider _persistenceContextProvider;
    private readonly ConnectServerContainer _connectServerContainer;
    private readonly IGuildServer _guildServer;
    private readonly ILoginServer _loginServer;
    private readonly IFriendServer _friendServer;
    private readonly IIpAddressResolver _ipResolver;
    private readonly PlugInManager _plugInManager;
    private readonly IConfigurationChangeMediator _changeMediator;
    private readonly IDictionary<int, IGameServer> _gameServers;
    private readonly IEventPublisher _eventPublisher;
    private readonly IMapHostLocator _mapHostLocator;

    private readonly IPacketArchive? _packetArchive;

    private readonly AsyncLock _reloadLock = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="GameServerContainer" /> class.
    /// </summary>
    /// <param name="loggerFactory">The logger factory.</param>
    /// <param name="servers">The servers.</param>
    /// <param name="gameServers">The game servers.</param>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="connectServerContainer">The connect server container.</param>
    /// <param name="guildServer">The guild server.</param>
    /// <param name="loginServer">The login server.</param>
    /// <param name="friendServer">The friend server.</param>
    /// <param name="ipResolver">The ip resolver.</param>
    /// <param name="plugInManager">The plug in manager.</param>
    /// <param name="setupService">The setup service.</param>
    /// <param name="changeMediator">The change mediator.</param>
    /// <param name="gameEventListeners">The listeners for the game events.</param>
    /// <param name="packetArchive">The archive for the traffic of observed accounts.</param>
    public GameServerContainer(
        ILoggerFactory loggerFactory,
        ManageableServerList servers,
        IDictionary<int, IGameServer> gameServers,
        IPersistenceContextProvider persistenceContextProvider,
        ConnectServerContainer connectServerContainer,
        IGuildServer guildServer,
        ILoginServer loginServer,
        IFriendServer friendServer,
        IIpAddressResolver ipResolver,
        PlugInManager plugInManager,
        SetupService setupService,
        IConfigurationChangeMediator changeMediator,
        IEnumerable<IGameEventListener> gameEventListeners,
        IPacketArchive? packetArchive = null)
        : base(setupService, loggerFactory.CreateLogger<GameServerContainer>())
    {
        this._loggerFactory = loggerFactory;
        this._servers = servers;
        this._gameServers = gameServers;
        this._persistenceContextProvider = persistenceContextProvider;
        this._connectServerContainer = connectServerContainer;
        this._guildServer = guildServer;
        this._loginServer = loginServer;
        this._friendServer = friendServer;
        this._ipResolver = ipResolver;
        this._plugInManager = plugInManager;
        this._changeMediator = changeMediator;

        this._logger = this._loggerFactory.CreateLogger<GameServerContainer>();
        this._eventPublisher = new InMemoryEventPublisher(this._gameServers, this._friendServer, this._guildServer, gameEventListeners, this._loggerFactory.CreateLogger<InMemoryEventPublisher>());
        this._mapHostLocator = new InProcessMapHostLocator(this._gameServers);
        this._packetArchive = packetArchive;
    }

    /// <summary>
    /// Gets the publisher of the events between the servers of this application.
    /// </summary>
    public IEventPublisher EventPublisher => this._eventPublisher;

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var gameServer in this._gameServers.Values)
        {
            (gameServer as IDisposable)?.Dispose();
        }
    }

    /// <inheritdoc />
    public async ValueTask InitializeGameServerAsync(byte serverId)
    {
        using var persistenceContext = this._persistenceContextProvider.CreateNewConfigurationContext();
        var gameServerDefinitions = await persistenceContext.GetAsync<GameServerDefinition>().ConfigureAwait(false);
        using var l = await this._reloadLock.LockAsync().ConfigureAwait(false);
        var gameServerDefinition = gameServerDefinitions.FirstOrDefault(def => def.ServerID == serverId)
                                   ?? throw new InvalidOperationException($"GameServerDefinition of server {serverId} was not found.");

        this.InitializeGameServer(gameServerDefinition);
    }

    /// <inheritdoc />
    public async ValueTask<GameServerAdminResult> ReloadGameServerAsync(byte serverId, Guid instanceId, bool disconnectPlayers, CancellationToken cancellationToken)
    {
        using var l = await this._reloadLock.LockAsync(cancellationToken).ConfigureAwait(false);
        using var loggerScope = this._logger.BeginScope("GameServer: {0}", serverId);
        if (!this._gameServers.TryGetValue(serverId, out var server) || server is not GameServer previous || previous.InstanceId != instanceId)
        {
            return new GameServerAdminResult(false, "The game server was replaced in the meantime. Check its current state and try again.");
        }

        // The other game servers keep their instance of the configuration, so this one gets its own.
        var reloadSupport = this._persistenceContextProvider as IConfigurationReloadSupport;
        var provider = reloadSupport?.CreateIndependentProvider() ?? this._persistenceContextProvider;
        var isReplaced = false;
        try
        {
            // It's loaded before the game server is stopped, so that a failure doesn't take it down.
            using var context = provider.CreateNewConfigurationContext();
            var definitions = await context.GetAsync<GameServerDefinition>(cancellationToken).ConfigureAwait(false);
            if (definitions.FirstOrDefault(definition => definition.ServerID == serverId) is not { } gameServerDefinition)
            {
                return new GameServerAdminResult(false, "The game server doesn't exist in the saved configuration.");
            }

            var (closeResult, wasStarted) = await previous.CloseForReplacementAsync(instanceId, disconnectPlayers, cancellationToken).ConfigureAwait(false);
            if (!closeResult.Succeeded)
            {
                return closeResult;
            }

            GameServer reloaded;
            try
            {
                reloaded = this.CreateGameServer(gameServerDefinition, provider);
            }
            catch (Exception ex)
            {
                this._logger.LogError(ex, "The game server couldn't be created with the saved configuration.");
                await previous.CancelReplacementAsync().ConfigureAwait(false);
                if (wasStarted)
                {
                    await previous.StartAsync().ConfigureAwait(false);
                }

                return new GameServerAdminResult(false, "The game server couldn't be created with the saved configuration, so it continues with the previous one. The reason is in the log.");
            }

            if (!wasStarted)
            {
                // The game context starts them on its own, but the game server stays stopped.
                reloaded.Context.StopPeriodicTasks();
            }

            this._gameServers[serverId] = reloaded;
            this._servers.Replace(previous, reloaded);
            isReplaced = true;
            this.ReleaseProvider(previous);
            await previous.DisposeAsync().ConfigureAwait(false);
            this._logger.LogInformation("The configuration of the game server has been reloaded.");
            if (!wasStarted)
            {
                return GameServerAdminResult.Success;
            }

            await reloaded.StartAsync().ConfigureAwait(false);
            return reloaded.ServerState == ServerState.Started
                ? GameServerAdminResult.Success
                : new GameServerAdminResult(false, "The configuration was reloaded, but the game server couldn't be started. The reason is in the log.");
        }
        finally
        {
            if (!isReplaced)
            {
                reloadSupport?.ReleaseIndependentProvider(provider);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask RemoveGameServerAsync(byte serverId)
    {
        using var l = await this._reloadLock.LockAsync().ConfigureAwait(false);
        using var loggerScope = this._logger.BeginScope("GameServer: {0}", serverId);
        if (this._gameServers.TryGetValue(serverId, out var gameServer))
        {
            await gameServer.ShutdownAsync().ConfigureAwait(false);
            this._gameServers.Remove(serverId);
            this._servers.Remove(gameServer);
            this.ReleaseProvider(gameServer);
            this._logger.LogInformation($"Game Server {gameServer.Id} - [{gameServer.Description}] removed");
        }
        else
        {
            this._logger.LogInformation($"Game Server {serverId} not found");
        }
    }

    /// <inheritdoc />
    protected override async ValueTask BeforeStartAsync(bool onDatabaseInit, CancellationToken cancellationToken)
    {
        await base.BeforeStartAsync(onDatabaseInit, cancellationToken).ConfigureAwait(false);
        if (!onDatabaseInit)
        {
            (this._persistenceContextProvider as IMigratableDatabaseContextProvider)?.ResetCache();
        }
    }

    /// <inheritdoc />
    protected override async Task StartInnerAsync(CancellationToken cancellationToken)
    {
        using var persistenceContext = this._persistenceContextProvider.CreateNewConfigurationContext();
        await this.LoadGameClientDefinitionsAsync(persistenceContext).ConfigureAwait(false);

        var gameServerDefinitions = await persistenceContext.GetAsync<GameServerDefinition>(cancellationToken).ConfigureAwait(false);
        using var l = await this._reloadLock.LockAsync(cancellationToken).ConfigureAwait(false);
        foreach (var gameServerDefinition in gameServerDefinitions)
        {
            this.InitializeGameServer(gameServerDefinition);
        }
    }

    /// <inheritdoc />
    protected override async Task StartListenersAsync(CancellationToken cancellationToken)
    {
        using var l = await this._reloadLock.LockAsync(cancellationToken).ConfigureAwait(false);
        foreach (var gameServer in this._gameServers.Values)
        {
            await gameServer.StartAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    protected override async Task StopInnerAsync(CancellationToken cancellationToken)
    {
        using var l = await this._reloadLock.LockAsync(cancellationToken).ConfigureAwait(false);
        foreach (var gameServer in this._gameServers.Values)
        {
            await gameServer.StopAsync(cancellationToken).ConfigureAwait(false);

            // The game servers are created again when this container is started, so we dispose them here.
            // Otherwise, the periodic tasks of their game context (e.g. of the castle siege) would still run.
            if (gameServer is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync().ConfigureAwait(false);
            }

            this._servers.Remove(gameServer);
            this.ReleaseProvider(gameServer);
        }

        this._gameServers.Clear();
    }

    /// <summary>
    /// Releases the configuration of a reloaded game server, so that it isn't updated anymore. The shared provider isn't affected.
    /// </summary>
    private void ReleaseProvider(IGameServer gameServer)
    {
        if (gameServer is GameServer { Context.PersistenceContextProvider: { } provider })
        {
            (this._persistenceContextProvider as IConfigurationReloadSupport)?.ReleaseIndependentProvider(provider);
        }
    }

    private void InitializeGameServer(GameServerDefinition gameServerDefinition)
    {
        using var loggerScope = this._logger.BeginScope("GameServer: {0}", gameServerDefinition.ServerID);
        var gameServer = this.CreateGameServer(gameServerDefinition, this._persistenceContextProvider);
        this._servers.Add(gameServer);
        this._gameServers.Add(gameServer.Id, gameServer);
        this._logger.LogInformation($"Game Server {gameServer.Id} - [{gameServer.Description}] initialized");
    }

    private GameServer CreateGameServer(GameServerDefinition gameServerDefinition, IPersistenceContextProvider persistenceContextProvider)
    {
        var gameServer = new GameServer(gameServerDefinition, this._guildServer, this._eventPublisher, this._loginServer, persistenceContextProvider, this._friendServer, this._loggerFactory, this._plugInManager, this._changeMediator, this._packetArchive, this._mapHostLocator);
        gameServer.Context.ServerTimeZone = Program.ServerTimeZone;
        foreach (var endpoint in gameServerDefinition.Endpoints)
        {
            gameServer.AddListener(new DefaultTcpGameServerListener(endpoint, gameServer.CreateServerInfo(), gameServer.Context, new RemotePlayerFactory(), this._connectServerContainer.GetObserver(endpoint.Client!), this._ipResolver, this._loggerFactory));
        }

        return gameServer;
    }

    private async ValueTask LoadGameClientDefinitionsAsync(IContext persistenceContext)
    {
        var versions = (await persistenceContext.GetAsync<GameClientDefinition>().ConfigureAwait(false)).ToList();
        foreach (var gameClientDefinition in versions)
        {
            ClientVersionResolver.Register(
                gameClientDefinition.Version,
                new ClientVersion(gameClientDefinition.Season, gameClientDefinition.Episode, gameClientDefinition.Language));
        }

        if (versions.FirstOrDefault() is { } firstVersion)
        {
            ClientVersionResolver.DefaultVersion = ClientVersionResolver.Resolve(firstVersion.Version);
        }
    }
}