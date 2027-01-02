// <copyright file="AutoResetFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Resets;

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Stores explicit auto-reset plans and checks eligibility under the player's persistence lock.
/// Reset fees, levels, and points are taken from the existing Reset plugin.
/// </summary>
[PlugIn]
[Guid("5ffd38a4-d6f5-4e67-b728-0058dd174afd")]
[Display(Name = nameof(PlugInResources.AutoResetFeaturePlugIn_Name), Description = nameof(PlugInResources.AutoResetFeaturePlugIn_Description), ResourceType = typeof(PlugInResources))]
public sealed class AutoResetFeaturePlugIn : IFeaturePlugIn, ISupportCustomConfiguration<AutoResetConfiguration>, ISupportDefaultCustomConfiguration, IDisabledByDefault
{
    private readonly ConcurrentDictionary<Guid, AutoResetEnrollment> _entries = new();

    /// <inheritdoc />
    public AutoResetConfiguration? Configuration { get; set; } = new();

    /// <inheritdoc />
    public object CreateDefaultConfig() => new AutoResetConfiguration();

    /// <summary>Resolves the active feature for a regular player; not for bots or templates.</summary>
    /// <param name="player">The player.</param>
    internal static AutoResetFeaturePlugIn? Get(Player player)
    {
        if (player is Bots.BotPlayer || player.Account is not { IsBot: false, IsTemplate: false }
            || player.SelectedCharacter is not { Id: var id } || id == Guid.Empty)
        {
            return null;
        }

        return player.GameContext.FeaturePlugIns.GetPlugIn<AutoResetFeaturePlugIn>();
    }

    /// <summary>Checks that an automatic reset would continue play without teleport or logout.</summary>
    /// <param name="configuration">The native reset settings.</param>
    /// <param name="currentResetCount">The current reset count.</param>
    internal static bool CanAutoReset(ResetConfiguration configuration, int currentResetCount)
        => currentResetCount < int.MaxValue && !configuration.MoveHome && !configuration.LogOut
            && (configuration.ResetStats || !configuration.ReplacePointsPerReset)
            && configuration.LevelAfterReset >= 1
            && configuration.LevelAfterReset < ResetProgressionCalculator.GetRequiredLevel(configuration, currentResetCount + 1)
            && (configuration.ResetLimit is not > 0 || currentResetCount < configuration.ResetLimit.Value);

    /// <summary>Gets an existing plan without enrolling the player.</summary>
    /// <param name="player">The player.</param>
    internal AutoResetEnrollment? Find(Player player)
        => player.SelectedCharacter is { } character ? this._entries.GetValueOrDefault(character.Id) : null;

    /// <summary>Creates a plan only after an explicit player command.</summary>
    /// <param name="player">The player.</param>
    internal AutoResetEnrollment Enroll(Player player)
        => this._entries.GetOrAdd(player.SelectedCharacter!.Id, static _ => new());

    /// <summary>Checks a registered player under the same lock as manual actions and saves.</summary>
    /// <param name="player">The player.</param>
    internal async ValueTask CheckAsync(Player player)
    {
        if (this.Find(player) is not { Target: > 0 } entry || Get(player) != this)
        {
            return;
        }

        await player.RunPersistenceExclusiveAsync(async () =>
        {
            if (Get(player) != this || this.Find(player) != entry || entry.Target <= 0 || entry.PendingSave
                || this.Configuration is not { } configuration
                || player.GameContext.FeaturePlugIns.GetPlugIn<ResetFeaturePlugIn>()?.Configuration is not { } reset
                || (player is OfflinePlayer && !configuration.AllowOffline)
                || player.PlayerState.CurrentState != PlayerState.EnteredWorld || player.OpenedNpc is not null
                || player.TradingPartner is not null || player.CurrentMiniGame is not null || player.DuelRoom is not null
                || !player.IsAlive || player.Attributes is not { } stats)
            {
                return;
            }

            var count = (int)stats[Stats.Resets];
            if (count >= entry.Target || (reset.ResetLimit is > 0 && count >= reset.ResetLimit.Value))
            {
                entry.Target = 0;
                return;
            }

            if (!CanAutoReset(reset, count) || player.Level < ResetProgressionCalculator.GetRequiredLevel(reset, count + 1)
                || DateTime.UtcNow < entry.RetryAt)
            {
                return;
            }

            entry.RetryAt = DateTime.UtcNow.AddSeconds(Math.Clamp(configuration.RetrySeconds <= 0 ? 60 : configuration.RetrySeconds, 10, 3600));
            try
            {
                await new ResetCharacterAction(player).ExecuteAsync(true).ConfigureAwait(false);
            }
            catch (Exception)
            {
                entry.Target = 0;
                throw;
            }
        }).ConfigureAwait(false);
    }
}
