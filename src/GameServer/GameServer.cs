// <copyright file="GameServer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer;

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Discord;
using MUnique.OpenMU.GameLogic.ItemFormulas;
using MUnique.OpenMU.GameLogic.Properties;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Guild;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.GameLogic.Views.Messenger;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network.Analyzer;
using MUnique.OpenMU.Network.Analyzer.Archive;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;
using Nito.AsyncEx;

/// <summary>
/// The game server to which game clients can connect.
/// </summary>
public sealed partial class GameServer : IGameServer, IDisposable, IAsyncDisposable, IGameServerContextProvider, IConnectionSource
{
    private readonly ILogger<GameServer> _logger;

    private readonly IGameServerContext _gameContext;

    private readonly ICollection<IGameServerListener> _listeners = new List<IGameServerListener>();

    private readonly NetworkObservationHandler? _observationHandler;

    private ServerState _serverState;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameServer" /> class.
    /// </summary>
    /// <param name="gameServerDefinition">The game server definition.</param>
    /// <param name="guildServer">The guild server.</param>
    /// <param name="eventPublisher">The message publisher.</param>
    /// <param name="loginServer">The login server.</param>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="friendServer">The friend server.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    /// <param name="plugInManager">The plug in manager.</param>
    /// <param name="changeMediator"> The change mediatior.</param>
    /// <param name="packetArchive">The archive for the traffic of observed accounts. It's only
    /// available when the network observation is configured.</param>
    /// <param name="mapHostLocator">The locator for the maps which are hosted by other game servers.
    /// It's only available when the maps can be shared between game servers.</param>
    public GameServer(
        GameServerDefinition gameServerDefinition,
        IGuildServer guildServer,
        IEventPublisher eventPublisher,
        ILoginServer loginServer,
        IPersistenceContextProvider persistenceContextProvider,
        IFriendServer friendServer,
        ILoggerFactory loggerFactory,
        PlugInManager plugInManager,
        IConfigurationChangeMediator changeMediator,
        IPacketArchive? packetArchive = null,
        IMapHostLocator? mapHostLocator = null)
    {
        this.Id = gameServerDefinition.ServerID;
        this.Description = gameServerDefinition.Description;
        this.ConfigurationId = gameServerDefinition.GetId();
        this._logger = loggerFactory.CreateLogger<GameServer>();
        this._observationHandler = packetArchive is null
            ? null
            : new NetworkObservationHandler(packetArchive, this.Id, this.Description, loggerFactory.CreateLogger<NetworkObservationHandler>());
        try
        {
            var gameConfiguration = gameServerDefinition.GameConfiguration ?? throw Error.NotInitializedProperty(gameServerDefinition, nameof(gameServerDefinition.GameConfiguration));
            var dropGenerator = new DefaultDropGenerator(gameConfiguration, Rand.GetRandomizer());
            var mapInitializer = new GameServerMapInitializer(gameServerDefinition, loggerFactory.CreateLogger<GameServerMapInitializer>(), dropGenerator, changeMediator);
            this._gameContext = new GameServerContext(gameServerDefinition, guildServer, eventPublisher, loginServer, friendServer, persistenceContextProvider, mapInitializer, loggerFactory, plugInManager, dropGenerator, changeMediator, mapHostLocator);
            this._gameContext.GameMapCreated += (_, _) => this.OnPropertyChanged(nameof(this.Context));
            this._gameContext.GameMapRemoved += (_, _) => this.OnPropertyChanged(nameof(this.Context));
            this._gameContext.LoggedInPlayerCountChanged += (_, _) => this.OnPropertyChanged(nameof(this.CurrentConnections));
            mapInitializer.PlugInManager = this._gameContext.PlugInManager;
            mapInitializer.PathFinderPool = this._gameContext.PathFinderPool;
        }
        catch (Exception ex)
        {
            this._logger.LogCritical(ex, "Error during map initialization");
            throw;
        }
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets the identifier of the server.
    /// </summary>
    public byte Id { get; }

    /// <inheritdoc />
    public Guid ConfigurationId { get; }

    /// <inheritdoc/>
    public string Description { get; }

    /// <summary>
    /// Gets the server context.
    /// </summary>
    public IGameServerContext Context => this._gameContext;

    /// <inheritdoc/>
    public ServerState ServerState
    {
        get
        {
            return this._serverState;
        }
        set
        {
            if (this._serverState != value)
            {
                this._serverState = value;
                this.OnPropertyChanged();
            }
        }
    }

    /// <inheritdoc />
    public ServerType Type => ServerType.GameServer;

    /// <inheritdoc/>
    public int MaximumConnections => this.Context.ServerConfiguration.MaximumPlayers;

    /// <inheritdoc/>
    /// <remarks>
    /// These are the logged in players, which are limited by <see cref="MaximumConnections"/>.
    /// Connections which are still at the login screen are not included.
    /// </remarks>
    public int CurrentConnections => this.Context.LoggedInPlayerCount;

    /// <inheritdoc/>
    int IManageableServer.Id => this.Id;

    /// <summary>
    /// Adds the listener.
    /// </summary>
    /// <param name="listener">The listener.</param>
    public void AddListener(IGameServerListener listener)
    {
        this._listeners.Add(listener);
        listener.PlayerConnected += this.OnPlayerConnectedAsync;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (this.ServerState == ServerState.Stopped)
        {
            await this.StartAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask StartAsync()
    {
        using var l = await this._lifecycleLock.LockAsync().ConfigureAwait(false);
        using var logScope = this._logger.BeginScope(("GameServer", this.Id));
        if (this._isReplaced)
        {
            this._logger.LogWarning("The game server is not started, because it was replaced by another instance.");
            return;
        }

        if (this.ServerState == ServerState.Started)
        {
            // Another request started it, while this one was waiting.
            return;
        }

        await this.StartCoreAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await this.ShutdownAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask ShutdownAsync()
    {
        using var l = await this._lifecycleLock.LockAsync().ConfigureAwait(false);
        await this.ShutdownCoreAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask GuildChatMessageAsync(uint guildId, string sender, string message)
    {
        string messageSend = message;

        if (!messageSend.StartsWith("@", StringComparison.InvariantCulture))
        {
            messageSend = "@" + message;
        }

        await this._gameContext.ForEachGuildPlayerAsync(guildId, player => player.InvokeViewPlugInAsync<IChatViewPlugIn>(p => p.ChatMessageAsync(messageSend, sender, ChatMessageType.Guild)).AsTask()).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask AllianceChatMessageAsync(uint guildId, string sender, string message)
    {
        string messageSend = message;

        if (!messageSend.StartsWith("@@", StringComparison.InvariantCulture))
        {
            messageSend = "@@" + message;
        }

        await this._gameContext.ForEachAlliancePlayerAsync(guildId, player => player.InvokeViewPlugInAsync<IChatViewPlugIn>(p => p.ChatMessageAsync(messageSend, sender, ChatMessageType.Alliance)).AsTask()).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask WorldChatMessageAsync(string sender, string message)
    {
        await this._gameContext.ForEachPlayerAsync(player => ShowWorldChatMessageAsync(player, sender, message).AsTask()).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask LetterReceivedAsync(LetterHeader letter)
    {
        if (letter.ReceiverName is null)
        {
            throw new InvalidOperationException("Letter ReceiverName must be provided.");
        }

        if (this._gameContext.GetPlayerByCharacterName(letter.ReceiverName) is not { } player)
        {
            return;
        }

        if (player.SelectedCharacter?.Letters.Contains(letter) ?? true)
        {
            // We already know this letter, so we do nothing.
            // This usually never happens, but who knows...
            return;
        }

        // The letter we get here might not be of the right type to be attached
        // to the players context and letter collection.
        // So, we simply load it from the database.
        var loadedLetter = await player.PersistenceContext.GetByIdAsync<LetterHeader>(letter.Id).ConfigureAwait(false);
        if (loadedLetter is null)
        {
            // something went wrong here, this should never happen.
            this._logger.LogError("Couldn't find letter with id {0} on the database: {1}", letter.Id, letter);
            return;
        }

        var letterIndex = player.SelectedCharacter.Letters.IndexOf(loadedLetter);
        if (letterIndex < 0)
        {
            letterIndex = player.SelectedCharacter!.Letters.Count;
            player.SelectedCharacter.Letters.Add(loadedLetter);
        }

        await player.InvokeViewPlugInAsync<IAddToLetterListPlugIn>(p => p.AddToLetterListAsync(letter, (ushort)letterIndex, true)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<bool> DisconnectPlayerAsync(string playerName)
    {
        var player = this._gameContext.GetPlayerByCharacterName(playerName);
        if (player != null)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.DisconnectedByGameMaster)).ConfigureAwait(false);
            await player.DisconnectAsync().ConfigureAwait(false);
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async ValueTask<bool> DisconnectAccountAsync(string accountName)
    {
        if (this._gameContext.OfflinePlayerManager.IsActive(accountName))
        {
            await this._gameContext.OfflinePlayerManager.StopAsync(accountName).ConfigureAwait(false);
            return true;
        }

        var players = await this._gameContext.GetPlayersAsync().ConfigureAwait(false);
        var player = players.FirstOrDefault(p => p.Account?.LoginName == accountName);
        if (player != null)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.DisconnectedByAdmin)).ConfigureAwait(false);

            // Send the client back to the server selection first. A client which just loses its
            // connection while in game may reconnect automatically (e.g. MuMain), and would log in again.
            try
            {
                await player.InvokeViewPlugInAsync<ILogoutPlugIn>(p => p.LogoutAsync(LogoutType.BackToServerSelection)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                this._logger.LogDebug(ex, "Couldn't send {Player} back to the server selection before disconnecting.", player);
            }

            await player.DisconnectAsync().ConfigureAwait(false);
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async ValueTask<bool> BanPlayerAsync(string playerName)
    {
        var player = this._gameContext.GetPlayerByCharacterName(playerName);
        if (player?.Account is not null)
        {
            AccountBan.Set(player.Account, AccountState.TemporarilyBanned, null, null, null);
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TemporaryBanByGameMaster)).ConfigureAwait(false);
            await player.DisconnectAsync().ConfigureAwait(false);
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async ValueTask<bool> AssignGuildToPlayerAsync(string characterName, GuildMemberStatus guildStatus)
    {
        var player = this._gameContext.GetPlayerByCharacterName(characterName);
        if (player is null)
        {
            return false;
        }

        player.GuildStatus = guildStatus;
        await player.ForEachWorldObserverAsync<IAssignPlayersToGuildPlugIn>(p => p.AssignPlayerToGuildAsync(player, true), true).ConfigureAwait(false);
        await this.Context.RegisterGuildMemberAsync(player).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public async ValueTask PlayerAlreadyLoggedInAsync(byte serverId, string loginName)
    {
        var players = await this._gameContext.GetPlayersAsync().ConfigureAwait(false);
        var affectedPlayer = players.FirstOrDefault(p => p.Account?.LoginName == loginName);

        if (affectedPlayer is not null)
        {
            await affectedPlayer.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.LoginAttemptWarning)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public ValueTask SendGlobalMessageAsync(string message, MessageType messageType)
    {
        return this._gameContext.SendGlobalMessageAsync(message, messageType);
    }

    /// <inheritdoc/>
    public async ValueTask FriendRequestAsync(string requester, string receiver)
    {
        if (this._gameContext.GetPlayerByCharacterName(receiver) is { } player)
        {
            await player.InvokeViewPlugInAsync<IShowFriendRequestPlugIn>(p => p.ShowFriendRequestAsync(requester)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask FriendOnlineStateChangedAsync(string player, string friend, int serverId)
    {
        if (this._gameContext.GetPlayerByCharacterName(player) is { } observerPlayer)
        {
            await observerPlayer.InvokeViewPlugInAsync<IFriendStateUpdatePlugIn>(p => p.FriendStateUpdateAsync(friend, serverId)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask InitializeMessengerAsync(MessengerInitializationData initializationData)
    {
        if (this._gameContext.GetPlayerByCharacterName(initializationData.PlayerName) is { } player)
        {
            await player.InvokeViewPlugInAsync<IInitializeMessengerPlugIn>(p => p.InitializeMessengerAsync(initializationData, this.Context.Configuration.MaximumLetters)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask ChatRoomCreatedAsync(ChatServerAuthenticationInfo playerAuthenticationInfo, string friendName)
    {
        if (this._gameContext.GetPlayerByCharacterName(playerAuthenticationInfo.ClientName) is { } player)
        {
            await player.InvokeViewPlugInAsync<IChatRoomCreatedPlugIn>(p => p.ChatRoomCreatedAsync(playerAuthenticationInfo, friendName, true)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask GuildDeletedAsync(uint guildId)
    {
        // The guild has to be removed at last, because the context finds the online members by the guild.
        await this._gameContext.ForEachGuildPlayerAsync(guildId, p => this.RemovePlayerFromGuildAsync(p, false).AsTask()).ConfigureAwait(false);
        await this._gameContext.RemoveGuildAsync(guildId).ConfigureAwait(false);

        //// todo: alliance things?
    }

    /// <inheritdoc/>
    public async ValueTask GuildPlayerKickedAsync(string playerName)
    {
        var player = this._gameContext.GetPlayerByCharacterName(playerName);
        if (player is null)
        {
            return;
        }

        await this.RemovePlayerFromGuildAsync(player).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask AllianceCreatedAsync(uint masterGuildId, uint memberGuildId)
    {
        await this._gameContext.RefreshGuildInfoAsync(memberGuildId).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask AllianceDisbandedAsync(uint masterGuildId, uint memberGuildId)
    {
        await this._gameContext.RefreshGuildInfoAsync(memberGuildId).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask GuildHostilityChangedAsync(uint guildIdA, IReadOnlyList<uint> allianceGuildIdsA, uint guildIdB, IReadOnlyList<uint> allianceGuildIdsB, bool created)
    {
        this._gameContext.UpdateGuildHostility(guildIdA, allianceGuildIdsA, guildIdB, allianceGuildIdsB, created);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<ICapturedConnectionInfo>> GetConnectionsAsync()
    {
        var players = await this._gameContext.GetPlayersAsync().ConfigureAwait(false);
        return players
            .OfType<RemotePlayer>()
            .Select(player => player.Connection is { } connection
                ? new RemotePlayerConnectionInfo(player, connection, this.Id, this.Description, this._observationHandler)
                : null)
            .Where(info => info is not null)
            .Select(info => (ICapturedConnectionInfo)info!)
            .ToList();
    }

    /// <summary>
    /// Creates an instance of <see cref="ServerInfo"/> with the data of this instance.
    /// </summary>
    /// <returns>The created <see cref="ServerInfo"/>.</returns>
    public ServerInfo CreateServerInfo() => new(this.Id, this.Description, this.CurrentConnections, this.MaximumConnections);

    /// <inheritdoc/>
    public override string ToString()
    {
        return $"{this.Id} - [{this.Description}]";
    }

    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Usage", "CA2213:DisposableFieldsShouldBeDisposed", MessageId = "gameContext", Justification = "Null-conditional confuses the code analysis.")]
    public void Dispose()
    {
        (this._gameContext as IDisposable)?.Dispose();
    }

    /// <inheritdoc />
    /// <remarks>
    /// In contrast to <see cref="Dispose"/>, this also stops the periodic tasks of the game context.
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        if (this._gameContext is IAsyncDisposable asyncDisposable)
        {
            await asyncDisposable.DisposeAsync().ConfigureAwait(false);
        }
        else
        {
            this.Dispose();
        }
    }

    /// <summary>
    /// Shows a message of the world chat. A message which was written in Discord is sent as external chat message
    /// to the clients which support it.
    /// </summary>
    private static async ValueTask ShowWorldChatMessageAsync(Player player, string sender, string message)
    {
        if (BridgedChatSender.IsBridged(sender)
            && player.ViewPlugIns.GetPlugIn<IDiscordIntegrationViewPlugIn>() is { } discordView
            && await discordView.TryShowExternalChatMessageAsync(ExternalChatScope.World, BridgedChatSender.GetName(sender), message).ConfigureAwait(false))
        {
            return;
        }

        await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.WorldChatMessage), sender, message).ConfigureAwait(false);
    }

    private async ValueTask ShutdownCoreAsync()
    {
        using var logScope = this._logger.BeginScope(("GameServer", this.Id));
        this.ServerState = ServerState.Stopping;
        this._logger.LogInformation("Server is shutting down. Stopping listener...");
        foreach (var listener in this._listeners)
        {
            listener.Stop();
        }

        // Stop the periodic tasks (bot maintenance, invasions, castle siege, ...) BEFORE
        // disconnecting the players: otherwise a timer tick starting a maintenance pass races the
        // disconnect loop below on the same player instances (save vs. dispose), which surfaces as
        // Npgsql "Can't close, connection is in state Connecting" or ObjectDisposedException errors.
        this._gameContext.StopPeriodicTasks();

        this._logger.LogInformation("Saving all open sessions...");

        // Because disconnecting might directly change the internal player list, we first collect all players.
        var playerList = await this._gameContext.GetPlayersAsync().ConfigureAwait(false);
        await playerList.Select(player => player.DisconnectAsync().AsTask()).WhenAll().ConfigureAwait(false);

        await this.MoveGuestPlayersOffMapsAsync().ConfigureAwait(false);

        this.ServerState = ServerState.Stopped;
        this._logger.LogInformation("Server shutted down.");
    }

    private async ValueTask StartCoreAsync()
    {
        if (this._gameContext.Configuration.ItemPriceDefinitions.Count == 0)
        {
            // Since the item prices are configured by item price definitions, a configuration without any is missing the
            // mandatory update which adds them. The server would sell special items, e.g. jewels, at the price of equipment.
            this._logger.LogError("The game server is not started, because the game configuration has no item price definitions. Apply the pending configuration updates on the update page of the admin panel, and start the server again after reloading the configuration.");
            this.ServerState = ServerState.Stopped;
            return;
        }

        if (!ResolvedItemStatProfile.HasDefaultProfile(this._gameContext.Configuration))
        {
            // The item formulas read the item stat profiles, so a configuration without the profile "default" is missing
            // the mandatory update which adds them. The item formulas would throw for every requirement and every
            // excellent or ancient item.
            this._logger.LogError("The game server is not started, because the game configuration has no item stat profile '{profileName}'. Apply the pending configuration updates on the update page of the admin panel, and start the server again after reloading the configuration.", ItemStatProfile.DefaultName);
            this.ServerState = ServerState.Stopped;
            return;
        }

        if (ResolvedItemStatProfile.GetWearableItemsWithoutProfile(this._gameContext.Configuration) is { Count: > 0 } itemsWithoutProfile)
        {
            const int maximumListedItems = 10;
            var listedItems = string.Join(", ", itemsWithoutProfile.Take(maximumListedItems).Select(item => $"{item.Name} ({item.Group}, {item.Number})"));
            if (itemsWithoutProfile.Count > maximumListedItems)
            {
                listedItems += ", ...";
            }

            this._logger.LogWarning("{count} items which can be worn have no item stat profile, so they have the formulas of the profile '{profileName}' and not the ones of their kind: {items}. Give them the profile of their kind on the admin panel, e.g. 'armor', 'shield' or 'book'.", itemsWithoutProfile.Count, ItemStatProfile.DefaultName, listedItems);
        }

        this.ServerState = ServerState.Starting;
        try
        {
            this._gameContext.AreLoginsPaused = false;
            this._gameContext.ResumePeriodicTasks();
            foreach (var listener in this._listeners)
            {
                await listener.StartAsync().ConfigureAwait(false);
            }

            this.ServerState = ServerState.Started;
        }
        catch (Exception e)
        {
            this._logger.LogError(e, $"Could not start the server listeners: {e.Message}");
            foreach (var listener in this._listeners)
            {
                listener.Stop();
            }

            this._gameContext.StopPeriodicTasks();
            this.ServerState = ServerState.Stopped;
        }
    }

    /// <summary>
    /// Moves the players of other game servers off the maps of this game server, which they entered
    /// because their own game server doesn't host these maps (see <see cref="IMapHostLocator"/>).
    /// They stay connected to their own game server, so they're just warped to their safezone.
    /// Since this game server is not available anymore, they end up on a map of another one.
    /// </summary>
    private async ValueTask MoveGuestPlayersOffMapsAsync()
    {
        var maps = await this._gameContext.GetMapsAsync().ConfigureAwait(false);
        var guestPlayers = maps
            .SelectMany(map => map.GetPlayers())
            .Where(player => player.GameContext != this._gameContext)
            .ToList();
        foreach (var guestPlayer in guestPlayers)
        {
            try
            {
                await guestPlayer.WarpToSafezoneAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                this._logger.LogError(ex, "Error while moving player {0} of another game server off the maps of this game server.", guestPlayer);
            }
        }
    }

    private async ValueTask RemovePlayerFromGuildAsync(Player player, bool unregisterFromContext = true)
    {
        if (unregisterFromContext && player.GuildStatus?.GuildId is not null)
        {
            await this._gameContext.UnregisterGuildMemberAsync(player).ConfigureAwait(false);
        }

        await player.ForEachWorldObserverAsync<IPlayerLeftGuildPlugIn>(p => p.PlayerLeftGuildAsync(player), true).ConfigureAwait(false);
        player.GuildStatus = null;
        await player.InvokeViewPlugInAsync<IGuildKickResultPlugIn>(p => p.GuildKickResultAsync(GuildKickSuccess.KickSucceeded)).ConfigureAwait(false);
    }

    private async ValueTask OnPlayerConnectedAsync(PlayerConnectedEventArgs e)
    {
        var player = e.ConntectedPlayer;
        this._observationHandler?.Watch(player);
        await this._gameContext.AddPlayerAsync(player).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IShowLoginWindowPlugIn>(p => p.ShowLoginWindowAsync()).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        e.ConntectedPlayer.PlayerDisconnected += this.OnPlayerDisconnectedAsync;
    }

    private async ValueTask OnPlayerDisconnectedAsync(Player remotePlayer)
    {
        if (!remotePlayer.IsTemplatePlayer)
        {
            await this.SetOfflineAtLoginServerAsync(remotePlayer).ConfigureAwait(false);
        }

        await remotePlayer.DisposeAsync().ConfigureAwait(false);
    }

    private async ValueTask SetOfflineAtLoginServerAsync(Player player)
    {
        try
        {
            // The registration is used instead of the account, because the player may be disconnected
            // after the login server accepted its login, but before the account was assigned.
            if (player.ReleaseLoginServerRegistration() is { } loginName)
            {
                await this.Context.LoginServer.LogOffAsync(loginName, this.Id).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            this._logger.LogError($"Couldn't set offline state at login server. Player: {this}", ex);
        }
    }

    private async ValueTask SaveSessionOfPlayerAsync(Player player)
    {
        try
        {
            if (!await player.SaveProgressAsync().ConfigureAwait(false))
            {
                this._logger.LogWarning($"Could not save session of player {player}");
            }
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Couldn't Save at Disconnect. Player: {player}", this);

            // TODO: Log Character/Account values, to be able to restore players data if necessary.
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}