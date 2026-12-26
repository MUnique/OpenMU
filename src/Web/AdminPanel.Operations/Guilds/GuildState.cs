// <copyright file="GuildState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Guilds;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;

using Guild = MUnique.OpenMU.DataModel.Entities.Guild;

/// <summary>The saved state of a guild. The guild server saves each change immediately.</summary>
/// <param name="Guild">The guild.</param>
/// <param name="MemberNames">The names of the members.</param>
internal sealed record GuildState(Guild Guild, IReadOnlyDictionary<Guid, string> MemberNames)
{
    /// <summary>Gets the identifier.</summary>
    public Guid Id => this.Guild.Id;

    /// <summary>Gets the name.</summary>
    public string Name => this.Guild.Name ?? string.Empty;

    /// <summary>Gets the guild master, if there is one.</summary>
    public GuildMember? Master => this.Guild.Members.FirstOrDefault(member => member.Status == GuildPosition.GuildMaster);

    /// <summary>Gets a value indicating whether the guild leads an alliance.</summary>
    public bool IsAllianceMaster => this.Guild.AllianceGuild is { } master && master.GetId() == this.Id;

    /// <summary>Gets the name of a member.</summary>
    /// <param name="member">The member.</param>
    /// <returns>The name.</returns>
    public string GetName(GuildMember member) => this.MemberNames.GetValueOrDefault(member.Id) ?? member.Id.ToString();

    /// <summary>Finds a member by its exact name.</summary>
    /// <param name="characterName">The name of the character.</param>
    /// <returns>The member.</returns>
    public GuildMember GetMember(string characterName)
        => this.Guild.Members.FirstOrDefault(member => this.MemberNames.GetValueOrDefault(member.Id) == characterName)
           ?? throw new AdminOperationException($"{characterName} isn't a member of {this.Name}. Use guilds_get to list the members.", AdminOperationErrorKind.InvalidInput);
}
