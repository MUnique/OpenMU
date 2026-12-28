// <copyright file="CastleSiegePlayerAttributes.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.CastleSiege;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// The attributes which a player has while being on the castle siege map.
/// The siege skills require them.
/// </summary>
internal sealed class CastleSiegePlayerAttributes
{
    private readonly IAttributeSystem? _attributes;
    private readonly IElement _occupant;
    private readonly SimpleElement _participant = new(0, AggregateType.AddRaw);

    /// <summary>
    /// Initializes a new instance of the <see cref="CastleSiegePlayerAttributes"/> class.
    /// </summary>
    /// <param name="attributes">The attribute system of the player. It's remembered, because the player gets a new one with the next character.</param>
    /// <param name="occupant">The element of <see cref="Stats.IsSiegeOccupant"/>, which is shared by all players on the siege map.</param>
    public CastleSiegePlayerAttributes(IAttributeSystem? attributes, IElement occupant)
    {
        this._attributes = attributes;
        this._occupant = occupant;
        attributes?.AddElement(occupant, Stats.IsSiegeOccupant);
        attributes?.AddElement(this._participant, Stats.IsSiegeParticipant);
    }

    /// <summary>
    /// Sets a value indicating whether the player belongs to a side of the siege.
    /// </summary>
    public bool IsParticipant
    {
        set => this._participant.Value = value ? 1 : 0;
    }

    /// <summary>
    /// Determines whether the elements were added to the specified attribute system.
    /// </summary>
    /// <param name="attributes">The attribute system.</param>
    /// <returns><c>true</c>, if the elements were added to the specified attribute system.</returns>
    public bool BelongsTo(IAttributeSystem? attributes) => ReferenceEquals(this._attributes, attributes);

    /// <summary>
    /// Removes the elements from the attribute system of the player.
    /// </summary>
    public void Remove()
    {
        this._attributes?.RemoveElement(this._occupant, Stats.IsSiegeOccupant);
        this._attributes?.RemoveElement(this._participant, Stats.IsSiegeParticipant);
    }
}
