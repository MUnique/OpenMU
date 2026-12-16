// <copyright file="BaseStatLimits.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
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

    /// <summary>
    /// Lowers every base stat of the characters which is above <see cref="MaximumValue"/> to it,
    /// and gives the difference back to the character as <see cref="Character.LevelUpPoints"/>.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <returns>The async task.</returns>
    /// <remarks>
    /// Call it before <see cref="Apply"/>, because a stat is read through its maximum.
    /// </remarks>
    internal static async ValueTask RefundExcessAsync(IContext context)
    {
        var limitedIds = Attributes.Select(attribute => attribute.Id).ToHashSet();
        var characters = context is ICharacterStatUpdateContext statUpdateContext
            ? await statUpdateContext.GetCharactersWithStatsAboveAsync(limitedIds, MaximumValue).ConfigureAwait(false)
            : await context.GetAsync<Character>().ConfigureAwait(false);
        foreach (var character in characters)
        {
            foreach (var stat in character.Attributes.Where(stat => stat.Definition is { } definition && limitedIds.Contains(definition.Id)))
            {
                var excess = (int)(stat.Value - MaximumValue);
                if (excess > 0)
                {
                    stat.Value = MaximumValue;
                    character.LevelUpPoints += excess;
                }
            }
        }
    }
}
