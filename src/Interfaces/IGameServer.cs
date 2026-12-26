// <copyright file="IGameServer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// Interface for the inter-server communication.
/// </summary>
public interface IGameServer : IManageableServer, IFriendSystemSubscriber
{
    /// <summary>
    /// Sends a chat message to all connected guild members.
    /// </summary>
    /// <param name="guildId">The guild identifier.</param>
    /// <param name="sender">The sender character name.</param>
    /// <param name="message">The message which should be sent.</param>
    ValueTask GuildChatMessageAsync(uint guildId, string sender, string message);

    /// <summary>
    /// Notifies the game server that a guild got deleted.
    /// </summary>
    /// <param name="guildId">The guild identifier.</param>
    ValueTask GuildDeletedAsync(uint guildId);

    /// <summary>
    /// Notifies the game server that a guild member got removed from a guild.
    /// </summary>
    /// <param name="playerName">Name of the player which got removed from a guild.</param>
    ValueTask GuildPlayerKickedAsync(string playerName);

    /// <summary>
    /// Sends a chat message to all connected alliance members.
    /// </summary>
    /// <param name="guildId">The guild identifier.</param>
    /// <param name="sender">The sender character name.</param>
    /// <param name="message">The message.</param>
    ValueTask AllianceChatMessageAsync(uint guildId, string sender, string message);

    /// <summary>
    /// Sends a message of the world chat to all connected players.
    /// </summary>
    /// <param name="sender">The sender, e.g. the character name.</param>
    /// <param name="message">The message.</param>
    ValueTask WorldChatMessageAsync(string sender, string message);

    /// <summary>
    /// Sends a global message to all connected players with the specified message type.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="messageType">Type of the message.</param>
    ValueTask SendGlobalMessageAsync(string message, MessageType messageType);

    /// <summary>
    /// Disconnects the player from the game.
    /// </summary>
    /// <param name="playerName">Name of the player.</param>
    /// <returns>True, if the player has been disconnected; False, otherwise.</returns>
    ValueTask<bool> DisconnectPlayerAsync(string playerName);

    /// <summary>
    /// Disconnects the account from the game.
    /// </summary>
    /// <param name="accountName">Name of the account.</param>
    /// <returns>True, if the account has been disconnected; False, otherwise.</returns>
    ValueTask<bool> DisconnectAccountAsync(string accountName);

    /// <summary>
    /// Bans the player from the game.
    /// </summary>
    /// <param name="playerName">Name of the player.</param>
    /// <returns>True, if the player has been banned; False, otherwise.</returns>
    ValueTask<bool> BanPlayerAsync(string playerName);

    /// <summary>
    /// Assigns the guild to the player.
    /// </summary>
    /// <param name="characterName">Name of the character.</param>
    /// <param name="guildStatus">The guild status of the character.</param>
    /// <returns><c>true</c>, if the player was found on this server; otherwise, <c>false</c>.</returns>
    ValueTask<bool> AssignGuildToPlayerAsync(string characterName, GuildMemberStatus guildStatus);

    /// <summary>
    /// Notifies that a client tried to log into an already logged-in account.
    /// The connected player can be notified about that.
    /// </summary>
    /// <param name="serverId">The identifier of the server on which the client tried to enter.</param>
    /// <param name="loginName">The login name.</param>
    ValueTask PlayerAlreadyLoggedInAsync(byte serverId, string loginName);

    /// <summary>
    /// Notifies the game server that an alliance between two guilds has been created.
    /// </summary>
    /// <param name="masterGuildId">The master guild identifier.</param>
    /// <param name="memberGuildId">The member guild identifier.</param>
    ValueTask AllianceCreatedAsync(uint masterGuildId, uint memberGuildId);

    /// <summary>
    /// Notifies the game server that an alliance between two guilds has been disbanded.
    /// </summary>
    /// <param name="masterGuildId">The master guild identifier.</param>
    /// <param name="memberGuildId">The member guild identifier.</param>
    ValueTask AllianceDisbandedAsync(uint masterGuildId, uint memberGuildId);

    /// <summary>
    /// Notifies the game server that the hostility between two guilds (or alliances) has changed.
    /// </summary>
    /// <param name="guildIdA">The identifier of the first guild.</param>
    /// <param name="allianceGuildIdsA">The affected guild IDs on the first side, including all alliance members for a direct hostility change.</param>
    /// <param name="guildIdB">The identifier of the second guild.</param>
    /// <param name="allianceGuildIdsB">The affected guild IDs on the second side. Membership reconciliation may send a single changed pair.</param>
    /// <param name="created"><c>true</c> if hostility was created; <c>false</c> if it was removed.</param>
    ValueTask GuildHostilityChangedAsync(uint guildIdA, IReadOnlyList<uint> allianceGuildIdsA, uint guildIdB, IReadOnlyList<uint> allianceGuildIdsB, bool created);
}
