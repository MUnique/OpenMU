// <copyright file="GuildWriteOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Guilds;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Gens;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Changes guilds through the guild server, which owns them, so that it works for online and offline members.
/// The requirements of the game apply.
/// </summary>
/// <param name="persistence">The persistence context provider.</param>
/// <param name="configurations">The configuration data source.</param>
/// <param name="servers">The servers.</param>
/// <param name="guard">Finds the servers of online characters.</param>
/// <param name="plugIns">The plugin manager, which reads the configuration of the gens rules.</param>
/// <param name="executor">The authorization and audit executor.</param>
/// <param name="confirmations">The preview confirmations.</param>
/// <param name="settings">The agent write settings.</param>
/// <param name="guildServer">The guild server.</param>
public sealed class GuildWriteOperations(IPersistenceContextProvider persistence, IDataSource<GameConfiguration> configurations, IServerProvider servers, OfflineAccountGuard guard, PlugInManager plugIns, AdminOperationExecutor executor, AdminChangeConfirmation confirmations, AdminWriteSettings settings, IGuildServerAdministration? guildServer = null)
{
    /// <summary>Gets the maximum length of a notice.</summary>
    public static int MaximumNoticeLength { get; } = 100;

    /// <summary>Previews or changes the notice of a guild.</summary>
    /// <param name="guildName">The exact guild name.</param>
    /// <param name="notice">The new notice; empty to remove it.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> ChangeNoticeAsync(string guildName, string notice, bool apply, string? confirmationToken, CancellationToken cancellationToken)
    {
        notice = notice.Trim();
        if (notice.Length > MaximumNoticeLength || notice.Any(char.IsControl))
        {
            throw new AdminOperationException($"A notice is a single line of at most {MaximumNoticeLength} characters.", AdminOperationErrorKind.InvalidInput);
        }

        return this.RunAsync("guilds_set_notice", AdminRoles.Operator, new { guildName, notice }, apply, confirmationToken, cancellationToken, async () =>
        {
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            return new GuildChange(
                new JsonObject { ["guild"] = guild.Name, ["notice"] = guild.Guild.Notice },
                new JsonObject { ["guild"] = guild.Name, ["notice"] = notice },
                server => server.ChangeNoticeAsync(guild.Id, notice));
        });
    }

    /// <summary>Previews or adds a character as a normal member.</summary>
    /// <param name="guildName">The exact guild name.</param>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> AddMemberAsync(string guildName, string characterName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("guilds_add_member", AdminRoles.Operator, new { guildName, characterName }, apply, confirmationToken, cancellationToken, async () =>
        {
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            using (var context = persistence.CreateNewGuildContext())
            {
                if (await context.GetGuildMembershipAsync(characterName).ConfigureAwait(false) is not null)
                {
                    throw new AdminOperationException($"{characterName} is already a member of a guild.");
                }
            }

            var character = await this.LoadCharacterAsync(characterName, cancellationToken).ConfigureAwait(false);
            if (character.Level < GuildRoleLimits.MinimumMemberLevel)
            {
                throw new AdminOperationException($"A character needs at least level {GuildRoleLimits.MinimumMemberLevel} to join a guild.");
            }

            if ((await this.GetGensConfigurationAsync(cancellationToken).ConfigureAwait(false))?.GuildRequiresGens is true)
            {
                await this.RequireSameGensAsync(guild, character, cancellationToken).ConfigureAwait(false);
            }

            return CreateMemberChange(
                guild,
                [(character.Name, null, GuildPosition.NormalMember)],
                server => server.AddMemberAsync(guild.Id, character.Id, character.Name, character.ServerId));
        });

    /// <summary>Previews or removes a member, except the guild master.</summary>
    /// <param name="guildName">The exact guild name.</param>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> RemoveMemberAsync(string guildName, string characterName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("guilds_remove_member", AdminRoles.Operator, new { guildName, characterName }, apply, confirmationToken, cancellationToken, async () =>
        {
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            var member = GetChangeableMember(guild, characterName);
            return CreateMemberChange(guild, [(characterName, member.Status, null)], server => server.RemoveMemberAsync(guild.Id, member.Id));
        });

    /// <summary>Previews or changes the position of a member within the limits of the game.</summary>
    /// <param name="guildName">The exact guild name.</param>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="position">The new position, except the guild master.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> ChangePositionAsync(string guildName, string characterName, GuildPosition position, bool apply, string? confirmationToken, CancellationToken cancellationToken)
    {
        if (position is not (GuildPosition.NormalMember or GuildPosition.BattleMaster or GuildPosition.AssistantMaster))
        {
            throw new AdminOperationException("Choose NormalMember, BattleMaster or AssistantMaster. Use guilds_transfer_leadership to change the guild master.", AdminOperationErrorKind.InvalidInput);
        }

        return this.RunAsync("guilds_set_position", AdminRoles.Operator, new { guildName, characterName, position = position.ToString() }, apply, confirmationToken, cancellationToken, async () =>
        {
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            var member = GetChangeableMember(guild, characterName);
            var others = guild.Guild.Members.Where(other => other.Id != member.Id).ToList();
            if (position == GuildPosition.AssistantMaster && others.FirstOrDefault(other => other.Status == position) is { } assistant)
            {
                throw new AdminOperationException($"The guild can have only one assistant, which is {guild.GetName(assistant)}.");
            }

            var masterLevel = 0;
            if (position == GuildPosition.BattleMaster)
            {
                masterLevel = guild.Master is { } master
                    ? (await this.LoadCharacterAsync(guild.GetName(master), cancellationToken).ConfigureAwait(false)).TotalLevel
                    : 0;
                var maximum = GuildRoleLimits.MaxBattleMasterCount(masterLevel);
                if (others.Count(other => other.Status == position) >= maximum)
                {
                    throw new AdminOperationException($"The level of the guild master allows {maximum} battle master(s), and the guild already has them.");
                }
            }

            return CreateMemberChange(guild, [(characterName, member.Status, position)], server => server.ChangeMemberPositionAsync(guild.Id, member.Id, position, masterLevel));
        });
    }

    /// <summary>Previews or transfers the leadership to a member, which has to fulfill the requirements to found a guild.</summary>
    /// <param name="guildName">The exact guild name.</param>
    /// <param name="characterName">The exact character name of the new guild master.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> TransferLeadershipAsync(string guildName, string characterName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("guilds_transfer_leadership", AdminRoles.Operator, new { guildName, characterName }, apply, confirmationToken, cancellationToken, async () =>
        {
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            var member = guild.GetMember(characterName);
            if (member.Status == GuildPosition.GuildMaster)
            {
                throw new AdminOperationException($"{characterName} already is the guild master.");
            }

            var character = await this.LoadCharacterAsync(characterName, cancellationToken).ConfigureAwait(false);
            if (character.Level < GuildRoleLimits.MinimumMasterLevel)
            {
                throw new AdminOperationException($"A guild master needs at least level {GuildRoleLimits.MinimumMasterLevel}; {characterName} has level {character.Level}.");
            }

            var maximum = GuildRoleLimits.MaxBattleMasterCount(character.TotalLevel);
            var battleMasters = guild.Guild.Members.Count(other => other.Id != member.Id && other.Status == GuildPosition.BattleMaster);
            if (battleMasters > maximum)
            {
                throw new AdminOperationException($"The guild has {battleMasters} battle masters, but the level of {characterName} allows only {maximum}. Change their positions first.");
            }

            List<(string Name, GuildPosition? Before, GuildPosition? After)> members = [(characterName, member.Status, GuildPosition.GuildMaster)];
            if (guild.Master is { } previousMaster)
            {
                members.Insert(0, (guild.GetName(previousMaster), GuildPosition.GuildMaster, GuildPosition.NormalMember));
            }

            return CreateMemberChange(guild, members, server => server.ChangeGuildMasterAsync(guild.Id, member.Id, character.TotalLevel));
        });

    /// <summary>Previews or adds a guild to an alliance, which is founded when the leading guild has none yet.</summary>
    /// <param name="allianceGuildName">The exact name of the guild which leads the alliance.</param>
    /// <param name="guildName">The exact name of the guild which joins.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> JoinAllianceAsync(string allianceGuildName, string guildName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("guilds_join_alliance", AdminRoles.Operator, new { allianceGuildName, guildName }, apply, confirmationToken, cancellationToken, async () =>
        {
            var leader = await this.LoadGuildAsync(allianceGuildName, cancellationToken).ConfigureAwait(false);
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            RequireDifferentGuilds(leader, guild);
            if (guild.Guild.AllianceGuild is not null)
            {
                throw new AdminOperationException($"{guild.Name} is already in an alliance.");
            }

            if (leader.Guild.AllianceGuild is { } otherLeader && !leader.IsAllianceMaster)
            {
                throw new AdminOperationException($"{leader.Name} is in the alliance of {otherLeader.Name}. Use the name of the guild which leads the alliance.");
            }

            var alliance = await this.GetAllianceNamesAsync(leader).ConfigureAwait(false);
            var maximum = await this.GetMaximumAllianceSizeAsync(cancellationToken).ConfigureAwait(false);
            if (maximum > 0 && Math.Max(alliance.Count, 1) >= maximum)
            {
                throw new AdminOperationException($"An alliance can have at most {maximum} guilds.");
            }

            if ((await this.GetGensConfigurationAsync(cancellationToken).ConfigureAwait(false))?.AllianceRequiresSameGens is true && guild.Master is { } master)
            {
                await this.RequireSameGensAsync(leader, await this.LoadCharacterAsync(guild.GetName(master), cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
            }

            return new GuildChange(
                new JsonObject { ["guild"] = guild.Name, ["alliance"] = null, ["allianceGuilds"] = JoinNames(alliance) },
                new JsonObject { ["guild"] = guild.Name, ["alliance"] = leader.Name, ["allianceGuilds"] = JoinNames(alliance.Append(leader.Name).Append(guild.Name)) },
                server => server.JoinAllianceAsync(leader.Id, guild.Id, maximum));
        });

    /// <summary>Previews or removes a guild from its alliance. The alliance is dissolved when the guild leads it or only one guild remains.</summary>
    /// <param name="guildName">The exact guild name.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> LeaveAllianceAsync(string guildName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("guilds_leave_alliance", AdminRoles.Operator, new { guildName }, apply, confirmationToken, cancellationToken, async () =>
        {
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            if (guild.Guild.AllianceGuild is not { } leader)
            {
                throw new AdminOperationException($"{guild.Name} isn't in an alliance.");
            }

            var alliance = await this.GetAllianceNamesAsync(guild).ConfigureAwait(false);
            var remaining = guild.IsAllianceMaster || alliance.Count <= 2 ? [] : alliance.Where(name => name != guild.Name);
            return new GuildChange(
                new JsonObject { ["guild"] = guild.Name, ["alliance"] = leader.Name, ["allianceGuilds"] = JoinNames(alliance) },
                new JsonObject { ["guild"] = guild.Name, ["alliance"] = null, ["allianceGuilds"] = JoinNames(remaining) },
                server => server.LeaveAllianceAsync(guild.Id));
        });

    /// <summary>Previews or creates or removes the rivalry of two guilds.</summary>
    /// <param name="guildName">The exact guild name.</param>
    /// <param name="rivalGuildName">The exact name of the other guild.</param>
    /// <param name="create">If set to <c>true</c>, the guilds become rivals; otherwise, their rivalry ends.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> ChangeRivalryAsync(string guildName, string rivalGuildName, bool create, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("guilds_set_rivalry", AdminRoles.Operator, new { guildName, rivalGuildName, create }, apply, confirmationToken, cancellationToken, async () =>
        {
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            var rival = await this.LoadGuildAsync(rivalGuildName, cancellationToken).ConfigureAwait(false);
            RequireDifferentGuilds(guild, rival);
            if (create && new[] { guild, rival }.FirstOrDefault(state => state.Guild.Hostility is not null) is { } hostile)
            {
                throw new AdminOperationException($"{hostile.Name} already has a rival, which is {hostile.Guild.Hostility!.Name}.");
            }

            if (create && guild.Guild.AllianceGuild is { } alliance && alliance.GetId() == rival.Guild.AllianceGuild?.GetId())
            {
                throw new AdminOperationException("The guilds are in the same alliance.");
            }

            if (!create && guild.Guild.Hostility?.GetId() != rival.Id && rival.Guild.Hostility?.GetId() != guild.Id)
            {
                throw new AdminOperationException("The guilds aren't rivals.");
            }

            return new GuildChange(
                new JsonObject { [guild.Name] = guild.Guild.Hostility?.Name, [rival.Name] = rival.Guild.Hostility?.Name },
                new JsonObject { [guild.Name] = create ? rival.Name : null, [rival.Name] = create ? guild.Name : null },
                server => server.ChangeRivalryAsync(guild.Id, rival.Id, create));
        });

    /// <summary>Previews or disbands a guild. It can't be undone.</summary>
    /// <param name="guildName">The exact guild name.</param>
    /// <param name="apply">Whether to apply the approved preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or result.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public ValueTask<JsonObject> DisbandAsync(string guildName, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync("guilds_disband", AdminRoles.Administrator, new { guildName }, apply, confirmationToken, cancellationToken, async () =>
        {
            var guild = await this.LoadGuildAsync(guildName, cancellationToken).ConfigureAwait(false);
            return new GuildChange(
                new JsonObject
                {
                    ["guild"] = guild.Name,
                    ["master"] = guild.Master is { } master ? guild.GetName(master) : null,
                    ["members"] = guild.Guild.Members.Count,
                    ["score"] = guild.Guild.Score,
                    ["alliance"] = guild.Guild.AllianceGuild?.Name,
                    ["rival"] = guild.Guild.Hostility?.Name,
                },
                new JsonObject { ["guild"] = null },
                server => server.DisbandAsync(guild.Id));
        });

    private static GuildChange CreateMemberChange(GuildState guild, IReadOnlyList<(string Name, GuildPosition? Before, GuildPosition? After)> members, Func<IGuildServerAdministration, ValueTask<GuildAdminResult>> apply)
    {
        var before = new JsonObject { ["guild"] = guild.Name };
        var after = new JsonObject { ["guild"] = guild.Name };
        foreach (var (name, previous, next) in members)
        {
            before[name] = previous?.ToString();
            after[name] = next?.ToString();
        }

        return new GuildChange(before, after, apply);
    }

    private static GuildMember GetChangeableMember(GuildState guild, string characterName)
    {
        var member = guild.GetMember(characterName);
        return member.Status == GuildPosition.GuildMaster
            ? throw new AdminOperationException($"{characterName} is the guild master. Transfer the leadership to another member first, or disband the guild.")
            : member;
    }

    private static void RequireDifferentGuilds(GuildState first, GuildState second)
    {
        if (first.Id == second.Id)
        {
            throw new AdminOperationException("Choose two different guilds.", AdminOperationErrorKind.InvalidInput);
        }
    }

    private static string? JoinNames(IEnumerable<string> names)
    {
        var sorted = names.Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList();
        return sorted.Count == 0 ? null : string.Join(", ", sorted);
    }

    private async ValueTask<JsonObject> RunAsync(string operation, string role, object arguments, bool apply, string? token, CancellationToken cancellationToken, Func<ValueTask<GuildChange>> prepare)
    {
        var actor = await AdminChangeExecution.RequireAsync(executor, settings, role, cancellationToken).ConfigureAwait(false);
        if (guildServer is null)
        {
            throw new AdminOperationException("The guild server is not available.", AdminOperationErrorKind.Unavailable);
        }

        using var gate = apply ? await confirmations.Gate.LockAsync(cancellationToken).ConfigureAwait(false) : null;
        var change = await prepare().ConfigureAwait(false);
        var values = new JsonObject { ["before"] = change.Before, ["after"] = change.After };
        return await AdminChangeExecution.RunAsync(executor, confirmations, actor, role, operation, arguments, values, apply, token, ApplyAsync, cancellationToken).ConfigureAwait(false);

        async ValueTask ApplyAsync()
        {
            GuildAdminResult result;
            try
            {
                result = await change.ApplyAsync(guildServer).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                throw new AdminOperationException("The outcome of the change is unknown. Check the guild before retrying.", AdminOperationErrorKind.Uncertain, exception);
            }

            if (!result.Succeeded)
            {
                throw new AdminOperationException(result.Error ?? "The guild server refused the change.");
            }
        }
    }

    private async ValueTask<GuildState> LoadGuildAsync(string name, CancellationToken cancellationToken)
    {
        using var context = persistence.CreateNewGuildContext();
        var id = await context.GetPersistentGuildIdByNameAsync(name).ConfigureAwait(false);
        var guild = id is { } guildId ? await context.GetByIdAsync<DataModel.Entities.Guild>(guildId, cancellationToken).ConfigureAwait(false) : null;
        return guild is not null
            ? new GuildState(guild, await context.GetMemberNamesAsync(guild.GetId()).ConfigureAwait(false))
            : throw new AdminOperationException($"The guild {name} doesn't exist. Use guilds_search to find its exact name.", AdminOperationErrorKind.InvalidInput);
    }

    private async ValueTask<GuildCharacter> LoadCharacterAsync(string name, CancellationToken cancellationToken)
    {
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        using var context = persistence.CreateNewPlayerContext(configuration);
        var account = await context.GetAccountByCharacterNameAsync(name, cancellationToken).ConfigureAwait(false);
        if (account?.Characters.FirstOrDefault(c => c.Name == name) is not { } character)
        {
            throw new AdminOperationException($"The character {name} doesn't exist. Use accounts_search to find its exact name.", AdminOperationErrorKind.InvalidInput);
        }

        // The game server saves the level of a playing character only from time to time.
        var (live, serverId) = await this.FindLivePlayerAsync(account.LoginName, name, cancellationToken).ConfigureAwait(false);
        var gens = await context.GetGensMemberAsync(character.GetId(), cancellationToken).ConfigureAwait(false);
        return new GuildCharacter(
            character.GetId(),
            character.Name,
            live?.Level ?? GetValue(Stats.Level),
            live?.MasterLevel ?? GetValue(Stats.MasterLevel),
            gens?.Gens ?? GensType.None,
            serverId);

        int GetValue(AttributeSystem.AttributeDefinition definition) => (int)(character.Attributes.FirstOrDefault(attribute => attribute.Definition == definition)?.Value ?? 0);
    }

    private async ValueTask<(LivePlayerInfo? Player, byte? ServerId)> FindLivePlayerAsync(string loginName, string characterName, CancellationToken cancellationToken)
    {
        var (presence, serverId) = await guard.GetHolderAsync(loginName, cancellationToken).ConfigureAwait(false);
        if (presence == AccountPresence.Offline)
        {
            return (null, null);
        }

        if (presence == AccountPresence.Unavailable
            || servers.Servers.OfType<IGameServer>().FirstOrDefault(server => server.Id == serverId) is not IGameServerAdministration administration)
        {
            throw new AdminOperationException($"It's unknown whether {characterName} is online, because a game server didn't answer. Check server_overview and retry.", AdminOperationErrorKind.Unavailable);
        }

        var player = await administration.GetPlayerAsync(characterName, cancellationToken).ConfigureAwait(false);

        // The game server also answers without a player while the character trades or enters the game.
        // The guild server gets the server anyway, which confirms whether it has the character.
        return (player, (byte)serverId!.Value);
    }

    private async ValueTask<IReadOnlyList<string>> GetAllianceNamesAsync(GuildState guild)
    {
        if (guild.Guild.AllianceGuild is not { } leader)
        {
            return [];
        }

        using var context = persistence.CreateNewGuildContext();
        var guilds = await context.GetAlliancesAsync(leader.GetId()).ConfigureAwait(false);
        return guilds.Select(member => member.Name ?? string.Empty).ToList();
    }

    private async ValueTask<int> GetMaximumAllianceSizeAsync(CancellationToken cancellationToken)
    {
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return (int)(configuration.GlobalBaseAttributeValues.FirstOrDefault(value => value.Definition == Stats.MaximumAllianceSize)?.Value ?? 0);
    }

    private async ValueTask<GensConfiguration?> GetGensConfigurationAsync(CancellationToken cancellationToken)
    {
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var plugIn = configuration.PlugInConfigurations.FirstOrDefault(entry => entry.TypeId == typeof(GensFeaturePlugIn).GUID);
        return plugIn is { IsActive: true } ? plugIn.GetConfiguration<GensConfiguration>(plugIns.CustomConfigReferenceHandler) : null;
    }

    private async ValueTask RequireSameGensAsync(GuildState guild, GuildCharacter character, CancellationToken cancellationToken)
    {
        var master = guild.Master is { } member ? await this.LoadCharacterAsync(guild.GetName(member), cancellationToken).ConfigureAwait(false) : null;
        if (character.Gens == GensType.None || character.Gens != master?.Gens)
        {
            throw new AdminOperationException($"{character.Name} has to be in the same gens as the guild master of {guild.Name}.");
        }
    }

    /// <summary>A prepared change.</summary>
    /// <param name="Before">The values before the change.</param>
    /// <param name="After">The values after the change.</param>
    /// <param name="ApplyAsync">Applies the change.</param>
    private sealed record GuildChange(JsonObject Before, JsonObject After, Func<IGuildServerAdministration, ValueTask<GuildAdminResult>> ApplyAsync);
}
