// <copyright file="GuildServer.Administration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GuildServer;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;

using Guild = MUnique.OpenMU.DataModel.Entities.Guild;

/// <content>
/// The administrative changes. They work on the same loaded guilds as the requests of the game servers, so that
/// the online members see the changes, and later saves of the guild don't revert them.
/// </content>
public partial class GuildServer : IGuildServerAdministration
{
    private static readonly GuildAdminResult GuildNotFound = GuildAdminResult.Refused("The guild doesn't exist anymore.");
    private static readonly GuildAdminResult NotSaved = GuildAdminResult.Refused("The change could not be saved. The log of the guild server contains the details.");

    /// <inheritdoc/>
    public ValueTask<GuildAdminResult> ChangeNoticeAsync(Guid guildId, string notice)
    {
        return this.AdministrateAsync(guildId, null, async (guild, _) =>
        {
            var previousNotice = guild.Guild.Notice;
            guild.Guild.Notice = notice;
            var isSaved = false;
            try
            {
                isSaved = await guild.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
            }
            finally
            {
                if (!isSaved)
                {
                    guild.Guild.Notice = previousNotice;
                }
            }

            return isSaved ? GuildAdminResult.Success : NotSaved;
        });
    }

    /// <inheritdoc/>
    public async ValueTask<GuildAdminResult> AddMemberAsync(Guid guildId, Guid characterId, string characterName, byte? serverId)
    {
        uint? runtimeGuildId = null;
        var result = await this.AdministrateAsync(guildId, null, async (guild, _) =>
        {
            using (var context = this._persistenceContextProvider.CreateNewGuildContext())
            {
                if (await context.GetByIdAsync<GuildMember>(characterId).ConfigureAwait(false) is not null)
                {
                    return GuildAdminResult.Refused("The character is already a member of a guild.");
                }
            }

            if (!await this.CreateGuildMemberCoreAsync(guild.Id, characterId, characterName, GuildPosition.NormalMember, serverId ?? OfflineServerId).ConfigureAwait(false))
            {
                return NotSaved;
            }

            runtimeGuildId = guild.Id;
            return GuildAdminResult.Success;
        }).ConfigureAwait(false);

        if (runtimeGuildId is { } id && serverId is { } onlineServerId)
        {
            await this.AssignNewMemberAsync(id, characterId, characterName, GuildPosition.NormalMember, onlineServerId).ConfigureAwait(false);
        }

        return result;
    }

    /// <inheritdoc/>
    public ValueTask<GuildAdminResult> RemoveMemberAsync(Guid guildId, Guid characterId)
    {
        return this.AdministrateMemberAsync(
            guildId,
            characterId,
            async (guild, _) => await this.RemoveMemberAsync(guild, characterId).ConfigureAwait(false) ? GuildAdminResult.Success : NotSaved);
    }

    /// <inheritdoc/>
    public ValueTask<GuildAdminResult> ChangeMemberPositionAsync(Guid guildId, Guid characterId, GuildPosition position, int masterTotalLevel)
    {
        return this.AdministrateMemberAsync(guildId, characterId, async (guild, member) =>
        {
            if (!IsRoleAssignable(position))
            {
                return GuildAdminResult.Refused("The position can't be assigned.");
            }

            if (!this.CheckRoleLimits(guild, guild.Id, characterId, characterId.ToString(), position, GuildRoleLimits.MaxBattleMasterCount(masterTotalLevel)))
            {
                return GuildAdminResult.Refused("The guild already has the maximum number of members in this position.");
            }

            return await this.ApplyPositionChangeAsync(guild.Id, guild, member, position).ConfigureAwait(false)
                ? GuildAdminResult.Success
                : NotSaved;
        });
    }

    /// <inheritdoc/>
    public ValueTask<GuildAdminResult> ChangeGuildMasterAsync(Guid guildId, Guid characterId, int masterTotalLevel)
    {
        return this.AdministrateMemberAsync(guildId, characterId, async (guild, member) =>
        {
            var battleMasters = guild.Members.Count(m => m.Value.PlayerPosition == GuildPosition.BattleMaster && m.Key != characterId);
            if (battleMasters > GuildRoleLimits.MaxBattleMasterCount(masterTotalLevel))
            {
                return GuildAdminResult.Refused("The guild has more battle masters than the level of the new guild master allows.");
            }

            var previousMaster = guild.Guild.Members.FirstOrDefault(m => m.Status == GuildPosition.GuildMaster);
            return await this.TransferLeadershipAsync(guild, member, previousMaster).ConfigureAwait(false)
                ? GuildAdminResult.Success
                : NotSaved;
        });
    }

    /// <inheritdoc/>
    public ValueTask<GuildAdminResult> JoinAllianceAsync(Guid masterGuildId, Guid guildId, int maximumAllianceSize)
    {
        return this.AdministrateAsync(masterGuildId, guildId, async (master, guild) =>
        {
            if (master.Guild.AllianceGuild is not null && !IsAllianceMaster(master.Guild))
            {
                return GuildAdminResult.Refused("Only the guild which leads an alliance can add other guilds.");
            }

            var allianceGuilds = await this.LoadAllianceGuildsCoreAsync(master.Id).ConfigureAwait(false);
            if (maximumAllianceSize > 0 && Math.Max(allianceGuilds.Count, 1) >= maximumAllianceSize)
            {
                return GuildAdminResult.Refused("The alliance already has the maximum number of guilds.");
            }

            return await this.CreateAllianceCoreAsync(master.Id, guild!.Id).ConfigureAwait(false) switch
            {
                AllianceCreationResult.Success => GuildAdminResult.Success,
                AllianceCreationResult.TargetGuildAlreadyInAlliance => GuildAdminResult.Refused("The guild is already in an alliance."),
                _ => NotSaved,
            };
        });
    }

    /// <inheritdoc/>
    public ValueTask<GuildAdminResult> LeaveAllianceAsync(Guid guildId)
    {
        return this.AdministrateAsync(guildId, null, async (guild, _) =>
        {
            if (guild.Guild.AllianceGuild is null)
            {
                return GuildAdminResult.Refused("The guild isn't in an alliance.");
            }

            return await this.RemoveAllianceCoreAsync(guild.Id).ConfigureAwait(false) ? GuildAdminResult.Success : NotSaved;
        });
    }

    /// <inheritdoc/>
    public ValueTask<GuildAdminResult> ChangeRivalryAsync(Guid guildId, Guid rivalGuildId, bool create)
    {
        return this.AdministrateAsync(guildId, rivalGuildId, async (guild, rival) =>
        {
            if (create && (guild.Guild.Hostility is not null || rival!.Guild.Hostility is not null))
            {
                return GuildAdminResult.Refused("One of the guilds already has a rival.");
            }

            if (create && GetRelationshipGroupId(guild.Guild) == GetRelationshipGroupId(rival!.Guild))
            {
                return GuildAdminResult.Refused("The guilds are in the same alliance.");
            }

            if (!create && !IsHostileTo(guild.Guild, rival!.Guild) && !IsHostileTo(rival.Guild, guild.Guild))
            {
                return GuildAdminResult.Refused("The guilds aren't rivals.");
            }

            return await this.SetHostilityCoreAsync(guild.Id, rival!.Id, create).ConfigureAwait(false) ? GuildAdminResult.Success : NotSaved;
        });
    }

    /// <inheritdoc/>
    public ValueTask<GuildAdminResult> DisbandAsync(Guid guildId)
    {
        return this.AdministrateAsync(guildId, null, async (guild, _) =>
            await this.DeleteGuildCoreAsync(guild).ConfigureAwait(false) ? GuildAdminResult.Success : NotSaved);
    }

    private static bool IsHostileTo(Guild guild, Guild other) => guild.Hostility is Guild hostility && hostility.Id == other.Id;

    private ValueTask<GuildAdminResult> AdministrateMemberAsync(Guid guildId, Guid characterId, Func<GuildContainer, GuildMember, ValueTask<GuildAdminResult>> change)
    {
        return this.AdministrateAsync(guildId, null, async (guild, _) =>
        {
            if (guild.Guild.Members.FirstOrDefault(m => m.Id == characterId) is not { } member)
            {
                return GuildAdminResult.Refused("The character isn't a member of the guild anymore.");
            }

            return member.Status == GuildPosition.GuildMaster
                ? GuildAdminResult.Refused("The character is the guild master. Transfer the leadership to another member first, or disband the guild.")
                : await change(guild, member).ConfigureAwait(false);
        });
    }

    private async ValueTask<GuildAdminResult> AdministrateAsync(Guid guildId, Guid? otherGuildId, Func<GuildContainer, GuildContainer?, ValueTask<GuildAdminResult>> change)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        var previouslyLoaded = this._guildDictionary.Keys.ToHashSet();
        try
        {
            if (await this.GetOrCreateGuildContainerCoreAsync(guildId).ConfigureAwait(false) is not { } guild)
            {
                return GuildNotFound;
            }

            var other = otherGuildId is { } otherId ? await this.GetOrCreateGuildContainerCoreAsync(otherId).ConfigureAwait(false) : null;
            if (otherGuildId is not null && other is null)
            {
                return GuildNotFound;
            }

            return ReferenceEquals(guild, other)
                ? GuildAdminResult.Refused("Two different guilds are required.")
                : await change(guild, other).ConfigureAwait(false);
        }
        finally
        {
            // Without an online member, nothing would ever unload the guilds which were just loaded for the change.
            foreach (var loadedGuild in this._guildDictionary.Values.Where(guild => !previouslyLoaded.Contains(guild.Id)).ToList())
            {
                await this.UnloadUnusedGuildCoreAsync(loadedGuild).ConfigureAwait(false);
            }
        }
    }
}
