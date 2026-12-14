// <copyright file="BaseStatLimits.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Limits the base stats (strength, agility, vitality, energy and leadership) which a player can increase.
/// </summary>
internal static class BaseStatLimits
{
    /// <summary>
    /// The maximum value of a base stat.
    /// </summary>
    /// <remarks>
    /// The clients keep the base stats in unsigned 16-bit integers, so a value above 65535 wraps around
    /// and the client shows a small value and calculates its requirements, damage and defense with it.
    /// 65000 keeps a margin below that.
    /// </remarks>
    internal const float MaximumValue = 65000;

    /// <summary>
    /// Gets the limited base stats.
    /// </summary>
    internal static IReadOnlyList<AttributeDefinition> Attributes { get; } =
    [
        Stats.BaseStrength,
        Stats.BaseAgility,
        Stats.BaseVitality,
        Stats.BaseEnergy,
        Stats.BaseLeadership,
    ];

    /// <summary>
    /// Sets <see cref="MaximumValue"/> as the maximum of the base stats of the game configuration.
    /// A maximum which is already lower is kept.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Apply(GameConfiguration gameConfiguration)
    {
        foreach (var attribute in gameConfiguration.Attributes.Where(Attributes.Contains))
        {
            if (attribute.MaximumValue is not { } maximumValue || maximumValue > MaximumValue)
            {
                attribute.MaximumValue = MaximumValue;
            }
        }
    }
}
