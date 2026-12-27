// <copyright file="MaceMasteryStunPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Applies the stun of the mace mastery to the target of a hit, if the target is still alive.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.MaceMasteryStunPlugIn_Name), Description = nameof(PlugInResources.MaceMasteryStunPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("7CECD197-4453-4E23-BD5D-AC103DC93DFF")]
public class MaceMasteryStunPlugIn : IAttackerHitTargetPlugIn, ISupportCustomConfiguration<MaceMasteryStunConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public MaceMasteryStunConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new MaceMasteryStunConfiguration();

    /// <inheritdoc />
    public async ValueTask AttackerHitTargetAsync(IAttacker attacker, IAttackable target, HitInfo hitInfo, SkillEntry? skill)
    {
        if (attacker is not Player player
            || player.Attributes is not { } attributes
            || !target.IsAlive
            || !Rand.NextRandomBool(attributes[Stats.MaceMasteryStunChance]))
        {
            return;
        }

        var configuration = this.Configuration ??= new MaceMasteryStunConfiguration();
        await target.ApplyStunEffectAsync(player.GameContext.Configuration, configuration.StunDuration).ConfigureAwait(false);
    }
}
