// <copyright file="GuildAdministrationArguments.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.ServerClients;

using MUnique.OpenMU.Interfaces;

/// <summary>
/// Arguments for the methods of the <see cref="IGuildServerAdministration"/>.
/// </summary>
/// <param name="GuildId">The persistent identifier of the guild.</param>
public record GuildAdministrationArguments(Guid GuildId)
{
    /// <summary>
    /// Gets the persistent identifier of the other guild of an alliance or rivalry.
    /// </summary>
    public Guid OtherGuildId { get; init; }

    /// <summary>
    /// Gets the character identifier of the member.
    /// </summary>
    public Guid CharacterId { get; init; }

    /// <summary>
    /// Gets the name of the character.
    /// </summary>
    public string CharacterName { get; init; } = string.Empty;

    /// <summary>
    /// Gets the notice.
    /// </summary>
    public string Notice { get; init; } = string.Empty;

    /// <summary>
    /// Gets the position of the member.
    /// </summary>
    public GuildPosition Position { get; init; }

    /// <summary>
    /// Gets the combined normal and master level of the guild master.
    /// </summary>
    public int MasterTotalLevel { get; init; }

    /// <summary>
    /// Gets the maximum number of guilds in an alliance.
    /// </summary>
    public int MaximumAllianceSize { get; init; }

    /// <summary>
    /// Gets the server on which the character plays, if any.
    /// </summary>
    public byte? ServerId { get; init; }

    /// <summary>
    /// Gets a value indicating whether the relationship is created or removed.
    /// </summary>
    public bool Create { get; init; }
}
