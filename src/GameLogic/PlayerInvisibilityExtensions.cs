// <copyright file="PlayerInvisibilityExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Extensions to add and remove the invisibility effect of a <see cref="Player"/>.
/// </summary>
public static class PlayerInvisibilityExtensions
{
    /// <summary>
    /// Adds the invisible effect.
    /// </summary>
    /// <param name="player">The player.</param>
    public static async ValueTask AddInvisibleEffectAsync(this Player player)
    {
        var invisibleEffect = FindInvisibleEffect(player);
        if (invisibleEffect is null)
        {
            player.Logger.LogError("Invisible effect not found!");
            return;
        }

        var (duration, powerUps) = player.CreateMagicEffectPowerUp(invisibleEffect);
        var magicEffect = new MagicEffect(TimeSpan.FromSeconds(duration.Value), invisibleEffect, powerUps.Select(p => new MagicEffect.ElementWithTarget(p.BuffPowerUp, p.Target)).ToArray());
        await player.MagicEffectList.AddEffectAsync(magicEffect).ConfigureAwait(false);

        if (player.CurrentMap is { } currentMap)
        {
            await currentMap.RespawnAsync(player).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Removes the invisible effect and respawns the player on the current map.
    /// </summary>
    /// <param name="player">The player.</param>
    public static async ValueTask RemoveInvisibleEffectAsync(this Player player)
    {
        if (await TryRemoveInvisibleEffectAsync(player).ConfigureAwait(false)
            && player.CurrentMap is { } currentMap)
        {
            await currentMap.RespawnAsync(player).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Removes the invisible effect without respawning the player on the current map.
    /// </summary>
    /// <param name="player">The player.</param>
    public static async ValueTask RemoveInvisibleEffectWithoutRespawnAsync(this Player player)
    {
        await TryRemoveInvisibleEffectAsync(player).ConfigureAwait(false);
    }

    private static async ValueTask<bool> TryRemoveInvisibleEffectAsync(Player player)
    {
        var invisibleEffect = FindInvisibleEffect(player);
        if (invisibleEffect is null || !player.MagicEffectList.TryGetEffect(invisibleEffect, out var activeEffect))
        {
            return false;
        }

        await activeEffect.DisposeAsync().ConfigureAwait(false);
        return true;
    }

    private static MagicEffectDefinition? FindInvisibleEffect(Player player)
    {
        return player.GameContext.Configuration.MagicEffects.FirstOrDefault(
            e => e.PowerUpDefinitions.Any(p => p.TargetAttribute == Stats.IsInvisible));
    }
}
