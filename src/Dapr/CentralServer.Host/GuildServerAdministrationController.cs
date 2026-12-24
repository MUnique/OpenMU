// <copyright file="GuildServerAdministrationController.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.CentralServer.Host;

using Microsoft.AspNetCore.Mvc;
using MUnique.OpenMU.Dapr.Common;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.ServerClients;

/// <summary>
/// The API controller for the administrative changes of guilds, which are requested by the admin panel.
/// </summary>
/// <param name="guildServer">The guild server.</param>
[ApiController]
[Route(CentralServer.GuildServerAdministrationRoute)]
[ServiceFilter(typeof(DaprAppTokenAuthorizationFilter))]
public class GuildServerAdministrationController(IGuildServerAdministration guildServer) : ControllerBase
{
    /// <summary>Changes the notice of a guild.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.ChangeNoticeAsync))]
    public ValueTask<GuildAdminResult> ChangeNoticeAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.ChangeNoticeAsync(data.GuildId, data.Notice);

    /// <summary>Adds a character to a guild.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.AddMemberAsync))]
    public ValueTask<GuildAdminResult> AddMemberAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.AddMemberAsync(data.GuildId, data.CharacterId, data.CharacterName, data.ServerId);

    /// <summary>Removes a member of a guild.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.RemoveMemberAsync))]
    public ValueTask<GuildAdminResult> RemoveMemberAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.RemoveMemberAsync(data.GuildId, data.CharacterId);

    /// <summary>Changes the position of a member.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.ChangeMemberPositionAsync))]
    public ValueTask<GuildAdminResult> ChangeMemberPositionAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.ChangeMemberPositionAsync(data.GuildId, data.CharacterId, data.Position, data.MasterTotalLevel);

    /// <summary>Transfers the leadership of a guild.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.ChangeGuildMasterAsync))]
    public ValueTask<GuildAdminResult> ChangeGuildMasterAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.ChangeGuildMasterAsync(data.GuildId, data.CharacterId, data.MasterTotalLevel);

    /// <summary>Adds a guild to an alliance.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.JoinAllianceAsync))]
    public ValueTask<GuildAdminResult> JoinAllianceAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.JoinAllianceAsync(data.GuildId, data.OtherGuildId, data.MaximumAllianceSize);

    /// <summary>Removes a guild from its alliance.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.LeaveAllianceAsync))]
    public ValueTask<GuildAdminResult> LeaveAllianceAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.LeaveAllianceAsync(data.GuildId);

    /// <summary>Creates or removes a rivalry.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.ChangeRivalryAsync))]
    public ValueTask<GuildAdminResult> ChangeRivalryAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.ChangeRivalryAsync(data.GuildId, data.OtherGuildId, data.Create);

    /// <summary>Disbands a guild.</summary>
    /// <param name="data">The arguments.</param>
    /// <returns>The result.</returns>
    [HttpPost(nameof(IGuildServerAdministration.DisbandAsync))]
    public ValueTask<GuildAdminResult> DisbandAsync([FromBody] GuildAdministrationArguments data)
        => guildServer.DisbandAsync(data.GuildId);
}
