// <copyright file="GuildCharacter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Guilds;

using MUnique.OpenMU.DataModel.Entities;

/// <summary>The data of a character which decides about its rights in a guild.</summary>
/// <param name="Id">The character identifier.</param>
/// <param name="Name">The name.</param>
/// <param name="Level">The normal level.</param>
/// <param name="MasterLevel">The master level.</param>
/// <param name="Gens">The gens family.</param>
/// <param name="ServerId">The game server on which the character currently plays, if any.</param>
internal sealed record GuildCharacter(Guid Id, string Name, int Level, int MasterLevel, GensType Gens, byte? ServerId)
{
    /// <summary>Gets the combined level, which limits the number of battle masters of a guild master.</summary>
    public int TotalLevel => this.Level + this.MasterLevel;
}
