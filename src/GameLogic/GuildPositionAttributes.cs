// <copyright file="GuildPositionAttributes.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// The attributes of a player which reflect the position in the guild, so that it can be a requirement, e.g. of a skill.
/// </summary>
/// <remarks>
/// There is one attribute for each group of positions instead of one with the position as value,
/// because a requirement only has a minimum value and the positions have no ascending order.
/// </remarks>
internal sealed class GuildPositionAttributes
{
    private readonly SimpleElement _guildMaster = new(0, AggregateType.AddRaw);
    private readonly SimpleElement _commander = new(0, AggregateType.AddRaw);
    private readonly SimpleElement _battleMaster = new(0, AggregateType.AddRaw);

    /// <summary>
    /// Initializes a new instance of the <see cref="GuildPositionAttributes"/> class.
    /// </summary>
    /// <param name="attributes">The attribute system of the player.</param>
    /// <param name="position">The position of the player; <c>null</c>, if the player has no guild.</param>
    public GuildPositionAttributes(IAttributeSystem attributes, GuildPosition? position)
    {
        this.SetPosition(position);
        attributes.AddElement(this._guildMaster, Stats.IsGuildMaster);
        attributes.AddElement(this._commander, Stats.IsGuildCommander);
        attributes.AddElement(this._battleMaster, Stats.IsGuildBattleMaster);
    }

    /// <summary>
    /// Sets the position of the player in the guild.
    /// </summary>
    /// <param name="position">The position; <c>null</c>, if the player has no guild.</param>
    public void SetPosition(GuildPosition? position)
    {
        this._guildMaster.Value = position is GuildPosition.GuildMaster ? 1 : 0;
        this._commander.Value = position is GuildPosition.GuildMaster or GuildPosition.AssistantMaster ? 1 : 0;
        this._battleMaster.Value = position is GuildPosition.BattleMaster ? 1 : 0;
    }
}
