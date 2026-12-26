// <copyright file="TopDamageTrackingPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Remembers the damage which players deal to the configured monsters with a <see cref="TopDamageTracker"/>,
/// and logs the player who dealt the most damage when one of them dies.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.TopDamageTrackingPlugIn_Name), Description = nameof(PlugInResources.TopDamageTrackingPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("D08B0FFD-78AE-4518-88C8-E997E8EF7268")]
public class TopDamageTrackingPlugIn : IAttackableGotHitPlugIn, IAttackableGotKilledPlugIn, ISupportCustomConfiguration<TopDamageTrackingPlugInConfiguration>, ISupportDefaultCustomConfiguration, IDisabledByDefault
{
    /// <inheritdoc />
    public TopDamageTrackingPlugInConfiguration? Configuration { get; set; }

    /// <summary>
    /// Gets the tracker.
    /// </summary>
    internal TopDamageTracker Tracker { get; } = new(new TopDamageSettings());

    /// <inheritdoc />
    public ValueTask AttackableGotHitAsync(IAttackable attackable, IAttacker attacker, HitInfo hitInfo)
    {
        if (!this.IsConfigured(attackable))
        {
            return ValueTask.CompletedTask;
        }

        this.Tracker.TryTrack(attackable);
        this.Tracker.AddHit(attackable, attacker, hitInfo.TotalDamage);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask AttackableGotKilledAsync(IAttackable killed, IAttacker? killer)
    {
        if (!this.IsConfigured(killed))
        {
            return ValueTask.CompletedTask;
        }

        if (this.Tracker.GetTopDamagePlayer(killed) is { } topDamagePlayer)
        {
            topDamagePlayer.Logger.LogInformation("{Player} dealt the most damage to {Monster}.", topDamagePlayer, killed);
        }

        this.Tracker.Untrack(killed);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new TopDamageTrackingPlugInConfiguration();

    private bool IsConfigured(IAttackable attackable)
    {
        var configuration = this.Configuration ??= new TopDamageTrackingPlugInConfiguration();
        this.Tracker.Settings = configuration.Settings;
        return attackable is AttackableNpcBase npc && configuration.MonsterNumbers.Contains(npc.Definition.Number);
    }
}
