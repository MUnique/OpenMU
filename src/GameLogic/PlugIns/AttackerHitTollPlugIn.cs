// <copyright file="AttackerHitTollPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Applies the health toll which an attacker pays for a hit it dealt, e.g. a skill's toll.
/// </summary>
/// <remarks>
/// The toll can kill the attacker. The plugin runs before the other plugins of its point, so the
/// health toll is taken before their effects are applied.
/// </remarks>
[PlugIn]
[PlugInOrder(-200)]
[Display(Name = nameof(PlugInResources.AttackerHitTollPlugIn_Name), Description = nameof(PlugInResources.AttackerHitTollPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("4851F052-5501-4A16-A6E1-4D36662BC9D9")]
public class AttackerHitTollPlugIn : IAttackerHitTargetPlugIn
{
    /// <inheritdoc />
    public async ValueTask AttackerHitTargetAsync(IAttacker attacker, IAttackable target, HitInfo hitInfo, SkillEntry? skill)
    {
        if (attacker is not Player player || player.Attributes is not { } attributes)
        {
            return;
        }

        var healthToll = attributes[Stats.HealthLossAfterDealtHit];
        if (target is Player targetPlayer)
        {
            healthToll += targetPlayer.Attributes?[Stats.HealthLossInflictedOnAttacker] ?? 0;
        }

        if (skill?.EnsureSkillAttributes(attributes) is { } skillAttributes
            && skillAttributes[Stats.SkillHealthLossAfterDealtHit] > 0)
        {
            healthToll += skillAttributes[Stats.SkillHealthLossAfterDealtHit];
        }

        await player.ApplyHealthTollAsync(healthToll).ConfigureAwait(false);
    }
}
