// <copyright file="ResetStatPreset.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Resets;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// A character's fixed allocation of earned points, reapplied only after a full stat and point reset.
/// </summary>
internal sealed class ResetStatPreset
{
    private static readonly AttributeDefinition[] Targets =
        [Stats.BaseStrength, Stats.BaseAgility, Stats.BaseVitality, Stats.BaseEnergy, Stats.BaseLeadership];

    private readonly ushort[] _amounts;

    private ResetStatPreset(ushort[] amounts) => this._amounts = amounts;

    /// <summary>Gets the total number of earned level-up points spent by the preset.</summary>
    internal int Total => this._amounts.Sum(amount => (int)amount);

    /// <summary>Parses four stat allocations, with optional leadership for eligible classes.</summary>
    /// <param name="values">The command arguments.</param>
    internal static ResetStatPreset? Parse(string[] values)
    {
        if (values.Length is not (4 or 5))
        {
            return null;
        }

        var amounts = new ushort[Targets.Length];
        for (var i = 0; i < values.Length; i++)
        {
            if (!ushort.TryParse(values[i], out amounts[i]))
            {
                return null;
            }
        }

        return new ResetStatPreset(amounts);
    }

    /// <summary>Checks the target budget, class and stat limits before fees or character mutations.</summary>
    /// <param name="player">The player.</param>
    /// <param name="configuration">The reset profile.</param>
    /// <param name="budget">The awarded point pool after reset.</param>
    internal bool CanApply(Player player, ResetConfiguration configuration, int budget)
    {
        if (!configuration.ResetStats || !configuration.ReplacePointsPerReset || this.Total > budget
            || player.SelectedCharacter?.CharacterClass is not { } characterClass || player.Attributes is null)
        {
            return false;
        }

        for (var i = 0; i < Targets.Length; i++)
        {
            if (this._amounts[i] == 0)
            {
                continue;
            }

            if (characterClass.GetStatAttribute(Targets[i]) is not { IncreasableByPlayer: true, Attribute: { } attribute } stat
                || stat.BaseValue + this._amounts[i] > ushort.MaxValue
                || (attribute.MaximumValue is { } maximum && stat.BaseValue + this._amounts[i] > maximum))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Spends a validated allocation from the reset point pool after the base stats were reset.</summary>
    /// <param name="player">The player.</param>
    internal void Apply(Player player)
    {
        for (var i = 0; i < Targets.Length; i++)
        {
            if (this._amounts[i] > 0)
            {
                player.Attributes![Targets[i]] += this._amounts[i];
            }
        }

        player.SelectedCharacter!.LevelUpPoints -= this.Total;
    }

    /// <summary>Gets the stat amounts and their total for a localized status message.</summary>
    internal object[] GetDisplayValues() => [this._amounts[0], this._amounts[1], this._amounts[2], this._amounts[3], this._amounts[4], this.Total];
}