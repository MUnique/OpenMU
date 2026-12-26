// <copyright file="GuildServerAdministration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.ServerClients;

using System.Threading;
using Dapr.Client;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Implementation of an <see cref="IGuildServerAdministration"/> which accesses the guild server of the central
/// server remotely over Dapr.
/// </summary>
/// <remarks>
/// In contrast to the <see cref="GuildServer"/>, it doesn't handle exceptions: when the central server doesn't answer,
/// the administrator has to know that the outcome is uncertain.
/// </remarks>
/// <param name="daprClient">The dapr client.</param>
public sealed class GuildServerAdministration(DaprClient daprClient) : IGuildServerAdministration
{
    /// <inheritdoc />
    public ValueTask<GuildAdminResult> ChangeNoticeAsync(Guid guildId, string notice)
        => this.InvokeAsync(nameof(this.ChangeNoticeAsync), new(guildId) { Notice = notice });

    /// <inheritdoc />
    public ValueTask<GuildAdminResult> AddMemberAsync(Guid guildId, Guid characterId, string characterName, byte? serverId)
        => this.InvokeAsync(nameof(this.AddMemberAsync), new(guildId) { CharacterId = characterId, CharacterName = characterName, ServerId = serverId });

    /// <inheritdoc />
    public ValueTask<GuildAdminResult> RemoveMemberAsync(Guid guildId, Guid characterId)
        => this.InvokeAsync(nameof(this.RemoveMemberAsync), new(guildId) { CharacterId = characterId });

    /// <inheritdoc />
    public ValueTask<GuildAdminResult> ChangeMemberPositionAsync(Guid guildId, Guid characterId, GuildPosition position, int masterTotalLevel)
        => this.InvokeAsync(nameof(this.ChangeMemberPositionAsync), new(guildId) { CharacterId = characterId, Position = position, MasterTotalLevel = masterTotalLevel });

    /// <inheritdoc />
    public ValueTask<GuildAdminResult> ChangeGuildMasterAsync(Guid guildId, Guid characterId, int masterTotalLevel)
        => this.InvokeAsync(nameof(this.ChangeGuildMasterAsync), new(guildId) { CharacterId = characterId, MasterTotalLevel = masterTotalLevel });

    /// <inheritdoc />
    public ValueTask<GuildAdminResult> JoinAllianceAsync(Guid masterGuildId, Guid guildId, int maximumAllianceSize)
        => this.InvokeAsync(nameof(this.JoinAllianceAsync), new(masterGuildId) { OtherGuildId = guildId, MaximumAllianceSize = maximumAllianceSize });

    /// <inheritdoc />
    public ValueTask<GuildAdminResult> LeaveAllianceAsync(Guid guildId)
        => this.InvokeAsync(nameof(this.LeaveAllianceAsync), new(guildId));

    /// <inheritdoc />
    public ValueTask<GuildAdminResult> ChangeRivalryAsync(Guid guildId, Guid rivalGuildId, bool create)
        => this.InvokeAsync(nameof(this.ChangeRivalryAsync), new(guildId) { OtherGuildId = rivalGuildId, Create = create });

    /// <inheritdoc />
    public ValueTask<GuildAdminResult> DisbandAsync(Guid guildId)
        => this.InvokeAsync(nameof(this.DisbandAsync), new(guildId));

    private async ValueTask<GuildAdminResult> InvokeAsync(string method, GuildAdministrationArguments arguments)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        return await daprClient.InvokeMethodAsync<GuildAdministrationArguments, GuildAdminResult>(CentralServer.AppId, $"{CentralServer.GuildServerAdministrationRoute}/{method}", arguments, timeout.Token).ConfigureAwait(false);
    }
}
