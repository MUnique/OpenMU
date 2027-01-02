// <copyright file="ResetCharacterAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Resets;

using System.Runtime.ExceptionServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// Action to reset a character.
/// </summary>
public class ResetCharacterAction
{
    private readonly Player _player;
    private readonly NonPlayerCharacter? _npc;
    private readonly LogoutAction _logoutAction = new();
    private bool _automatic;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetCharacterAction"/> class.
    /// </summary>
    /// <param name="player">Player to reset.</param>
    /// <param name="npc">NPC which the player talks to to initiate the reset action.</param>
    public ResetCharacterAction(Player player, NonPlayerCharacter? npc = null)
    {
        this._player = player;
        this._npc = npc;
    }

    /// <summary>
    /// Reset specific character.
    /// </summary>
    public ValueTask ResetCharacterAsync()
        => this._player.RunPersistenceExclusiveAsync(() => this.ExecuteAsync(false));

    /// <summary>
    /// Gets the total experience a character has when it reaches the given level.
    /// A reset which starts above level 1 has to start with this amount; otherwise the
    /// character has to collect the experience of all lower levels again before the next
    /// level up, and the client's experience bar stays empty until then.
    /// </summary>
    /// <param name="gameContext">The game context with the experience table.</param>
    /// <param name="level">The level.</param>
    /// <returns>The total experience at the start of the level.</returns>
    internal static long GetExperienceForLevel(IGameContext gameContext, int level)
    {
        var experienceTable = gameContext.ExperienceTable;
        if (level <= 0 || experienceTable.Length == 0)
        {
            return 0;
        }

        return experienceTable[Math.Min(level, experienceTable.Length - 1)];
    }

    /// <summary>Executes a reset within the player's persistence lock.</summary>
    /// <param name="automatic">Whether this is an automatic attempt.</param>
    internal async ValueTask ExecuteAsync(bool automatic)
    {
        this._automatic = automatic;
        var resetFeature = this._player.GameContext.FeaturePlugIns.GetPlugIn<ResetFeaturePlugIn>();
        if (resetFeature is null)
        {
            await this.ShowMessageAsync(nameof(PlayerMessage.ResetNotEnabled)).ConfigureAwait(false);
            return;
        }

        if (this._player.PlayerState.CurrentState != PlayerState.EnteredWorld && this._npc is null)
        {
            await this.ShowMessageAsync(nameof(PlayerMessage.CantResetWithOpenedWindows)).ConfigureAwait(false);
            return;
        }

        if (this._player.Attributes is null || this._player.SelectedCharacter is null)
        {
            await this.ShowMessageAsync(nameof(PlayerMessage.NotEnteredTheGame)).ConfigureAwait(false);
            return;
        }

        var configuration = resetFeature.Configuration;
        if (configuration is null)
        {
            await this.ShowMessageAsync(nameof(PlayerMessage.ResetNotConfigured)).ConfigureAwait(false);
            return;
        }

        var resetProgression = ResetProgressionCalculator.Calculate(this.GetResetCount(), (int)this._player.Attributes[Stats.PointsPerReset], configuration);

        if (this._player.Level < resetProgression.RequiredLevel)
        {
            await this.ShowMessageAsync(nameof(PlayerMessage.RequiredLevelForReset), resetProgression.RequiredLevel).ConfigureAwait(false);
            return;
        }

        if (configuration.ResetLimit > 0 && resetProgression.NextResetCount > configuration.ResetLimit)
        {
            await this.ShowMessageAsync(nameof(PlayerMessage.MaximumResetsReached), configuration.ResetLimit).ConfigureAwait(false);
            return;
        }

        var entry = AutoResetFeaturePlugIn.Get(this._player)?.Find(this._player);
        if (automatic && (entry is not { Target: > 0 } || !AutoResetFeaturePlugIn.CanAutoReset(configuration, this.GetResetCount())))
        {
            return;
        }

        if (entry is { PendingSave: true })
        {
            await this._player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPending)).ConfigureAwait(false);
            return;
        }

        if (entry?.Preset is { } preset && !preset.CanApply(this._player, configuration, resetProgression.TotalPointsAfterReset))
        {
            entry.Target = 0;
            await this._player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPresetInvalid)).ConfigureAwait(false);
            return;
        }

        if (entry is not null && !configuration.ReplacePointsPerReset
            && this._player.SelectedCharacter.LevelUpPoints > int.MaxValue - resetProgression.PointsForReset)
        {
            entry.Target = 0;
            await this._player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetUnavailable)).ConfigureAwait(false);
            return;
        }

        var mutationStarted = false;
        ExceptionDispatchInfo? saveFailure = null;
        try
        {
            var requiredItems = await this.GetRequiredItemsToConsumeAsync(configuration, resetProgression.RequiredItemAmount).ConfigureAwait(false);
            if (requiredItems is null)
            {
                return;
            }

            if (this._player.Money < resetProgression.RequiredZen)
            {
                await this.ShowMessageAsync(nameof(PlayerMessage.NotEnoughMoneyForReset), resetProgression.RequiredZen).ConfigureAwait(false);
                return;
            }

            // Validation is complete. From here on an exception may leave fees or stats
            // changed, so require a confirmed save before another enrolled reset.
            mutationStarted = true;
            if (resetProgression.RequiredZen > 0 && !this._player.TryRemoveMoney(resetProgression.RequiredZen))
            {
                mutationStarted = false;
                await this.ShowMessageAsync(nameof(PlayerMessage.NotEnoughMoneyForReset), resetProgression.RequiredZen).ConfigureAwait(false);
                return;
            }

            foreach (var item in requiredItems)
            {
                await this._player.DestroyInventoryItemAsync(item).ConfigureAwait(false);
            }

            this._player.Attributes[Stats.Resets] = resetProgression.NextResetCount;
            this._player.Attributes[Stats.Level] = configuration.LevelAfterReset;
            this._player.SelectedCharacter.Experience = GetExperienceForLevel(this._player.GameContext, configuration.LevelAfterReset);
            this.UpdateStats(configuration, resetProgression);
            if (entry is not null)
            {
                entry.Preset?.Apply(this._player);
                if (resetProgression.NextResetCount >= entry.Target || resetProgression.NextResetCount == configuration.ResetLimit)
                {
                    entry.Target = 0;
                }

                var saved = false;
                try
                {
                    saved = await this._player.SaveProgressAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    saveFailure = ExceptionDispatchInfo.Capture(ex);
                }

                if (!saved)
                {
                    entry.Target = 0;
                    entry.PendingSave = true;
                    this._player.Logger.LogError(saveFailure?.SourceException, "Reset of {Player} is pending persistence", this._player);
                    await this._player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.AutoResetPending)).ConfigureAwait(false);

                    // The in-memory reset has already happened. Still refresh the client or
                    // perform the configured manual reset transition, without charging again.
                }
            }
        }
        catch (Exception)
        {
            if (entry is not null)
            {
                entry.Target = 0;
                entry.PendingSave = mutationStarted;
            }

            throw;
        }

        var homeGate = configuration.MoveHome ? await this.GetHomeGateAsync().ConfigureAwait(false) : null;
        if (configuration.LogOut)
        {
            if (homeGate is not null)
            {
                // The character enters the game at its saved position at the next selection.
                this.SetPosition(homeGate);
            }

            await this._logoutAction.LogoutAsync(this._player, LogoutType.BackToCharacterSelection).ConfigureAwait(false);
        }
        else
        {
            await this.UpdateClientStatsAsync(configuration).ConfigureAwait(false);
            // CharacterInformation enters the world on the client. Do not send it during an in-place reset.

            if (homeGate is not null)
            {
                // Setting the position alone would leave the player on its current map at the coordinates of the home map.
                await this._player.WarpToAsync(homeGate).ConfigureAwait(false);
            }
        }

        saveFailure?.Throw();
    }

    private async ValueTask ShowMessageAsync(string messageKey, params object?[] args)
    {
        if (this._automatic)
        {
            return;
        }

        var message = this._player.GetLocalizedMessage(messageKey, args);

        if (this._npc is null)
        {
            await this._player.ShowBlueMessageAsync(message).ConfigureAwait(false);
            return;
        }

        await this._player.InvokeViewPlugInAsync<IShowMessageOfObjectPlugIn>(p => p.ShowMessageOfObjectAsync(message, this._npc)).ConfigureAwait(false);
    }

    private int GetResetCount()
    {
        return (int)this._player.Attributes![Stats.Resets];
    }

    private async ValueTask<IList<Item>?> GetRequiredItemsToConsumeAsync(ResetConfiguration configuration, int requiredItemAmount)
    {
        if (requiredItemAmount <= 0 || configuration.RequiredResetItem is null)
        {
            return [];
        }

        if (this._player.Inventory is null)
        {
            return null;
        }

        var requiredDefinition = configuration.RequiredResetItem;
        var requiredItems = this._player.Inventory.Items
            .Where(item => item.Definition is { } definition
                           && definition.Group == requiredDefinition.Group
                           && definition.Number == requiredDefinition.Number)
            .Take(requiredItemAmount)
            .ToList();
        if (requiredItems.Count < requiredItemAmount)
        {
            await this.ShowMessageAsync(
                nameof(PlayerMessage.NotEnoughItemsForReset),
                requiredItemAmount,
                configuration.RequiredResetItem.Name).ConfigureAwait(false);
            return null;
        }

        return requiredItems;
    }

    private void UpdateStats(ResetConfiguration configuration, ResetProgression resetProgression)
    {
        if (configuration.ResetStats)
        {
            this._player.SelectedCharacter!.CharacterClass!.StatAttributes
                .Where(s => s.IncreasableByPlayer)
                .ForEach(s => this._player.Attributes![s.Attribute] = s.BaseValue);
        }

        if (configuration.ReplacePointsPerReset)
        {
            this._player.SelectedCharacter!.LevelUpPoints = resetProgression.TotalPointsAfterReset;
        }
        else
        {
            this._player.SelectedCharacter!.LevelUpPoints += resetProgression.PointsForReset;
        }
    }

    private async ValueTask<ExitGate?> GetHomeGateAsync()
    {
        var homeMapDef = this._player.SelectedCharacter!.CharacterClass!.HomeMap;
        if (homeMapDef is null)
        {
            return null;
        }

        var homeMap = await this._player.GameContext.GetMapAsync((ushort)homeMapDef.Number).ConfigureAwait(false);
        return homeMap?.SafeZoneSpawnGate;
    }

    private void SetPosition(ExitGate gate)
    {
        var landingPoint = gate.GetRandomPoint();
        this._player.SelectedCharacter!.PositionX = landingPoint.X;
        this._player.SelectedCharacter.PositionY = landingPoint.Y;
        this._player.SelectedCharacter.CurrentMap = gate.Map;
        this._player.Rotation = gate.Direction;
    }

    private async ValueTask UpdateClientStatsAsync(ResetConfiguration configuration)
    {
        if (configuration.ResetStats)
        {
            await this._player.InvokeViewPlugInAsync<IUpdateCharacterBaseStatsPlugIn>(p => p.UpdateCharacterBaseStatsAsync()).ConfigureAwait(false);
        }

        await this._player.InvokeViewPlugInAsync<IUpdateLevelPlugIn>(p => p.UpdateLevelAsync()).ConfigureAwait(false);
    }
}
