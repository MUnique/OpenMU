// <copyright file="DrainLifeSkillPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Handles the drain life skill of the summoner class. Additionally to the attacked target, it regains life for damage dealt.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.DrainLifeSkillPlugIn_Name), Description = nameof(PlugInResources.DrainLifeSkillPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("9A5A5671-3A8C-4C01-984F-1A8F8E0E7BDA")]
public class DrainLifeSkillPlugIn : IAreaSkillPlugIn, ISupportCustomConfiguration<DrainLifeSkillConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc/>
    public short Key => 214;

    /// <inheritdoc />
    public DrainLifeSkillConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new DrainLifeSkillConfiguration();

    /// <inheritdoc/>
    public async ValueTask AfterTargetGotAttackedAsync(IAttacker attacker, IAttackable target, SkillEntry skillEntry, Point targetAreaCenter, HitInfo? hitInfo)
    {
        var isMiss = hitInfo is { HealthDamage: 0, ShieldDamage: 0 };
        if (attacker is not Player attackerPlayer
            || attackerPlayer.Attributes is not { } playerAttributes
            || hitInfo is not { } hit
            || isMiss)
        {
            return;
        }

        var configuration = this.Configuration ??= new DrainLifeSkillConfiguration();
        var restoreHealth = playerAttributes[Stats.DrainLifeStrBonusHealing];

        if (target is Player)
        {
            restoreHealth += Divide(playerAttributes[Stats.TotalEnergy], configuration.PlayerEnergyDivisor) + (hit.TotalDamage * configuration.PlayerDamageFactor);
        }
        else
        {
            restoreHealth += Divide(playerAttributes[Stats.TotalEnergy], configuration.MonsterEnergyDivisor) + Divide(target.Attributes[Stats.Level], configuration.MonsterLevelDivisor);
        }

        await attackerPlayer.RestoreWholePointsAsync(Stats.CurrentHealth, restoreHealth).ConfigureAwait(false);
    }

    /// <summary>
    /// Divides the value. An invalid divisor turns this part of the restored health off.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="divisor">The configured divisor.</param>
    /// <returns>The result of the division.</returns>
    private static float Divide(float value, float divisor) => divisor > 0 ? value / divisor : 0;
}