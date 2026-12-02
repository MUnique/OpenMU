// <copyright file="FriendServer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.FriendServer;

using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using Nito.AsyncEx;

/// <summary>
/// The friend server which manages the friend list with chat and letter system.
/// </summary>
public class FriendServer : IFriendServer
{
    private readonly IPersistenceContextProvider _persistenceContextProvider;
    private readonly ILogger<FriendServer> _logger;
    private readonly IFriendNotifier _friendNotifier;
    private readonly IChatServer _chatServer;

    /// <summary>
    /// Serializes friend deletions, so that deleting an already deleted friendship is a no-op.
    /// </summary>
    private readonly AsyncLock _friendDeletionLock = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="FriendServer" /> class.
    /// </summary>
    /// <param name="friendNotifier">The friend notifier.</param>
    /// <param name="chatServer">The chat server.</param>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="logger">The logger.</param>
    public FriendServer(IFriendNotifier friendNotifier, IChatServer chatServer, IPersistenceContextProvider persistenceContextProvider, ILogger<FriendServer> logger)
    {
        this._friendNotifier = friendNotifier;
        this._chatServer = chatServer;
        this._persistenceContextProvider = persistenceContextProvider;
        this._logger = logger;
        this.OnlineFriends = new ConcurrentDictionary<string, OnlineFriend>();
    }

    /// <summary>
    /// Gets the server id which represents being offline.
    /// </summary>
    public static int OfflineServerId { get; } = (int)SpecialServerId.Offline;

    /// <summary>
    /// Gets the server id which represents being invisible (=offline to other players).
    /// </summary>
    public static int InvisibleServerId { get; } = (int)SpecialServerId.Invisible;

    /// <summary>
    /// Gets the online friends dictionary. The key is the name of the character of the corresponding OnlineFriend object.
    /// </summary>
    protected ConcurrentDictionary<string, OnlineFriend> OnlineFriends { get; }

    /// <inheritdoc/>
    public ValueTask ForwardLetterAsync(LetterHeader letter)
    {
        return this._friendNotifier.LetterReceivedAsync(letter);
    }

    /// <inheritdoc/>
    public async ValueTask<bool> FriendRequestAsync(string playerName, string friendName)
    {
        var saveSuccess = true;
        bool friendIsNew;
        using (var context = this._persistenceContextProvider.CreateNewFriendServerContext())
        {
            var friend = await context.GetFriendByNamesAsync(playerName, friendName).ConfigureAwait(false);
            friendIsNew = friend is null;
            if (friendIsNew)
            {
                friend = await context.CreateNewFriendAsync(playerName, friendName).ConfigureAwait(false);
                friend.Accepted = false;
                friend.RequestOpen = true;
                saveSuccess = await context.SaveChangesAsync().ConfigureAwait(false);
            }
        }

        if (saveSuccess && this.OnlineFriends.TryGetValue(friendName, out var onlineFriend))
        {
            // Friend is online, so we directly send him a request.
            await this._friendNotifier.FriendRequestAsync(playerName, friendName, onlineFriend.ServerId).ConfigureAwait(false);
        }

        return friendIsNew && saveSuccess;
    }

    /// <inheritdoc/>
    public ValueTask<byte?> GetOnlineServerIdAsync(string characterName)
    {
        return ValueTask.FromResult(
            this.OnlineFriends.TryGetValue(characterName, out var onlineFriend) && !onlineFriend.IsInvisibleOrOffline
                ? (byte?)onlineFriend.ServerId
                : null);
    }

    /// <inheritdoc/>
    public async ValueTask<bool> IsFriendAsync(string characterName, string friendName)
    {
        if (this.OnlineFriends.TryGetValue(characterName, out var player)
            && this.OnlineFriends.TryGetValue(friendName, out var friend))
        {
            return player.HasSubscriber(friend);
        }

        using var context = this._persistenceContextProvider.CreateNewFriendServerContext();
        var friendEntry = await context.GetFriendByNamesAsync(characterName, friendName).ConfigureAwait(false);
        return friendEntry?.Accepted == true;
    }

    /// <inheritdoc/>
    public async ValueTask DeleteFriendAsync(string name, string friendName)
    {
        if (this.OnlineFriends.TryGetValue(name, out var player) && this.OnlineFriends.TryGetValue(friendName, out var friend))
        {
            player.RemoveSubscriber(friend);
            friend.RemoveSubscriber(player);
        }

        // The lock makes the deletion idempotent within this server. Requests which are handled by another
        // friend server instance are still covered by the persistence layer, which drops entries whose
        // row is gone instead of failing the save.
        using var l = await this._friendDeletionLock.LockAsync().ConfigureAwait(false);
        using var context = this._persistenceContextProvider.CreateNewFriendServerContext();
        await context.DeleteAsync(name, friendName).ConfigureAwait(false);
        await context.DeleteAsync(friendName, name).ConfigureAwait(false);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask FriendResponseAsync(string characterName, string friendName, bool accepted)
    {
        using var context = this._persistenceContextProvider.CreateNewFriendServerContext();
        var requester = await context.GetFriendByNamesAsync(characterName: friendName, friendName: characterName).ConfigureAwait(false);
        if (requester is null)
        {
            return;
        }

        requester.RequestOpen = false;
        requester.Accepted = accepted;

        if (accepted)
        {
            var responder = await context.GetFriendByNamesAsync(characterName, friendName).ConfigureAwait(false) ?? await context.CreateNewFriendAsync(characterName, friendName).ConfigureAwait(false);
            responder.RequestOpen = false;
            responder.Accepted = true;
            await context.SaveChangesAsync().ConfigureAwait(false);
            this.AddSubscriptions(friendName, characterName);
        }
        else
        {
            await context.SaveChangesAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask CreateChatRoomAsync(string playerName, string friendName)
    {
        if (!this.OnlineFriends.TryGetValue(playerName, out var player))
        {
            return;
        }

        if (!this.OnlineFriends.TryGetValue(friendName, out var friend))
        {
            return;
        }

        if (!friend.HasSubscriber(player))
        {
            return;
        }

        // TODO: Remove direct dependency to the chat server.
        //       Instead of calling the chat server directly here, we could publish a request
        //       to create the chat room to an pub/sub-system. An available chat server could then
        //       process the request and notify the corresponding game servers.
        var roomId = await this._chatServer.CreateChatRoomAsync().ConfigureAwait(false);
        if (await this._chatServer.RegisterClientAsync(roomId, playerName).ConfigureAwait(false) is { } authenticationInfoPlayer)
        {
            await this._friendNotifier.ChatRoomCreatedAsync(player.ServerId, authenticationInfoPlayer, friendName).ConfigureAwait(false);
        }

        if (await this._chatServer.RegisterClientAsync(roomId, friendName).ConfigureAwait(false) is { } authenticationInfoFriend)
        {
            await this._friendNotifier.ChatRoomCreatedAsync(friend.ServerId, authenticationInfoFriend, playerName).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<bool> InviteFriendToChatRoomAsync(string selectedCharacterName, string friendName, ushort roomNumber)
    {
        if (!this.OnlineFriends.TryGetValue(selectedCharacterName, out var player))
        {
            return false;
        }

        if (!this.OnlineFriends.TryGetValue(friendName, out var friend))
        {
            return false;
        }

        if (!friend.HasSubscriber(player))
        {
            return false;
        }

        if (friend.IsInvisibleOrOffline)
        {
            return false;
        }

        var authenticationInfoFriend = await this._chatServer.RegisterClientAsync(roomNumber, friendName).ConfigureAwait(false);
        if (authenticationInfoFriend is not null)
        {
            await this._friendNotifier.ChatRoomCreatedAsync(friend.ServerId, authenticationInfoFriend, selectedCharacterName).ConfigureAwait(false);
            return true;
        }

        return false;
    }

    /// <remarks>Note, that the ServerId is not filled by this implementation. The player will receive it separately when the subscription is created.</remarks>
    /// <inheritdoc/>
    public async ValueTask PlayerEnteredGameAsync(byte serverId, Guid characterId, string characterName)
    {
        using var context = this._persistenceContextProvider.CreateNewFriendServerContext();
        var friends = await context.GetFriendNamesAsync(characterId).ConfigureAwait(false);
        var requesters = await context.GetOpenFriendRequesterNamesAsync(characterId).ConfigureAwait(false);
        var initializationData = new MessengerInitializationData(
            characterName,
            friends.ToImmutableList(),
            requesters.ToImmutableList());

        try
        {
            await this._friendNotifier.InitializeMessengerAsync(serverId, initializationData).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Unexpected error when notifying about messenger initialization. Server id {serverId}, CharacterId {characterId}, CharacterName '{characterName}'.", serverId, characterId, characterName);
        }

        try
        {
            await this.SetOnlineStateAsync(characterId, characterName, serverId, context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Unexpected error when changing the online state. Server id {serverId}, CharacterId {characterId}, CharacterName '{characterName}'.", serverId, characterId, characterName);
        }
    }

    /// <inheritdoc/>
    public async ValueTask PlayerLeftGameAsync(Guid characterId, string characterName)
    {
        await this.SetOnlineStateAsync(characterId, characterName, OfflineServerId, null).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask SetPlayerVisibilityStateAsync(byte serverId, Guid characterId, string characterName, bool isVisible)
    {
        await this.SetOnlineStateAsync(characterId, characterName, isVisible ? serverId : InvisibleServerId, null).ConfigureAwait(false);
    }

    private async ValueTask SetOnlineStateAsync(Guid characterId, string characterName, int serverId, IFriendServerContext? usedContext)
    {
        if (!this.OnlineFriends.TryGetValue(characterName, out var observer))
        {
            if (serverId == InvisibleServerId || serverId == OfflineServerId)
            {
                return;
            }

            var candidate = new OnlineFriend(this._friendNotifier, characterName)
            {
                ServerId = serverId,
            };
            observer = this.OnlineFriends.GetOrAdd(characterName, candidate);
            if (!ReferenceEquals(observer, candidate))
            {
                candidate.Dispose();
                observer.ChangeServer(serverId == InvisibleServerId ? OfflineServerId : serverId);
                return;
            }

            IFriendServerContext? newContext = null;
            var context = usedContext ?? (newContext = this._persistenceContextProvider.CreateNewFriendServerContext());

            try
            {
                var friends = await context.GetFriendsAsync(characterId).ConfigureAwait(false);
                this.AddSubscriptions(friends);
            }
            finally
            {
                newContext?.Dispose();
            }
        }

        observer.ChangeServer(serverId == InvisibleServerId ? OfflineServerId : serverId);

        if (serverId == OfflineServerId)
        {
            this.OnlineFriends.TryRemove(observer.PlayerName, out _);
            observer.OnCompleted();
        }
    }

    private void AddSubscriptions(IEnumerable<FriendViewItem> friends)
    {
        foreach (var friendConnection in friends)
        {
            if (!friendConnection.Accepted || friendConnection.RequestOpen)
            {
                continue;
            }

            if (this.OnlineFriends.TryGetValue(friendConnection.FriendName, out var onlineFriend)
                && this.OnlineFriends.TryGetValue(friendConnection.CharacterName, out var characterFriend))
            {
                characterFriend.AddSubscription(onlineFriend.Subscribe(characterFriend));
                characterFriend.OnNext(onlineFriend);

                onlineFriend.AddSubscription(characterFriend.Subscribe(onlineFriend));
                onlineFriend.OnNext(characterFriend);
            }
        }
    }

    private void AddSubscriptions(string requester, string responder)
    {
        if (!this.OnlineFriends.TryGetValue(responder, out var responderFriend))
        {
            return;
        }

        if (this.OnlineFriends.TryGetValue(requester, out var requesterFriend))
        {
            responderFriend.AddSubscription(requesterFriend.Subscribe(responderFriend));
            requesterFriend.AddSubscription(responderFriend.Subscribe(requesterFriend));

            // inform both about their online server ids:
            responderFriend.OnNext(requesterFriend);
            requesterFriend.OnNext(responderFriend);
        }
    }
}
