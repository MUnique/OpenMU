// <copyright file="PlayerDropsItemAfterDeathPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using System.Threading;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Drops an item of a player which died in a player killer state.
/// </summary>
/// <remarks>
/// The selected item is dropped as it is. It is not handled like a manual drop, so item boxes are dropped
/// as boxes and lost maps as maps, instead of being opened or used.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugIn_Name), Description = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("7B4048EC-E819-4680-B40D-404B7EC362A1")]
public class PlayerDropsItemAfterDeathPlugIn : IAttackableGotKilledPlugIn, ISupportCustomConfiguration<PlayerDropsItemAfterDeathPlugInConfiguration>, ISupportDefaultCustomConfiguration
{
    private readonly IRandomizer _randomizer;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerDropsItemAfterDeathPlugIn"/> class.
    /// </summary>
    public PlayerDropsItemAfterDeathPlugIn()
        : this(Rand.GetRandomizer())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerDropsItemAfterDeathPlugIn"/> class.
    /// </summary>
    /// <param name="randomizer">The randomizer.</param>
    internal PlayerDropsItemAfterDeathPlugIn(IRandomizer randomizer)
    {
        this._randomizer = randomizer;
    }

    /// <inheritdoc/>
    public PlayerDropsItemAfterDeathPlugInConfiguration? Configuration { get; set; }

    /// <inheritdoc/>
    public async ValueTask AttackableGotKilledAsync(IAttackable killed, IAttacker? killer)
    {
        if (killed is not Player player
            || player.SelectedCharacter is not { } character
            || player.Inventory is null
            || player.CurrentMap is not { } map)
        {
            return;
        }

        // Summons and pets act on behalf of their owner, so the owner is responsible for the kill.
        var responsiblePlayer = killer.GetResponsiblePlayer();
        if (IsDropPrevented(player, responsiblePlayer))
        {
            return;
        }

        var configuration = this.Configuration ??= PlayerDropsItemAfterDeathPlugInConfiguration.CreateDefault();
        var state = character.State;
        var position = player.Position;

        if (responsiblePlayer is not null && !ReferenceEquals(responsiblePlayer, player))
        {
            RunDetached(player, () => DropAfterDeathAsync(player, map, position, state, configuration, this._randomizer));
            return;
        }

        await DropAfterDeathAsync(player, map, position, state, configuration, this._randomizer).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public object CreateDefaultConfig()
    {
        return PlayerDropsItemAfterDeathPlugInConfiguration.CreateDefault();
    }

    private static async Task DropAfterDeathAsync(
        Player player,
        GameMap map,
        Point position,
        HeroState state,
        PlayerDropsItemAfterDeathPlugInConfiguration configuration,
        IRandomizer randomizer)
    {
        await player.RunPersistenceExclusiveAsync(async () =>
        {
            if (player.SelectedCharacter is null
                || player.Inventory is null
                || !IsDropChanceApplied(configuration, state, randomizer)
                || DeathDropItemSelector.SelectItem(player, state, configuration) is not { } item)
            {
                return;
            }

            var result = await player.DropInventoryItemOnGroundAsync(item, position, map).ConfigureAwait(false);
            if (result == ItemDropResult.Dropped)
            {
                player.Logger.LogInformation("Player {Player} dropped {Item} when it died in state {State}.", player, item, state);
            }
        }).ConfigureAwait(false);
    }

    private static void RunDetached(Player player, Func<Task> operation)
    {
        // The killer's packet handler holds the killer's persistence lock. The drop must acquire the victim's
        // lock independently, so it runs in a detached flow which neither waits while holding the killer's lock
        // nor inherits its reentrancy state.
        using (ExecutionContext.SuppressFlow())
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await operation().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    player.Logger.LogError(ex, "Error while dropping an item after the death of {Player}.", player);
                }
            });
        }
    }

    private static bool IsDropPrevented(Player player, Player? responsiblePlayer)
    {
        if (player.CurrentMiniGame is not null
            || player.Attributes?[Stats.DeathPenaltyProtection] > 0)
        {
            return true;
        }

        return responsiblePlayer?.IsKillContextExemptFromPlayerKillPenalty(player) is true;
    }

    private static bool IsDropChanceApplied(PlayerDropsItemAfterDeathPlugInConfiguration configuration, HeroState state, IRandomizer randomizer)
    {
        var chancePercentage = configuration.DropChances
            .FirstOrDefault(chance => chance is not null && chance.State == state)?.ChancePercentage ?? 0;
        return chancePercentage > 0 && randomizer.NextRandomBool(chancePercentage / 100.0);
    }
}
