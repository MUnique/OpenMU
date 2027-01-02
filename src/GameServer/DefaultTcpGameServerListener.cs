// <copyright file="DefaultTcpGameServerListener.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer;

using System.IO.Pipelines;
using System.Net;
using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A game server listener that listens on a TCP port.
/// To be visible in the server list, this listener also registers the game server at the connect server,
/// and keeps it informed about the number of logged in players.
/// </summary>
public class DefaultTcpGameServerListener : IGameServerListener
{
    private readonly ILogger<DefaultTcpGameServerListener> _logger;

    /// <summary>
    /// The lock for reading and reporting the number of logged in players, so that the last report
    /// has the latest number, also when it changes on several threads at the same time.
    /// </summary>
    private readonly Lock _reportLock = new();

    private readonly GameServerEndpoint _endPoint;
    private readonly ServerInfo _gameServerInfo;

    private readonly IGameServerContext _gameContext;

    private readonly IRemotePlayerFactory _playerFactory;

    private readonly IGameServerStateObserver _stateObserver;
    private readonly IIpAddressResolver _addressResolver;
    private readonly ILoggerFactory _loggerFactory;
    private readonly int? _listenerPort;
    private Listener? _listener;

    /// <summary>
    /// The number of connections which were refused since a connection was accepted the last time.
    /// </summary>
    private int _refusedConnections;

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultTcpGameServerListener" /> class.
    /// </summary>
    /// <param name="endPoint">The endpoint to which this listener is listening.</param>
    /// <param name="gameServerInfo">The game server information.</param>
    /// <param name="gameContext">The game context.</param>
    /// <param name="playerFactory">The factory for the players of the accepted connections.</param>
    /// <param name="stateObserver">The connect server.</param>
    /// <param name="addressResolver">The address resolver which returns the address on which the listener will be bound to.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    public DefaultTcpGameServerListener(GameServerEndpoint endPoint, ServerInfo gameServerInfo, IGameServerContext gameContext, IRemotePlayerFactory playerFactory, IGameServerStateObserver stateObserver, IIpAddressResolver addressResolver, ILoggerFactory loggerFactory)
        : this(endPoint, gameServerInfo, gameContext, playerFactory, stateObserver, addressResolver, loggerFactory, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultTcpGameServerListener" /> class.
    /// </summary>
    /// <param name="endPoint">The endpoint to which this listener is listening.</param>
    /// <param name="gameServerInfo">The game server information.</param>
    /// <param name="gameContext">The game context.</param>
    /// <param name="playerFactory">The factory for the players of the accepted connections.</param>
    /// <param name="stateObserver">The connect server.</param>
    /// <param name="addressResolver">The address resolver which returns the address on which the listener will be bound to.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    /// <param name="listenerPort">The port to listen on instead of the <see cref="ServerEndpoint.NetworkPort"/> of the endpoint, e.g.
    /// the same port in every container of the distributed deployment. When it's set, it's also the published port, unless
    /// the endpoint defines an <see cref="GameServerEndpoint.AlternativePublishedPort"/>.</param>
    public DefaultTcpGameServerListener(GameServerEndpoint endPoint, ServerInfo gameServerInfo, IGameServerContext gameContext, IRemotePlayerFactory playerFactory, IGameServerStateObserver stateObserver, IIpAddressResolver addressResolver, ILoggerFactory loggerFactory, int? listenerPort)
    {
        this._listenerPort = listenerPort;
        this._endPoint = endPoint;
        this._gameServerInfo = gameServerInfo;
        this._gameContext = gameContext;
        this._playerFactory = playerFactory;
        this._stateObserver = stateObserver;
        this._addressResolver = addressResolver;
        this._loggerFactory = loggerFactory;
        this._logger = this._loggerFactory.CreateLogger<DefaultTcpGameServerListener>();
    }

    /// <inheritdoc/>
    public event AsyncEventHandler<PlayerConnectedEventArgs>? PlayerConnected;

    private INetworkEncryptionFactoryPlugIn? EncryptionFactoryPlugIn { get; set; }

    private ClientVersion ClientVersion => new(this._endPoint.Client!.Season, this._endPoint.Client.Episode, this._endPoint.Client.Language);

    /// <summary>
    /// Gets the port on which the listener listens.
    /// </summary>
    private int ListenerPort => this._listenerPort ?? this._endPoint.NetworkPort;

    /// <summary>
    /// Gets the port which is published to the clients.
    /// </summary>
    private int PublishedPort => this._endPoint.AlternativePublishedPort > 0 ? this._endPoint.AlternativePublishedPort : this.ListenerPort;

    /// <inheritdoc/>
    public async ValueTask StartAsync()
    {
        if (this._listener is { IsBound: true })
        {
            this._logger.LogDebug("listener is already running.");
            return;
        }

        this.EncryptionFactoryPlugIn = this._gameContext.PlugInManager.GetStrategy<ClientVersion, INetworkEncryptionFactoryPlugIn>(this.ClientVersion)
                                       ?? this._gameContext.PlugInManager.GetStrategy<ClientVersion, INetworkEncryptionFactoryPlugIn>(default);
        if (this.EncryptionFactoryPlugIn is null)
        {
            this.Log(l => l.LogWarning("No network encryption plugin for version {clientVersion} available. It falls back to default encryption.", this.ClientVersion));
        }

        var port = this.ListenerPort;
        this._logger.LogInformation("Starting Server Listener, port {port}", port);
        this._listener = new Listener(port, this.CreateDecryptor, this.CreateEncryptor, this._loggerFactory);
        this._listener.ClientAccepted += this.OnClientAcceptedAsync;
        this._listener.ClientAccepting += this.OnClientAcceptingAsync;
        if (this.PublishedPort != port)
        {
            this._logger.LogWarning("GameServer endpoint of port {0} has registered an alternative public port of {1}.", port, this.PublishedPort);
        }

        this._stateObserver.RegisterGameServer(this._gameServerInfo, new IPEndPoint(await this._addressResolver.ResolveIPv4Async().ConfigureAwait(false), this.PublishedPort));

        if (this._addressResolver is ConfigurableIpResolver configurableIpResolver)
        {
            configurableIpResolver.ConfigurationChanged += this.OnResolverConfigurationChanged;
        }

        this._listener.Start();

        // Only after the start succeeded, so that a failed start doesn't leave a subscription
        // behind, which a following start would add a second time.
        this._gameContext.LoggedInPlayerCountChanged += this.OnLoggedInPlayerCountChanged;
        this.ReportLoggedInPlayerCount();
        this._logger.LogInformation("Server listener started.");
    }

    /// <inheritdoc/>
    public void Stop()
    {
        if (this._addressResolver is ConfigurableIpResolver configurableIpResolver)
        {
            configurableIpResolver.ConfigurationChanged -= this.OnResolverConfigurationChanged;
        }

        var port = this.ListenerPort;
        this._gameContext.LoggedInPlayerCountChanged -= this.OnLoggedInPlayerCountChanged;
        this._stateObserver.UnregisterGameServer(this._gameServerInfo.Id);
        this._logger.LogInformation($"Stopping listener on port {port}.");
        if (this._listener is null || !this._listener.IsBound)
        {
            this._logger.LogDebug("listener not running, nothing to shut down.");
            return;
        }

        this._listener.Stop();

        this._logger.LogInformation($"Stopped listener on port {port}.");
        this.EncryptionFactoryPlugIn = null;
    }

#pragma warning disable VSTHRD100 // This is an event handler, which requires a void return type. The body catches and logs all exceptions, so none get lost.
    private async void OnResolverConfigurationChanged(object? sender, EventArgs e)
#pragma warning restore VSTHRD100
    {
        try
        {
            if (this._listener?.IsBound is not true)
            {
                return;
            }

            var newAddress = await this._addressResolver.ResolveIPv4Async().ConfigureAwait(false);

            this._stateObserver.UnregisterGameServer(this._gameServerInfo.Id);
            this._stateObserver.RegisterGameServer(this._gameServerInfo, new IPEndPoint(newAddress, this.PublishedPort));
            this.ReportLoggedInPlayerCount();
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Failed to re-register at game server state observer after the ip resolver has been changed.");
        }
    }

    private IPipelinedEncryptor? CreateEncryptor(PipeWriter arg)
    {
        return this.EncryptionFactoryPlugIn is { } plugin
            ? plugin.CreateEncryptor(arg, DataDirection.ServerToClient)
            : new PipelinedEncryptor(arg);
    }

    private IPipelinedDecryptor? CreateDecryptor(PipeReader arg)
    {
        return this.EncryptionFactoryPlugIn is { } plugin
            ? plugin.CreateDecryptor(arg, DataDirection.ClientToServer)
            : new PipelinedDecryptor(arg);
    }

    private void OnLoggedInPlayerCountChanged(object? sender, EventArgs e)
    {
        this.ReportLoggedInPlayerCount();
    }

    private void ReportLoggedInPlayerCount()
    {
        lock (this._reportLock)
        {
            this._stateObserver.CurrentConnectionsChanged(this._gameContext.Id, this._gameContext.LoggedInPlayerCount);
        }
    }

    /// <summary>
    /// Refuses a connection when as many connections wait for their login as players may log in.
    /// </summary>
    /// <param name="e">The event args of the accepting socket.</param>
    /// <returns>The completed task.</returns>
    /// <remarks>
    /// Only logged in players take a place, so a full server refuses the login (see LoginAction).
    /// Connections which didn't log in yet don't take a place, but each of them holds a player
    /// with its resources. They are limited by the maximum players as well, so that connections
    /// which never log in can't use up the memory of the server.
    /// </remarks>
    private ValueTask OnClientAcceptingAsync(ClientAcceptingEventArgs e)
    {
        var maximum = this._gameContext.ServerConfiguration.MaximumPlayers;
        var waitingForLogin = this._gameContext.WaitingForLoginCount;
        if (waitingForLogin >= maximum)
        {
            e.Cancel = true;

            // Only the first refusal is logged at the Information level, so that a flood of connections doesn't flood the log.
            if (Interlocked.Increment(ref this._refusedConnections) == 1)
            {
                this.Log(l => l.LogInformation(
                    "Connection of {RemoteEndPoint} refused, because {WaitingConnections} connections are waiting for their login already, which is the maximum of {Maximum}. Further refusals are logged at the Debug level, until a connection is accepted again.",
                    e.AcceptingSocket.RemoteEndPoint,
                    waitingForLogin,
                    maximum));
            }
            else
            {
                this.Log(l => l.LogDebug("Connection of {RemoteEndPoint} refused, because {WaitingConnections} connections are waiting for their login already.", e.AcceptingSocket.RemoteEndPoint, waitingForLogin));
            }

            return ValueTask.CompletedTask;
        }

        if (Interlocked.Exchange(ref this._refusedConnections, 0) is var refused and > 0)
        {
            this.Log(l => l.LogInformation("Connections are accepted again, after {RefusedConnections} were refused because too many connections were waiting for their login.", refused));
        }

        return ValueTask.CompletedTask;
    }

    private async ValueTask OnClientAcceptedAsync(ClientAcceptedEventArgs e)
    {
        var connection = e.AcceptedConnection;
        var remoteEndPoint = connection.EndPoint as IPEndPoint;
        this.Log(l => l.LogDebug($"Game Client connected, Address {remoteEndPoint}"));

        // The remote player disconnects itself when the connection gets disconnected.
        var remotePlayer = this._playerFactory.CreatePlayer(this._gameContext, connection, this.ClientVersion, this._endPoint.Client?.Serial ?? []);
        await this.OnPlayerConnectedAsync(remotePlayer).ConfigureAwait(false);

        // we don't want to await the call.
        _ = Task.Run(connection.BeginReceiveAsync);
    }

    private async ValueTask OnPlayerConnectedAsync(Player player)
    {
        var eventHandler = this.PlayerConnected;
        if (eventHandler != null)
        {
            await eventHandler(new PlayerConnectedEventArgs(player)).ConfigureAwait(false);
        }
        else
        {
            this.Log(l => l.LogError($"Event {nameof(this.PlayerConnected)} was not handled."));
        }
    }

    private void Log(Action<ILogger<DefaultTcpGameServerListener>> logAction)
    {
        using var contextScope = this._logger.BeginScope(("GameServer", this._gameContext.Id), ("EndPoint", this._endPoint));
        logAction(this._logger);
    }
}