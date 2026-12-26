// <copyright file="RespawnAfterDeathPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Schedules the respawn of a player which died.
/// </summary>
/// <remarks>
/// The respawn itself is coordinated by the <see cref="RespawnCoordinator"/>, which binds it to the
/// life of the death. The plugin runs before the other plugins of its point, so that the respawn is
/// scheduled even if one of them fails.
/// </remarks>
[PlugIn]
[PlugInOrder(-200)]
[Display(Name = nameof(PlugInResources.RespawnAfterDeathPlugIn_Name), Description = nameof(PlugInResources.RespawnAfterDeathPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("20451C8E-6F7F-4621-8AEA-3F6E2AF06A57")]
public class RespawnAfterDeathPlugIn : IAttackableGotKilledPlugIn
{
    /// <inheritdoc />
    public ValueTask AttackableGotKilledAsync(IAttackable killed, IAttacker? killer)
    {
        if (killed is Player player)
        {
            // The coordinator waits for the respawn delay, so it must not block the kill notification.
            player.ScheduleRespawnAfterDeath();
        }

        return ValueTask.CompletedTask;
    }
}
