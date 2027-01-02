// <copyright file="AutoResetChatCommandPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Resets;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Allows a player to start or stop automatic reset and choose a fixed stat allocation.
/// </summary>
[PlugIn]
[Guid("afdce5e8-ede5-4611-b529-e44f0683b192")]
[Display(Name = nameof(PlugInResources.AutoResetChatCommandPlugIn_Name), Description = nameof(PlugInResources.AutoResetChatCommandPlugIn_Description), ResourceType = typeof(PlugInResources))]
[ChatCommandHelp(Command)]
public sealed class AutoResetChatCommandPlugIn : IChatCommandPlugIn
{
    private const string Command = "/autoreset";

    /// <inheritdoc />
    public string Key => Command;

    /// <inheritdoc />
    public CharacterStatus MinCharacterStatusRequirement => CharacterStatus.Normal;

    /// <inheritdoc />
    public ValueTask HandleCommandAsync(Player player, string command)
        => player.RunPersistenceExclusiveAsync(async () =>
        {
            if (AutoResetFeaturePlugIn.Get(player) is not { Configuration: { } configuration } feature
                || player.GameContext.FeaturePlugIns.GetPlugIn<ResetFeaturePlugIn>()?.Configuration is not { } reset
                || player.Attributes is not { } stats)
            {
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetUnavailable)).ConfigureAwait(false);
                return;
            }

            var args = command.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var entry = feature.Find(player);
            if (entry is { PendingSave: true })
            {
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPending)).ConfigureAwait(false);
                return;
            }

            var count = (int)stats[Stats.Resets];
            if (args.Length >= 2 && args[1] == "preset")
            {
                if (args is [_, _, "clear"])
                {
                    if (entry is not null)
                    {
                        entry.Preset = null;
                    }

                    await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPresetCleared)).ConfigureAwait(false);
                    return;
                }

                if (args.Length == 2)
                {
                    if (entry?.Preset is { } current)
                    {
                        await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPresetStatus), current.GetDisplayValues()).ConfigureAwait(false);
                    }
                    else
                    {
                        await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPresetNone)).ConfigureAwait(false);
                    }

                    return;
                }

                var preset = ResetStatPreset.Parse(args[2..]);
                if (preset is null || count == int.MaxValue || !preset.CanApply(player, reset, ResetProgressionCalculator.Calculate(count, (int)stats[Stats.PointsPerReset], reset).TotalPointsAfterReset))
                {
                    await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPresetInvalid)).ConfigureAwait(false);
                    return;
                }

                entry ??= feature.Enroll(player);
                entry.Preset = preset;
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPresetStatus), preset.GetDisplayValues()).ConfigureAwait(false);
                return;
            }

            var target = int.MaxValue;
            switch (args)
            {
                case [_, "off" or "master"]:
                    if (entry is not null)
                    {
                        entry.Target = 0;
                    }

                    break;
                case [_, "on"]:
                case [_, "on", var number] when int.TryParse(number, out target):
                    if (!AutoResetFeaturePlugIn.CanAutoReset(reset, count) || target <= count
                        || (reset.ResetLimit is > 0 && target != int.MaxValue && target > reset.ResetLimit.Value))
                    {
                        await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetUnavailable)).ConfigureAwait(false);
                        return;
                    }

                    entry ??= feature.Enroll(player);
                    entry.Target = target;
                    break;
                case [_]:
                case [_, "status"]:
                    break;
                default:
                    await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetUsage)).ConfigureAwait(false);
                    return;
            }

            var key = entry switch
            {
                { Target: int.MaxValue } => nameof(PlayerMessage.AutoResetOn),
                { Target: > 0 } => nameof(PlayerMessage.AutoResetTarget),
                _ => nameof(PlayerMessage.AutoResetOff),
            };
            await player.ShowLocalizedBlueMessageAsync(key, entry?.Target, configuration.AllowOffline).ConfigureAwait(false);
        });
}
