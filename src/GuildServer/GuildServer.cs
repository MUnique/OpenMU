// <copyright file="GuildServer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GuildServer;

using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using Nito.AsyncEx;
using Guild = MUnique.OpenMU.DataModel.Entities.Guild;
using GuildMember = MUnique.OpenMU.DataModel.Entities.GuildMember;

/// <summary>
/// GuildServer which is managing the guilds. All Guilds of online guild members will be cached here.
/// The server needs to be aware when characters leave or enter the world, so a connection to a
/// GameServer is required.
/// </summary>
public partial class GuildServer : IGuildServer
{
    /// <summary>
    /// The server id value that is used to indicate that the guild member is offline.
    /// </summary>
    public static readonly byte OfflineServerId = 0xFF;

    private readonly ILogger<GuildServer> _logger;

    // Serialize relationship changes and runtime-id lifecycles with their notifications.
    // This lock is not reentrant; internal load/disband methods require the caller to hold it.
    private readonly AsyncLock _relationshipChangeLock = new();
    private readonly ConcurrentDictionary<Guid, byte> _fullyLoadedAllianceIds = new();
    private readonly IDictionary<uint, GuildContainer> _guildDictionary;
    private readonly IDictionary<Guid, uint> _guildIdMapping;
    private readonly IdGenerator _idGenerator;
    private readonly AsyncLock _inactiveGuildMasterLock = new();
    private readonly IGuildChangePublisher _changePublisher;
    private readonly IPersistenceContextProvider _persistenceContextProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="GuildServer" /> class.
    /// </summary>
    /// <param name="changePublisher">The change publisher.</param>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="logger">The logger.</param>
    public GuildServer(IGuildChangePublisher changePublisher, IPersistenceContextProvider persistenceContextProvider, ILogger<GuildServer> logger)
    {
        this._changePublisher = changePublisher;
        this._persistenceContextProvider = persistenceContextProvider;
        this._logger = logger;
        this._guildDictionary = new ConcurrentDictionary<uint, GuildContainer>();
        this._idGenerator = new IdGenerator(1, int.MaxValue)
        {
            ReUseSetting = IdGenerator.ReUsePolicy.ReUseWhenExceeded,
        };
        this._guildIdMapping = new ConcurrentDictionary<Guid, uint>();
    }

    /// <inheritdoc/>
    public async ValueTask<bool> GuildExistsAsync(string guildName)
    {
        using var context = this._persistenceContextProvider.CreateNewGuildContext();
        return await context.GuildWithNameExistsAsync(guildName).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask<Interfaces.Guild?> GetGuildAsync(uint guildId)
    {
        if (this._guildDictionary.TryGetValue(guildId, out var guild))
        {
            return guild.Guild;
        }

        return null;
    }

    /// <inheritdoc/>
    public async ValueTask<uint> GetGuildIdAsync(Guid guildId)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        return await this.GetOrCreateGuildContainerCoreAsync(guildId).ConfigureAwait(false) is { } guild
            ? guild.Id
            : 0;
    }

    /// <inheritdoc/>
    public ValueTask<Guid?> GetPersistentGuildIdAsync(uint guildId)
    {
        return ValueTask.FromResult(
            this._guildDictionary.TryGetValue(guildId, out var guild)
                ? (Guid?)guild.Guild.Id
                : null);
    }

    /// <inheritdoc/>
    public async ValueTask<Guid?> GetPersistentGuildIdByNameAsync(string guildName)
    {
        using var context = this._persistenceContextProvider.CreateNewGuildContext();
        return await context.GetPersistentGuildIdByNameAsync(guildName).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask<string?> GetPersistentGuildNameAsync(Guid guildId)
    {
        var guildNames = await this.GetPersistentGuildNamesAsync([guildId]).ConfigureAwait(false);
        return guildNames.GetValueOrDefault(guildId);
    }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyDictionary<Guid, string>> GetPersistentGuildNamesAsync(IReadOnlyCollection<Guid> guildIds)
    {
        using var context = this._persistenceContextProvider.CreateNewGuildContext();
        return await context.GetPersistentGuildNamesAsync(guildIds).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public ValueTask<Guid?> GetPersistentAllianceMasterGuildIdAsync(uint guildId)
    {
        if (!this._guildDictionary.TryGetValue(guildId, out var guild))
        {
            return ValueTask.FromResult<Guid?>(null);
        }

        return ValueTask.FromResult<Guid?>(
            guild.Guild.AllianceGuild is Guild allianceMaster
                ? allianceMaster.Id
                : guild.Guild.Id);
    }

    /// <inheritdoc/>
    public async ValueTask<uint> GetGuildIdByNameAsync(string guildName)
    {
        var guild = this._guildDictionary
            .FirstOrDefault(x => x.Value.Guild.Name!.Equals(guildName, StringComparison.OrdinalIgnoreCase));

        return guild.Key;
    }

    /// <inheritdoc />
    public async ValueTask IncreaseGuildScoreAsync(uint guildId, int amount)
    {
        if (amount > 0
            && this._guildDictionary.TryGetValue(guildId, out var guildContainer))
        {
            guildContainer.Guild.Score += amount;
            await guildContainer.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask<bool> CreateGuildAsync(string name, string masterName, Guid masterId, byte[] logo, byte serverId)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        var context = this._persistenceContextProvider.CreateNewGuildContext();

        var guild = context.CreateNew<Guild>();
        guild.Name = name;
        guild.Logo = logo;

        var masterGuildMemberInfo = context.CreateNew<GuildMember>(masterId);
        masterGuildMemberInfo.Status = GuildPosition.GuildMaster;
        masterGuildMemberInfo.GuildId = guild.Id;
        guild.Members.Add(masterGuildMemberInfo);

        if (await context.SaveChangesAsync().ConfigureAwait(false))
        {
            var container = this.CreateGuildContainer(guild, context);
            container.SetServerId(masterId, serverId);
            container.Members[masterId].PlayerName = masterName;
            var status = new GuildMemberStatus(container.Id, GuildPosition.GuildMaster);
            await this._changePublisher.AssignGuildToPlayerAsync(serverId, masterName, status).ConfigureAwait(false);
            return true;
        }

        return false;
    }

    /// <inheritdoc/>
    public async ValueTask CreateGuildMemberAsync(uint guildId, Guid characterId, string characterName, GuildPosition role, byte serverId)
    {
        if (await this.CreateGuildMemberCoreAsync(guildId, characterId, characterName, role, serverId).ConfigureAwait(false))
        {
            await this.AssignNewMemberAsync(guildId, characterId, characterName, role, serverId).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask ChangeGuildMemberPositionAsync(uint guildId, Guid characterId, GuildPosition role)
    {
        try
        {
            if (!IsRoleAssignable(role))
            {
                this._logger.LogWarning("Guild {GuildId} member {CharacterId} can't be assigned to {Role}, leadership transfer is not supported.", guildId, characterId, role);
                return;
            }

            if (this.GetGuildContainer(guildId, characterId.ToString()) is not { } guild)
            {
                return;
            }

            var guildMember = guild.Guild.Members.FirstOrDefault(m => m.Id == characterId);
            if (guildMember is null)
            {
                this._logger.LogWarning("Guild {GuildId} member {CharacterId} not found, so its position can't be changed.", guildId, characterId);
                return;
            }

            if (guildMember.Status == GuildPosition.GuildMaster)
            {
                this._logger.LogWarning("Guild {GuildId} member {CharacterId} is the guild master, leadership transfer is not supported.", guildId, characterId);
                return;
            }

            if (!this.CheckRoleLimits(guild, guildId, characterId, characterId.ToString(), role, null))
            {
                return;
            }

            await this.ApplyPositionChangeAsync(guildId, guild, guildMember, role).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when saving a changed guild member.");
        }
    }

    /// <inheritdoc/>
    public async ValueTask<bool> ChangeGuildMemberPositionByNameAsync(uint guildId, string characterName, GuildPosition role, int masterTotalLevel)
    {
        try
        {
            if (!IsRoleAssignable(role))
            {
                this._logger.LogWarning("Guild {GuildId} member {CharacterName} can't be assigned to {Role}, leadership transfer is not supported.", guildId, characterName, role);
                return false;
            }

            if (this.GetGuildContainer(guildId, characterName) is not { } guild)
            {
                return false;
            }

            if (this.FindGuildMember(guild, guildId, characterName) is not { } guildMember)
            {
                return false;
            }

            if (guildMember.Status == GuildPosition.GuildMaster)
            {
                this._logger.LogWarning("Guild {GuildId} member {CharacterName} is the guild master, leadership transfer is not supported.", guildId, characterName);
                return false;
            }

            if (!this.CheckRoleLimits(guild, guildId, guildMember.Id, characterName, role, GuildRoleLimits.MaxBattleMasterCount(masterTotalLevel)))
            {
                return false;
            }

            return await this.ApplyPositionChangeAsync(guildId, guild, guildMember, role).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when saving a changed guild member.");
            return false;
        }
    }

    /// <inheritdoc/>
    public async ValueTask<bool> TransferLeadershipAsync(uint guildId, string characterName)
    {
        try
        {
            if (this.GetGuildContainer(guildId, characterName) is not { } guild)
            {
                return false;
            }

            if (this.FindGuildMember(guild, guildId, characterName) is not { } newMaster)
            {
                return false;
            }

            var oldMaster = guild.Guild.Members.FirstOrDefault(m => m.Status == GuildPosition.GuildMaster);
            if (oldMaster is null || oldMaster.Id == newMaster.Id)
            {
                this._logger.LogWarning("Guild {GuildId} leadership can't be transferred to {CharacterName}: the member already is the guild master, or the guild has none.", guildId, characterName);
                return false;
            }

            return await this.TransferLeadershipAsync(guild, newMaster, oldMaster).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when transferring the leadership of a guild.");
            return false;
        }
    }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<GuildMasterInactivityResult>> RemoveInactiveGuildMastersAsync(TimeSpan inactivityLimit, int maximumGuilds)
    {
        var results = new List<GuildMasterInactivityResult>();
        if (inactivityLimit <= TimeSpan.Zero || maximumGuilds <= 0)
        {
            return results;
        }

        try
        {
            // Game servers run this concurrently; the second run finds nothing left to do.
            using var sweepLock = await this._inactiveGuildMasterLock.LockAsync().ConfigureAwait(false);
            IReadOnlyList<GuildMemberActivity> activities;
            using (var context = this._persistenceContextProvider.CreateNewGuildContext())
            {
                activities = await context.GetGuildMemberActivitiesAsync().ConfigureAwait(false);
            }

            var now = DateTime.UtcNow;
            var inactiveMasters = activities
                .GroupBy(activity => activity.GuildId)
                .Select(guild => (Members: guild.ToList(), Master: guild.FirstOrDefault(m => m.Position == GuildPosition.GuildMaster)))
                .Where(guild => guild.Master is not null && !this.IsActive(guild.Master, now, inactivityLimit))
                .OrderBy(guild => guild.Master!.LastSeen)
                .ToList();
            foreach (var (members, master) in inactiveMasters)
            {
                if (results.Count >= maximumGuilds)
                {
                    this._logger.LogInformation("Guild {GuildName}: the master {MasterName} is inactive, too, but the limit of {Maximum} guilds per run is reached. It's handled by a later run.", master!.GuildName, master.CharacterName, maximumGuilds);
                    continue;
                }

                if (await this.HandleInactiveGuildMasterAsync(members, master!, now, inactivityLimit).ConfigureAwait(false) is { } result)
                {
                    results.Add(result);
                }
            }
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when handling inactive guild masters.");
        }

        return results;
    }

    /// <inheritdoc />
    public async ValueTask PlayerEnteredGameAsync(Guid characterId, string characterName, byte serverId)
    {
        using var tempContext = this._persistenceContextProvider.CreateNewGuildContext();
        var guildMember = await tempContext.GetByIdAsync<GuildMember>(characterId).ConfigureAwait(false); // we use the same id for Character.Id and GuildMemberInfo.Id
        if (guildMember is not null)
        {
            var guildId = await this.GuildMemberEnterGameAsync(guildMember.GuildId, guildMember.Id, characterName, serverId).ConfigureAwait(false);
            var status = new GuildMemberStatus(guildId, guildMember.Status);
            await this._changePublisher.AssignGuildToPlayerAsync(serverId, characterName, status).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask GuildMemberLeftGameAsync(uint guildId, Guid guildMemberId, byte serverId)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        if (this._guildDictionary.TryGetValue(guildId, out var guild))
        {
            guild.SetServerId(guildMemberId, OfflineServerId);
            await this.UnloadUnusedGuildCoreAsync(guild).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask<IImmutableList<GuildListEntry>> GetGuildListAsync(uint guildId)
    {
        if (!this._guildDictionary.TryGetValue(guildId, out var guildContainer))
        {
            return ImmutableList<GuildListEntry>.Empty;
        }

        return guildContainer.Members.Values.ToImmutableList();
    }

    /// <inheritdoc/>
    public async ValueTask KickMemberAsync(uint guildId, string playerName)
    {
        // The guild must not be disbanded by someone else between finding and changing it.
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        if (!this._guildDictionary.TryGetValue(guildId, out var guildContainer))
        {
            this._logger.LogWarning($"Guild {guildId} not found, so Player {playerName} can't be kicked.");
            return;
        }

        var kvp = guildContainer.Members.FirstOrDefault(m => m.Value.PlayerName == playerName);
        if (default(KeyValuePair<Guid, GuildListEntry>).Equals(kvp))
        {
            this._logger.LogWarning($"Guild {guildId} and Player {playerName} not found, so it can't be kicked.");
            return;
        }

        var member = kvp.Value;
        if (member.PlayerPosition == GuildPosition.GuildMaster)
        {
            await this.DeleteGuildCoreAsync(guildContainer).ConfigureAwait(false);
            return;
        }

        await this.RemoveMemberAsync(guildContainer, kvp.Key).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<GuildPosition> GetGuildPositionAsync(Guid characterId)
    {
        using var tempContext = this._persistenceContextProvider.CreateNewGuildContext();
        var guildMember = await tempContext.GetByIdAsync<GuildMember>(characterId).ConfigureAwait(false); // we use the same id for Character.Id and GuildMemberInfo.Id
        return guildMember?.Status ?? GuildPosition.Undefined;
    }

    /// <inheritdoc />
    public async ValueTask<AllianceCreationResult> CreateAllianceAsync(uint masterGuildId, uint targetGuildId)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        return await this.CreateAllianceCoreAsync(masterGuildId, targetGuildId).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<bool> RemoveAllianceAsync(uint targetGuildId)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        return await this.RemoveAllianceCoreAsync(targetGuildId).ConfigureAwait(false);
    }

    /// <summary>
    /// Disbands the alliance of the specified master guild, removing all alliance relationships for all members of the alliance.
    /// </summary>
    /// <param name="masterGuildId">The ID of the master guild.</param>
    /// <returns>True if the alliance was disbanded, false otherwise.</returns>
    public async ValueTask<bool> DisbandAllianceAsync(uint masterGuildId)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        var previousRivalries = this.GetRivalGuildPairs();
        var disbanded = await this.DisbandAllianceCoreAsync(masterGuildId).ConfigureAwait(false);
        if (disbanded)
        {
            await this.PublishRivalryChangesAsync(previousRivalries).ConfigureAwait(false);
        }

        return disbanded;
    }

    /// <inheritdoc />
    public async ValueTask<IImmutableList<AllianceGuildEntry>> GetAllianceGuildsAsync(uint guildId)
    {
        if (this.TryGetCachedAllianceGuilds(guildId, out _, out var guilds))
        {
            return guilds;
        }

        // Loading one alliance guild normally materializes the complete alliance. The database fallback
        // covers a cold or incomplete runtime cache without adding a round-trip to the alliance-chat path.
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        return await this.LoadAllianceGuildsCoreAsync(guildId).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask<bool> IsAllianceMasterAsync(uint guildId)
    {
        if (!this._guildDictionary.TryGetValue(guildId, out var guildContainer))
        {
            return ValueTask.FromResult(false);
        }

        return ValueTask.FromResult(IsAllianceMaster(guildContainer.Guild));
    }

    /// <inheritdoc />
    public async ValueTask<bool> SetHostilityAsync(uint guildIdA, uint guildIdB, bool create)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        return await this.SetHostilityCoreAsync(guildIdA, guildIdB, create).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask<GuildRelationship> GetGuildRelationshipAsync(uint guild1, uint guild2)
    {
        if (!this._guildDictionary.TryGetValue(guild1, out var guild1Container)
            || !this._guildDictionary.TryGetValue(guild2, out var guild2Container))
        {
            return ValueTask.FromResult(GuildRelationship.None);
        }

        var guild1Entity = guild1Container.Guild;
        var guild2Entity = guild2Container.Guild;

        // Check if both guilds are in the same alliance
        if (guild1Entity.AllianceGuild is not null && guild2Entity.AllianceGuild is not null)
        {
            var master1Guid = GetAllianceMasterGuid(guild1Entity);
            var master2Guid = GetAllianceMasterGuid(guild2Entity);
            if (master1Guid != Guid.Empty && master1Guid == master2Guid)
            {
                return ValueTask.FromResult(GuildRelationship.Union);
            }
        }

        // Standalone guilds cannot inherit hostility, so avoid alliance scans and allocations for this common case.
        // This shortcut is not valid for allied guilds: another member may carry the direct hostility.
        if (guild1Entity.AllianceGuild is null && guild2Entity.AllianceGuild is null)
        {
            var isHostile = (guild1Entity.Hostility is Guild hostile1 && hostile1.Id == guild2Entity.Id)
                            || (guild2Entity.Hostility is Guild hostile2 && hostile2.Id == guild1Entity.Id);
            return ValueTask.FromResult(isHostile ? GuildRelationship.Rival : GuildRelationship.None);
        }

        // Check hostility (transitively through alliances)
        if (this.AreAlliancesStillHostile(this.GetAllianceMemberIds(guild1), this.GetAllianceMemberIds(guild2)))
        {
            return ValueTask.FromResult(GuildRelationship.Rival);
        }

        return ValueTask.FromResult(GuildRelationship.None);
    }

    private static bool IsAllianceMaster(Guild guild)
    {
        if (guild.AllianceGuild is null)
        {
            return false;
        }

        if (ReferenceEquals(guild.AllianceGuild, guild))
        {
            return true;
        }

        return guild.AllianceGuild is Guild allianceGuild && allianceGuild.Id == guild.Id;
    }

    private static Guid GetAllianceMasterGuid(Guild guild)
    {
        if (guild.AllianceGuild is not Guild masterGuild)
        {
            return Guid.Empty;
        }

        return masterGuild.Id;
    }

    private static bool IsInSameAlliance(Guild guild, Guild masterGuild)
    {
        if (guild.AllianceGuild is null)
        {
            return false;
        }

        var masterGuid = GetAllianceMasterGuid(masterGuild);
        if (masterGuid == Guid.Empty)
        {
            // masterGuild must itself be the master - compare by reference or ID
            return (guild.AllianceGuild is Guild allianceGuildOfMember
                    && allianceGuildOfMember.Id == masterGuild.Id)
                   || ReferenceEquals(guild.AllianceGuild, masterGuild);
        }

        return GetAllianceMasterGuid(guild) == masterGuid;
    }

    private static Guid GetRelationshipGroupId(Guild guild)
    {
        var masterId = GetAllianceMasterGuid(guild);
        return masterId == Guid.Empty ? guild.Id : masterId;
    }

    /// <summary>
    /// Determines whether the specified role may be assigned through a position change.
    /// Leadership transfer and undefined roles are rejected at the server boundary,
    /// so no caller can create a second guild master.
    /// </summary>
    /// <param name="role">The requested role.</param>
    /// <returns><c>true</c> if the role may be assigned; otherwise, <c>false</c>.</returns>
    private static bool IsRoleAssignable(GuildPosition role)
    {
        return role is GuildPosition.NormalMember or GuildPosition.BattleMaster or GuildPosition.AssistantMaster;
    }

    private static void RestoreLeadership(GuildMember newMaster, GuildPosition newMasterPreviousRole, GuildMember? oldMaster)
    {
        newMaster.Status = newMasterPreviousRole;
        if (oldMaster is not null)
        {
            oldMaster.Status = GuildPosition.GuildMaster;
        }
    }

    private static int GetHeirRank(GuildPosition position) => position switch
    {
        GuildPosition.AssistantMaster => 0,
        GuildPosition.BattleMaster => 1,
        _ => 2,
    };

    private async ValueTask UnloadUnusedGuildCoreAsync(GuildContainer guild)
    {
        // Keep alliances in memory for simplicity.
        if (guild.Members.Values.Any(member => member.ServerId != OfflineServerId)
            || guild.Guild.AllianceGuild is not null)
        {
            return;
        }

        var previousRivalries = this.GetRivalGuildPairs();
        this.RemoveGuildContainer(guild);
        await this.PublishRivalryChangesAsync(previousRivalries).ConfigureAwait(false);
    }

    private async ValueTask<bool> CreateGuildMemberCoreAsync(uint guildId, Guid characterId, string characterName, GuildPosition role, byte serverId)
    {
        GuildMember? createdMember = null;
        try
        {
            if (this._guildDictionary.TryGetValue(guildId, out var guild))
            {
                if (guild.Members.ContainsKey(characterId))
                {
                    this._logger.LogWarning("Guildmember already exists: {0}", characterName);
                    return false;
                }

                var guildMember = guild.DatabaseContext.CreateNew<GuildMember>();
                guildMember.Id = characterId;
                guildMember.Status = role;
                guildMember.GuildId = guild.Guild.Id;
                guild.Guild.Members.Add(guildMember);
                createdMember = guildMember;

                await guild.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
                guild.Members.Add(characterId, new GuildListEntry { PlayerName = characterName, PlayerPosition = guildMember.Status, ServerId = serverId });
                return true;
            }
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when creating a guild member.");
            if (createdMember is not null
                && this._guildDictionary.TryGetValue(guildId, out var guild)
                && !guild.Members.ContainsKey(characterId))
            {
                // Otherwise, every later save of this guild would try to add the member again.
                guild.Guild.Members.Remove(createdMember);
                guild.DatabaseContext.Detach(createdMember);
            }
        }

        return false;
    }

    /// <summary>
    /// Tells the game server about the guild of a new member. It must not be called while the lock is held, because it
    /// waits for the game server.
    /// </summary>
    private async ValueTask AssignNewMemberAsync(uint guildId, Guid characterId, string characterName, GuildPosition role, byte serverId)
    {
        if (serverId == OfflineServerId)
        {
            return;
        }

        try
        {
            if (await this._changePublisher.TryAssignGuildToPlayerAsync(serverId, characterName, new GuildMemberStatus(guildId, role)).ConfigureAwait(false))
            {
                return;
            }
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when assigning guild {GuildId} to its new member {CharacterId}.", guildId, characterId);
            return;
        }

        // The player left the game in the meantime. Because it had no guild yet, its game server doesn't report that to us.
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        if (this._guildDictionary.TryGetValue(guildId, out var guild)
            && guild.Members.TryGetValue(characterId, out var entry)
            && entry.ServerId == serverId)
        {
            guild.SetServerId(characterId, OfflineServerId);
            await this.UnloadUnusedGuildCoreAsync(guild).ConfigureAwait(false);
        }
    }

    private async ValueTask<bool> RemoveMemberAsync(GuildContainer guild, Guid characterId)
    {
        if (guild.Guild.Members.FirstOrDefault(m => m.Id == characterId) is { } guildMember)
        {
            if (!await this.DeleteMemberAsync(guild, guildMember).ConfigureAwait(false))
            {
                return false;
            }

            guild.Guild.Members.Remove(guildMember);
        }

        if (guild.Members.Remove(characterId, out var listEntry) && listEntry.PlayerName is { } playerName)
        {
            await this._changePublisher.GuildPlayerKickedAsync(playerName).ConfigureAwait(false);
        }

        return true;
    }

    private async ValueTask<bool> DeleteMemberAsync(GuildContainer guild, GuildMember guildMember)
    {
        try
        {
            await guild.DatabaseContext.DeleteAsync(guildMember).ConfigureAwait(false);
            if (await guild.DatabaseContext.SaveChangesAsync().ConfigureAwait(false))
            {
                return true;
            }

            this._logger.LogWarning("The removal of member {CharacterId} from guild {GuildId} was not saved, so it is not published.", guildMember.Id, guild.Id);
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when removing member {CharacterId} from guild {GuildId}.", guildMember.Id, guild.Id);
        }

        // Otherwise, the next save of this guild would silently delete the member.
        guild.DatabaseContext.Detach(guildMember);
        guild.DatabaseContext.Attach(guildMember);
        return false;
    }

    private async ValueTask<bool> TransferLeadershipAsync(GuildContainer guild, GuildMember newMaster, GuildMember? oldMaster)
    {
        var newMasterPreviousRole = newMaster.Status;
        newMaster.Status = GuildPosition.GuildMaster;
        if (oldMaster is not null)
        {
            oldMaster.Status = GuildPosition.NormalMember;
        }

        try
        {
            if (!await guild.DatabaseContext.SaveChangesAsync().ConfigureAwait(false))
            {
                RestoreLeadership(newMaster, newMasterPreviousRole, oldMaster);
                this._logger.LogWarning("Guild {GuildId} leadership transfer to {CharacterId} was not saved, so it is not published.", guild.Id, newMaster.Id);
                return false;
            }
        }
        catch (Exception ex)
        {
            // Restore the staged values: otherwise the failed change would linger on the
            // tracked entities and get committed silently by the next save of this guild.
            RestoreLeadership(newMaster, newMasterPreviousRole, oldMaster);
            this._logger.LogError(ex, "Error when saving a leadership transfer.");
            return false;
        }

        await this.PublishPositionAsync(guild.Id, guild, newMaster.Id, GuildPosition.GuildMaster).ConfigureAwait(false);
        if (oldMaster is not null)
        {
            await this.PublishPositionAsync(guild.Id, guild, oldMaster.Id, GuildPosition.NormalMember).ConfigureAwait(false);
        }

        return true;
    }

    private async ValueTask<AllianceCreationResult> CreateAllianceCoreAsync(uint masterGuildId, uint targetGuildId)
    {
        if (!this._guildDictionary.TryGetValue(masterGuildId, out var masterContainer))
        {
            return AllianceCreationResult.MasterGuildNotFound;
        }

        if (!this._guildDictionary.TryGetValue(targetGuildId, out var targetContainer))
        {
            return AllianceCreationResult.TargetGuildNotFound;
        }

        if (targetContainer.Guild.AllianceGuild is not null)
        {
            return AllianceCreationResult.TargetGuildAlreadyInAlliance;
        }

        var previousRivalries = this.GetRivalGuildPairs();
        bool isNewAlliance = false;
        try
        {
            // Set the master guild as alliance master (self-reference)
            if (masterContainer.Guild.AllianceGuild is null)
            {
                masterContainer.Guild.AllianceGuild = masterContainer.Guild;
                await masterContainer.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
                isNewAlliance = true;
            }

            // In the target guild's context, load the master guild and set the relationship
            var masterGuildInTargetContext = await targetContainer.DatabaseContext
                .GetByIdAsync<Guild>(masterContainer.Guild.Id).ConfigureAwait(false);
            if (masterGuildInTargetContext is null)
            {
                return AllianceCreationResult.GuildNotFoundInTargetContext;
            }

            targetContainer.Guild.AllianceGuild = masterGuildInTargetContext;
            await targetContainer.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when creating an alliance.");
            return AllianceCreationResult.Error;
        }

        await this.PublishRivalryChangesAsync(previousRivalries).ConfigureAwait(false);
        if (isNewAlliance)
        {
            await this._changePublisher.AllianceCreatedAsync(masterGuildId, masterGuildId).ConfigureAwait(false);
        }

        await this._changePublisher.AllianceCreatedAsync(masterGuildId, targetGuildId).ConfigureAwait(false);
        return AllianceCreationResult.Success;
    }

    private async ValueTask<bool> RemoveAllianceCoreAsync(uint targetGuildId)
    {
        if (!this._guildDictionary.TryGetValue(targetGuildId, out var targetContainer))
        {
            return false;
        }

        if (targetContainer.Guild.AllianceGuild?.Name is not { } allianceMaster)
        {
            return false;
        }

        var previousRivalries = this.GetRivalGuildPairs();
        if (IsAllianceMaster(targetContainer.Guild))
        {
            var disbanded = await this.DisbandAllianceCoreAsync(targetGuildId).ConfigureAwait(false);
            if (disbanded)
            {
                await this.PublishRivalryChangesAsync(previousRivalries).ConfigureAwait(false);
            }

            return disbanded;
        }

        var masterGuildId = await this.GetGuildIdByNameAsync(allianceMaster).ConfigureAwait(false);

        try
        {
            targetContainer.Guild.AllianceGuild = null;
            await targetContainer.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
            await this._changePublisher.AllianceDisbandedAsync(masterGuildId, targetGuildId).ConfigureAwait(false);

            var remainingAllianceGuilds = await this.LoadAllianceGuildsCoreAsync(masterGuildId).ConfigureAwait(false);
            if (remainingAllianceGuilds.Count < 2
                && this._guildDictionary.TryGetValue(masterGuildId, out var masterContainer))
            {
                // No more members in the alliance, clear the master's alliance reference
                masterContainer.Guild.AllianceGuild = null;
                await masterContainer.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
                await this._changePublisher.AllianceDisbandedAsync(masterGuildId, masterGuildId).ConfigureAwait(false);
            }

            await this.PublishRivalryChangesAsync(previousRivalries).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when removing a guild from alliance.");
            return false;
        }
    }

    private async ValueTask<bool> SetHostilityCoreAsync(uint guildIdA, uint guildIdB, bool create)
    {
        if (!this._guildDictionary.TryGetValue(guildIdA, out var guildContainerA)
            || !this._guildDictionary.TryGetValue(guildIdB, out var guildContainerB))
        {
            return false;
        }

        try
        {
            if (create)
            {
                // Load target guild in requester's context to set the hostility FK correctly
                var guildBInContainerA = await guildContainerA.DatabaseContext
                    .GetByIdAsync<Guild>(guildContainerB.Guild.Id).ConfigureAwait(false);
                if (guildBInContainerA is null)
                {
                    return false;
                }

                var guildAInContainerB = await guildContainerB.DatabaseContext
                    .GetByIdAsync<Guild>(guildContainerA.Guild.Id).ConfigureAwait(false);
                if (guildAInContainerB is null)
                {
                    return false;
                }

                guildContainerA.Guild.Hostility = guildBInContainerA;
                guildContainerB.Guild.Hostility = guildAInContainerB;
            }
            else
            {
                guildContainerA.Guild.Hostility = null;
                guildContainerB.Guild.Hostility = null;
            }

            await guildContainerA.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
            await guildContainerB.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when setting hostility.");
            return false;
        }

        // Compute all alliance members for both sides to propagate transitive hostility
        var allianceIdsA = this.GetAllianceMemberIds(guildIdA);
        var allianceIdsB = this.GetAllianceMemberIds(guildIdB);

        // When removing a hostility, only notify game servers if no other cross-alliance
        // hostility remains between the two alliances (transitive rule: if any pair is still
        // hostile all members of both alliances are still rivals).
        if (!create && this.AreAlliancesStillHostile(allianceIdsA, allianceIdsB))
        {
            return true;
        }

        await this._changePublisher.GuildHostilityChangedAsync(guildIdA, allianceIdsA, guildIdB, allianceIdsB, create).ConfigureAwait(false);

        return true;
    }

    private async ValueTask<bool> DisbandAllianceCoreAsync(uint masterGuildId)
    {
        if (!this._guildDictionary.TryGetValue(masterGuildId, out var masterContainer)
            || !IsAllianceMaster(masterContainer.Guild))
        {
            return false;
        }

        try
        {
            // Capture all members before clearing the master's self-reference.
            var allianceMembers = this._guildDictionary.Values
                .Where(g => IsInSameAlliance(g.Guild, masterContainer.Guild))
                .ToList();
            foreach (var member in allianceMembers)
            {
                member.Guild.AllianceGuild = null;
                await member.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
            }

            this._fullyLoadedAllianceIds.TryRemove(masterContainer.Guild.Id, out _);
            await this._changePublisher.AllianceDisbandedAsync(masterGuildId, masterGuildId).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Error when disbanding alliance.");
            return false;
        }
    }

    /// <summary>
    /// Removes a guild from the server and the database.
    /// First we are trying to get the guild out of our dictionary.
    /// We are assuming that all guilds are in the dictionary, because
    /// we are holding all guilds of all ingame-characters in it.
    /// So this method is only called usefully from the gameserver itself,
    /// by player interaction.
    /// </summary>
    /// <param name="guildContainer">The container of the guild which should be deleted.</param>
    /// <returns><c>true</c>, if the guild was deleted; <c>false</c>, if a rival couldn't be saved and the guild stays as it is.</returns>
    private async ValueTask<bool> DeleteGuildCoreAsync(GuildContainer guildContainer)
    {
        var previousRivalries = this.GetRivalGuildPairs();

        // It's done first, so that nothing else changed yet when it fails.
        if (!await this.RemoveHostilitiesAgainstCoreAsync(guildContainer).ConfigureAwait(false))
        {
            await this.PublishRivalryChangesAsync(previousRivalries).ConfigureAwait(false);
            return false;
        }

        // If this guild is alliance master, disband the alliance first
        if (IsAllianceMaster(guildContainer.Guild))
        {
            await this.DisbandAllianceCoreAsync(guildContainer.Id).ConfigureAwait(false);
        }
        else if (guildContainer.Guild.AllianceGuild is not null)
        {
            await this.RemoveAllianceCoreAsync(guildContainer.Id).ConfigureAwait(false);
        }

        await guildContainer.DatabaseContext.DeleteAsync(guildContainer.Guild).ConfigureAwait(false);
        await guildContainer.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
        this.RemoveGuildContainer(guildContainer);

        await this.PublishRivalryChangesAsync(previousRivalries).ConfigureAwait(false);
        await this._changePublisher.GuildDeletedAsync(guildContainer.Id).ConfigureAwait(false);

        // TODO: Inform game servers that a guild war ended.
        return true;
    }

    private async ValueTask<bool> RemoveHostilitiesAgainstCoreAsync(GuildContainer guildContainer)
    {
        // The database would only clear its own reference: a loaded rival would keep it and couldn't get another rival.
        var rivalIds = await guildContainer.DatabaseContext.GetHostileGuildIdsAsync(guildContainer.Guild.Id).ConfigureAwait(false);
        foreach (var rivalId in rivalIds)
        {
            if (await this.GetOrCreateGuildContainerCoreAsync(rivalId).ConfigureAwait(false) is not { } rival)
            {
                continue;
            }

            var hostility = rival.Guild.Hostility;
            rival.Guild.Hostility = null;
            var isSaved = false;
            try
            {
                isSaved = await rival.DatabaseContext.SaveChangesAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                this._logger.LogError(ex, "Error when removing the hostility of guild {RivalId} against guild {GuildId}.", rival.Id, guildContainer.Id);
            }

            if (!isSaved)
            {
                // Otherwise, the next save of the rival would silently remove the hostility.
                rival.Guild.Hostility = hostility;
                this._logger.LogWarning("Guild {GuildId} isn't deleted, because the hostility of guild {RivalId} against it couldn't be removed.", guildContainer.Id, rival.Id);
            }

            await this.UnloadUnusedGuildCoreAsync(rival).ConfigureAwait(false);
            if (!isSaved)
            {
                return false;
            }
        }

        return true;
    }

    private async ValueTask<uint> GuildMemberEnterGameAsync(Guid guildId, Guid characterId, string characterName, byte serverId)
    {
        using var relationshipLock = await this._relationshipChangeLock.LockAsync().ConfigureAwait(false);
        var guild = await this.GetOrCreateGuildContainerCoreAsync(guildId).ConfigureAwait(false);
        if (guild is null)
        {
            throw new ArgumentException($"Guild not found. Id: {guildId}", nameof(guildId));
        }

        guild.SetServerId(characterId, serverId);

        // The name may have changed while the guild stayed loaded (e.g. renamed by the admin panel).
        guild.SetPlayerName(characterId, characterName);
        return guild.Id;
    }

    private bool TryGetCachedAllianceGuilds(uint guildId, out Guid masterGuid, out IImmutableList<AllianceGuildEntry> guilds)
    {
        masterGuid = Guid.Empty;
        guilds = ImmutableList<AllianceGuildEntry>.Empty;
        if (!this._guildDictionary.TryGetValue(guildId, out var guildContainer))
        {
            return true;
        }

        var allianceId = GetAllianceMasterGuid(guildContainer.Guild);
        masterGuid = allianceId;
        if (allianceId == Guid.Empty)
        {
            return true;
        }

        if (!this._fullyLoadedAllianceIds.ContainsKey(allianceId))
        {
            return false;
        }

        guilds = this._guildDictionary.Values
            .Where(guild => GetAllianceMasterGuid(guild.Guild) == allianceId)
            .Select(guild => new AllianceGuildEntry(
                guild.Id,
                guild.Guild.Name ?? string.Empty,
                guild.Guild.Members.Count,
                guild.Guild.Logo))
            .ToImmutableList();
        return true;
    }

    private async ValueTask<IImmutableList<AllianceGuildEntry>> LoadAllianceGuildsCoreAsync(uint guildId)
    {
        if (this.TryGetCachedAllianceGuilds(guildId, out var masterGuid, out var guilds))
        {
            return guilds;
        }

        using var context = this._persistenceContextProvider.CreateNewGuildContext();
        var persistentGuilds = await context.GetAlliancesAsync(masterGuid).ConfigureAwait(false);
        var result = ImmutableList.CreateBuilder<AllianceGuildEntry>();
        foreach (var persistentGuild in persistentGuilds)
        {
            if (await this.GetOrCreateGuildContainerCoreAsync(persistentGuild.Id).ConfigureAwait(false) is not { } runtimeGuild)
            {
                continue;
            }

            result.Add(new(
                runtimeGuild.Id,
                persistentGuild.Name ?? string.Empty,
                persistentGuild.Members.Count,
                persistentGuild.Logo));
        }

        if (result.Count == persistentGuilds.Count)
        {
            this._fullyLoadedAllianceIds.TryAdd(masterGuid, 0);
        }

        return result.ToImmutable();
    }

    private async ValueTask<GuildContainer?> GetOrCreateGuildContainerCoreAsync(Guid guildId)
    {
        if (!this._guildIdMapping.TryGetValue(guildId, out var shortGuildId)
            || !this._guildDictionary.TryGetValue(shortGuildId, out var guild))
        {
            var previousRivalries = this.GetRivalGuildPairs();
            guild = await this.CreateGuildContainerCoreAsync(guildId).ConfigureAwait(false);
            await this.PublishRivalryChangesAsync(previousRivalries).ConfigureAwait(false);
        }

        return guild;
    }

    private async ValueTask<GuildContainer?> CreateGuildContainerCoreAsync(Guid guildId)
    {
        if (this._guildIdMapping.TryGetValue(guildId, out var existingId)
            && this._guildDictionary.TryGetValue(existingId, out var existingContainer))
        {
            return existingContainer;
        }

        var context = this._persistenceContextProvider.CreateNewGuildContext();
        var guildinfo = await context.GetByIdAsync<Guild>(guildId).ConfigureAwait(false);
        if (guildinfo is null)
        {
            this._logger.LogWarning("GuildMemberEnter: Guild {0} not found", guildId);
            context.Dispose();
            return null;
        }

        var guild = this.CreateGuildContainer(guildinfo, context);
        await guild.LoadMemberNamesAsync().ConfigureAwait(false);

        if (guildinfo.AllianceGuild is { } allianceMaster)
        {
            var allianceMasterId = allianceMaster.GetId();
            var allianceGuilds = await context.GetAlliancesAsync(allianceMasterId).ConfigureAwait(false);
            foreach (var allianceGuild in allianceGuilds)
            {
                if (!this._guildIdMapping.ContainsKey(allianceGuild.GetId()))
                {
                    var allyContext = this._persistenceContextProvider.CreateNewGuildContext();
                    allyContext.Attach(allianceGuild);
                    var allyGuild = this.CreateGuildContainer(allianceGuild, allyContext);
                    await allyGuild.LoadMemberNamesAsync().ConfigureAwait(false);
                }
            }

            this._fullyLoadedAllianceIds.TryAdd(allianceMasterId, 0);
        }

        return guild;
    }

    private GuildContainer CreateGuildContainer(Guild guild, IGuildServerContext databaseContext)
    {
        var id = (uint)this._idGenerator.GenerateId();

        var guildContainer = new GuildContainer(guild, id, databaseContext);
        this._guildDictionary.Add(id, guildContainer);
        this._guildIdMapping.Add(guild.Id, id);

        return guildContainer;
    }

    private void RemoveGuildContainer(GuildContainer guildContainer)
    {
        this._guildDictionary.Remove(guildContainer.Id);
        this._guildIdMapping.Remove(guildContainer.Guild.Id);
        this._idGenerator.GiveBack((int)guildContainer.Id);
        guildContainer.DatabaseContext.Dispose();
    }

    private HashSet<(uint First, uint Second)> GetRivalGuildPairs()
    {
        // Only loaded guilds have runtime IDs. Load/unload must reconcile these snapshots before
        // a reconnecting player receives a new ID, so persistent hostility survives runtime-ID remapping.
        var guilds = this._guildDictionary.Values.ToArray();
        var guildsByPersistentId = guilds.ToDictionary(container => container.Guild.Id);
        var alliances = guilds.ToLookup(container => GetRelationshipGroupId(container.Guild));
        var result = new HashSet<(uint First, uint Second)>();
        foreach (var guild in guilds)
        {
            if (guild.Guild.Hostility is not Guild hostileGuild
                || !guildsByPersistentId.TryGetValue(hostileGuild.Id, out var hostileContainer))
            {
                continue;
            }

            var firstGroup = GetRelationshipGroupId(guild.Guild);
            var secondGroup = GetRelationshipGroupId(hostileContainer.Guild);
            if (firstGroup == secondGroup)
            {
                // Union takes precedence even when a direct hostility predates the alliance.
                continue;
            }

            foreach (var first in alliances[firstGroup])
            {
                foreach (var second in alliances[secondGroup])
                {
                    result.Add(first.Id < second.Id ? (first.Id, second.Id) : (second.Id, first.Id));
                }
            }
        }

        return result;
    }

    private async ValueTask PublishRivalryChangesAsync(HashSet<(uint First, uint Second)> previousRivalries)
    {
        var currentRivalries = this.GetRivalGuildPairs();
        foreach (var removed in previousRivalries.Except(currentRivalries))
        {
            await this._changePublisher.GuildHostilityChangedAsync(
                removed.First, [removed.First], removed.Second, [removed.Second], false).ConfigureAwait(false);
        }

        foreach (var added in currentRivalries.Except(previousRivalries))
        {
            await this._changePublisher.GuildHostilityChangedAsync(
                added.First, [added.First], added.Second, [added.Second], true).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Returns <c>true</c> if any guild in <paramref name="allianceIdsA"/> still has a
    /// hostility relationship pointing to any guild in <paramref name="allianceIdsB"/>,
    /// or vice versa.  Used to avoid sending a spurious "no longer rivals" notification
    /// when only one of several cross-alliance hostilities has been removed.
    /// </summary>
    private bool AreAlliancesStillHostile(IReadOnlyList<uint> allianceIdsA, IReadOnlyList<uint> allianceIdsB)
    {
        var setB = new HashSet<Guid>(
            allianceIdsB
                .Select(id => this._guildDictionary.TryGetValue(id, out var c) ? c.Guild.Id : Guid.Empty)
                .Where(g => g != Guid.Empty));

        // Check A→B direction
        foreach (var idA in allianceIdsA)
        {
            if (this._guildDictionary.TryGetValue(idA, out var cA)
                && cA.Guild.Hostility is Guild hA
                && setB.Contains(hA.Id))
            {
                return true;
            }
        }

        // Check B→A direction (only build setA if not already returned)
        var setA = new HashSet<Guid>(
            allianceIdsA
                .Select(id => this._guildDictionary.TryGetValue(id, out var c) ? c.Guild.Id : Guid.Empty)
                .Where(g => g != Guid.Empty));

        foreach (var idB in allianceIdsB)
        {
            if (this._guildDictionary.TryGetValue(idB, out var cB)
                && cB.Guild.Hostility is Guild hB
                && setA.Contains(hB.Id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the runtime uint IDs of all guilds in the alliance of the given guild.
    /// If the guild is not in an alliance, returns a list containing only the guild's own ID.
    /// </summary>
    /// <remarks>
    /// Note: this iterates all entries in <see cref="_guildDictionary"/> to find alliance members.
    /// For the expected number of online guilds this is acceptable; a separate alliance-to-members index
    /// could be introduced in the future if profiling shows this to be a bottleneck.
    /// </remarks>
    private IReadOnlyList<uint> GetAllianceMemberIds(uint guildId)
    {
        if (!this._guildDictionary.TryGetValue(guildId, out var guildContainer))
        {
            return [guildId];
        }

        var masterGuid = GetAllianceMasterGuid(guildContainer.Guild);
        if (masterGuid == Guid.Empty)
        {
            return [guildId];
        }

        return this._guildDictionary
            .Where(kvp => GetAllianceMasterGuid(kvp.Value.Guild) == masterGuid)
            .Select(kvp => kvp.Key)
            .ToList();
    }

    /// <summary>
    /// Gets the guild container, logging a warning when the guild is unknown.
    /// </summary>
    /// <param name="guildId">The runtime guild identifier.</param>
    /// <param name="memberIdentity">The member identity used in the log message.</param>
    /// <returns>The guild container, or <c>null</c> when the guild is unknown.</returns>
    private GuildContainer? GetGuildContainer(uint guildId, string memberIdentity)
    {
        if (!this._guildDictionary.TryGetValue(guildId, out var guild))
        {
            this._logger.LogWarning("Guild {GuildId} not found, so the position of member {Member} can't be changed.", guildId, memberIdentity);
            return null;
        }

        return guild;
    }

    /// <summary>
    /// Finds the persistent guild member for the specified character name.
    /// </summary>
    /// <param name="guild">The guild container.</param>
    /// <param name="guildId">The runtime guild identifier.</param>
    /// <param name="characterName">The name of the character.</param>
    /// <returns>The persistent guild member, or <c>null</c> when not found.</returns>
    private GuildMember? FindGuildMember(GuildContainer guild, uint guildId, string characterName)
    {
        var entry = guild.Members.FirstOrDefault(m => string.Equals(m.Value.PlayerName, characterName, StringComparison.OrdinalIgnoreCase));
        if (default(KeyValuePair<Guid, GuildListEntry>).Equals(entry))
        {
            this._logger.LogWarning("Guild {GuildId} member {CharacterName} not found, so its position can't be changed.", guildId, characterName);
            return null;
        }

        var guildMember = guild.Guild.Members.FirstOrDefault(m => m.Id == entry.Key);
        if (guildMember is null)
        {
            this._logger.LogWarning("Guild {GuildId} member {CharacterName} not found, so its position can't be changed.", guildId, characterName);
            return null;
        }

        return guildMember;
    }

    /// <summary>
    /// Checks the role count limits against the runtime member list: at most one assistant
    /// master, and battle masters limited by <paramref name="maxBattleMasters"/> when known.
    /// </summary>
    /// <param name="guild">The guild container.</param>
    /// <param name="guildId">The runtime guild identifier.</param>
    /// <param name="targetId">The identifier of the targeted member, excluded from the counts.</param>
    /// <param name="memberIdentity">The member identity used in log messages.</param>
    /// <param name="role">The requested role.</param>
    /// <param name="maxBattleMasters">The maximum number of battle masters, or <c>null</c> when unknown (battle limit not checked).</param>
    /// <returns><c>true</c> if the limits allow the assignment; otherwise, <c>false</c>.</returns>
    private bool CheckRoleLimits(GuildContainer guild, uint guildId, Guid targetId, string memberIdentity, GuildPosition role, int? maxBattleMasters)
    {
        if (role == GuildPosition.AssistantMaster
            && guild.Members.Any(m => m.Value.PlayerPosition == GuildPosition.AssistantMaster && m.Key != targetId))
        {
            this._logger.LogWarning("Guild {GuildId} already has an assistant master, so member {Member} can't be promoted.", guildId, memberIdentity);
            return false;
        }

        if (role == GuildPosition.BattleMaster
            && maxBattleMasters.HasValue
            && guild.Members.Count(m => m.Value.PlayerPosition == GuildPosition.BattleMaster && m.Key != targetId) >= maxBattleMasters.Value)
        {
            this._logger.LogWarning("Guild {GuildId} already has {Max} battle masters, so member {Member} can't be promoted.", guildId, maxBattleMasters.Value, memberIdentity);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Persists a guild member position change and publishes it to the game server of the member.
    /// </summary>
    /// <param name="guildId">The runtime guild identifier.</param>
    /// <param name="guild">The guild container.</param>
    /// <param name="guildMember">The persistent guild member.</param>
    /// <param name="role">The new role.</param>
    /// <returns><c>true</c> if the position was persisted and applied; otherwise, <c>false</c>.</returns>
    private async ValueTask<bool> ApplyPositionChangeAsync(uint guildId, GuildContainer guild, GuildMember guildMember, GuildPosition role)
    {
        var characterId = guildMember.Id;
        var previousRole = guildMember.Status;
        guildMember.Status = role;
        try
        {
            if (!await guild.DatabaseContext.SaveChangesAsync().ConfigureAwait(false))
            {
                guildMember.Status = previousRole;
                this._logger.LogWarning("Guild {GuildId} member {CharacterId} position change to {Role} was not saved, so it is not published.", guildId, characterId, role);
                return false;
            }
        }
        catch (Exception ex)
        {
            // Restore the staged value: otherwise the failed change would linger on the
            // tracked entity and get committed silently by the next save of this guild.
            guildMember.Status = previousRole;
            this._logger.LogError(ex, "Error when saving a changed guild member.");
            return false;
        }

        if (!guild.Members.TryGetValue(characterId, out var listEntry))
        {
            this._logger.LogWarning("Guild {GuildId} member {CharacterId} position was saved, but no runtime entry exists, so it is not published.", guildId, characterId);
            return false;
        }

        listEntry.PlayerPosition = role;

        // Offline members keep their cached name while their server id is
        // OfflineServerId; publishing to them is pointless (dropped or, over
        // Dapr, an error on every call). They pick up the persisted position
        // on next login through PlayerEnteredGameAsync.
        if (listEntry.PlayerName is not null && listEntry.ServerId != OfflineServerId)
        {
            await this._changePublisher.AssignGuildToPlayerAsync(listEntry.ServerId, listEntry.PlayerName, new GuildMemberStatus(guildId, role)).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>
    /// Updates the runtime entry of a member and publishes the new position to its game server, if it is online.
    /// </summary>
    /// <param name="guildId">The runtime guild identifier.</param>
    /// <param name="guild">The guild container.</param>
    /// <param name="characterId">The identifier of the member.</param>
    /// <param name="role">The new role.</param>
    private async ValueTask PublishPositionAsync(uint guildId, GuildContainer guild, Guid characterId, GuildPosition role)
    {
        if (!guild.Members.TryGetValue(characterId, out var listEntry))
        {
            this._logger.LogWarning("Guild {GuildId} member {CharacterId} position was saved, but no runtime entry exists, so it is not published.", guildId, characterId);
            return;
        }

        listEntry.PlayerPosition = role;
        if (listEntry.PlayerName is not null && listEntry.ServerId != OfflineServerId)
        {
            await this._changePublisher.AssignGuildToPlayerAsync(listEntry.ServerId, listEntry.PlayerName, new GuildMemberStatus(guildId, role)).ConfigureAwait(false);
        }
    }

    private bool IsActive(GuildMemberActivity member, DateTime now, TimeSpan inactivityLimit)
    {
        return this.IsOnline(member) || now - member.LastSeen < inactivityLimit;
    }

    private bool IsOnline(GuildMemberActivity member)
    {
        return this._guildIdMapping.TryGetValue(member.GuildId, out var shortGuildId)
               && this._guildDictionary.TryGetValue(shortGuildId, out var guild)
               && guild.Members.TryGetValue(member.CharacterId, out var entry)
               && entry.ServerId != OfflineServerId;
    }

    private async ValueTask<GuildMasterInactivityResult?> HandleInactiveGuildMasterAsync(IReadOnlyList<GuildMemberActivity> members, GuildMemberActivity master, DateTime now, TimeSpan inactivityLimit)
    {
        var inactivity = now - master.LastSeen;
        var heir = members
            .Where(member => member.CharacterId != master.CharacterId && member.Position != GuildPosition.GuildMaster && this.IsActive(member, now, inactivityLimit))
            .OrderBy(member => GetHeirRank(member.Position))
            .ThenByDescending(member => member.LastSeen)
            .ThenBy(member => member.CharacterName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        // Also loads guilds without online members.
        var guildId = await this.GetGuildIdAsync(master.GuildId).ConfigureAwait(false);
        if (guildId == 0)
        {
            return null;
        }

        if (heir is not null)
        {
            if (!await this.TransferLeadershipAsync(guildId, heir.CharacterName).ConfigureAwait(false))
            {
                this._logger.LogWarning("Guild {GuildName}: the leadership couldn't be transferred from the inactive master {MasterName} to {HeirName}.", master.GuildName, master.CharacterName, heir.CharacterName);
                return null;
            }

            this._logger.LogInformation("Guild {GuildName}: the master {MasterName} was inactive for {Days:0.0} days. The leadership was transferred to {HeirName}.", master.GuildName, master.CharacterName, inactivity.TotalDays, heir.CharacterName);
            return new GuildMasterInactivityResult(master.GuildName, master.CharacterName, heir.CharacterName, inactivity);
        }

        // Without an active member, the guild is dissolved: the master leaves, which deletes the guild.
        // Re-checked, because players could have entered the game since the activities were read.
        if (members.Any(this.IsOnline))
        {
            return null;
        }

        await this.KickMemberAsync(guildId, master.CharacterName).ConfigureAwait(false);
        if (await this.GuildExistsAsync(master.GuildName).ConfigureAwait(false))
        {
            this._logger.LogWarning("Guild {GuildName}: the guild couldn't be dissolved after its master {MasterName} was inactive.", master.GuildName, master.CharacterName);
            return null;
        }

        this._logger.LogInformation("Guild {GuildName}: the master {MasterName} was inactive for {Days:0.0} days and no member is active. The guild was dissolved.", master.GuildName, master.CharacterName, inactivity.TotalDays);
        return new GuildMasterInactivityResult(master.GuildName, master.CharacterName, null, inactivity);
    }
}
