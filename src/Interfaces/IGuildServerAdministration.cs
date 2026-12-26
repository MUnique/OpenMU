// <copyright file="IGuildServerAdministration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// Administrative changes of guilds. The guild server owns the guilds, so it has to make the changes,
/// no matter if members are online or not.
/// </summary>
/// <remarks>
/// All guilds are addressed by their persistent identifiers, because guilds without online members have no
/// runtime identifier. Internal server channel: public front ends must authorize and audit the changes
/// before calling it.
/// </remarks>
public interface IGuildServerAdministration
{
    /// <summary>
    /// Changes the notice of a guild.
    /// </summary>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <param name="notice">The new notice; empty to remove it.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> ChangeNoticeAsync(Guid guildId, string notice);

    /// <summary>
    /// Adds a character as a normal member to a guild.
    /// </summary>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <param name="characterId">The character identifier.</param>
    /// <param name="characterName">The name of the character.</param>
    /// <param name="serverId">The game server on which the character currently plays, if any.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> AddMemberAsync(Guid guildId, Guid characterId, string characterName, byte? serverId);

    /// <summary>
    /// Removes a member, except the guild master.
    /// </summary>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <param name="characterId">The character identifier.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> RemoveMemberAsync(Guid guildId, Guid characterId);

    /// <summary>
    /// Changes the position of a member, except the guild master, within the <see cref="GuildRoleLimits"/>.
    /// </summary>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <param name="characterId">The character identifier.</param>
    /// <param name="position">The new position.</param>
    /// <param name="masterTotalLevel">The combined normal and master level of the guild master.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> ChangeMemberPositionAsync(Guid guildId, Guid characterId, GuildPosition position, int masterTotalLevel);

    /// <summary>
    /// Makes a member the guild master. The previous guild master becomes a normal member.
    /// </summary>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <param name="characterId">The character identifier of the new guild master.</param>
    /// <param name="masterTotalLevel">The combined normal and master level of the new guild master.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> ChangeGuildMasterAsync(Guid guildId, Guid characterId, int masterTotalLevel);

    /// <summary>
    /// Adds a guild to an alliance. When the master guild has no alliance yet, it's created.
    /// </summary>
    /// <param name="masterGuildId">The persistent identifier of the guild which leads the alliance.</param>
    /// <param name="guildId">The persistent identifier of the guild which joins the alliance.</param>
    /// <param name="maximumAllianceSize">The maximum number of guilds in the alliance; 0, if it isn't limited.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> JoinAllianceAsync(Guid masterGuildId, Guid guildId, int maximumAllianceSize);

    /// <summary>
    /// Removes a guild from its alliance. When it leads the alliance, the alliance is dissolved.
    /// </summary>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> LeaveAllianceAsync(Guid guildId);

    /// <summary>
    /// Creates or removes the rivalry between two guilds.
    /// </summary>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <param name="rivalGuildId">The persistent identifier of the other guild.</param>
    /// <param name="create">If set to <c>true</c>, the rivalry is created; otherwise, it's removed.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> ChangeRivalryAsync(Guid guildId, Guid rivalGuildId, bool create);

    /// <summary>
    /// Disbands a guild.
    /// </summary>
    /// <param name="guildId">The persistent guild identifier.</param>
    /// <returns>The result.</returns>
    ValueTask<GuildAdminResult> DisbandAsync(Guid guildId);
}
