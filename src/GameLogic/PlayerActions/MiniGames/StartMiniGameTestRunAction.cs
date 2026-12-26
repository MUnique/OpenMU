// <copyright file="StartMiniGameTestRunAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.MiniGames;

using System.Globalization;
using System.Text.RegularExpressions;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.MiniGames;

/// <summary>
/// Action which brings a game master into a private test run of a mini game event:
/// the game master is moved into an own instance of the event level at once, without
/// ticket, entrance fee or level requirements, and the event starts at the requested time.
/// It's meant to try out how hard an event is with the own character and equipment,
/// without waiting for the schedule.
/// </summary>
/// <remarks>
/// The test run is the event level as configured (same monsters, waves and rewards), with
/// these differences: it's a separate game which other players can't enter, it isn't
/// announced (no global or event publisher messages, no bot chat), it doesn't save ranking
/// statistics, and it starts with a single participant.
/// </remarks>
public class StartMiniGameTestRunAction
{
    /// <summary>
    /// The longest supported time until a test run starts.
    /// </summary>
    public static readonly TimeSpan MaximumTimeUntilStart = TimeSpan.FromHours(1);

    private readonly EnterMiniGameAction _enterAction = new();

    /// <summary>
    /// Tries to start a test run of the event for the game master and to move them into it.
    /// The game master is told the level range of the entered event level and when it starts.
    /// </summary>
    /// <param name="player">The game master's player.</param>
    /// <param name="miniGameType">The type of the event.</param>
    /// <param name="gameLevel">The event level to test; <c>null</c> to take the level which matches the character.</param>
    /// <param name="timeUntilStart">The time until the event starts. The event needs at least one minute to start.</param>
    /// <returns><c>true</c> if the game master entered the test run; otherwise, <c>false</c>.</returns>
    public async ValueTask<bool> TryStartAsync(Player player, MiniGameType miniGameType, byte? gameLevel, TimeSpan timeUntilStart)
    {
        if (player.SelectedCharacter?.CharacterClass is null)
        {
            return false;
        }

        if (player.CurrentMiniGame is not null
            || player.GuildWarContext is { State: GuildWarState.Started or GuildWarState.Requested })
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TestRunNotPossibleNow)).ConfigureAwait(false);
            return false;
        }

        var source = SelectDefinition(player, miniGameType, gameLevel);
        if (source is null)
        {
            var eventName = GetEventName(miniGameType);
            if (gameLevel is { } level)
            {
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TestRunLevelNotFoundFormat), eventName, level).ConfigureAwait(false);
            }
            else
            {
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TestRunNoMatchingLevelFormat), eventName, player.Level).ConfigureAwait(false);
            }

            return false;
        }

        var definition = new GameMasterTestRunDefinition(source, GetEnterDuration(timeUntilStart));
        var sourceName = GetName(player, source);
        if (player.GameContext.MiniGames.TryGetRunningMiniGame(definition, player) is { } previousGame
            && !IsJoinableTestRun(previousGame))
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TestRunStillRunningFormat), sourceName).ConfigureAwait(false);
            return false;
        }

        var miniGame = await player.GameContext.MiniGames.GetOrCreateAsync(definition, player).ConfigureAwait(false);
        if (!IsJoinableTestRun(miniGame))
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.TestRunStillRunningFormat), sourceName).ConfigureAwait(false);
            return false;
        }

        var enterResult = await this._enterAction.EnterWithoutRequirementsAsync(player, miniGame.Definition, miniGame).ConfigureAwait(false);
        if (enterResult != EnterResult.Success)
        {
            player.Logger.LogInformation("Game master {player} couldn't enter the test run of {event}: {result}", player, source.Name.ValueInNeutralLanguage, enterResult);
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.MiniGameEnterFailed)).ConfigureAwait(false);
            return false;
        }

        var (minimumLevel, maximumLevel) = GetLevelRange(player, source);
        var startsIn = (miniGame.EnterEndsAtUtc + MiniGameContext.CountdownMessageDuration - DateTime.UtcNow).AtLeast(TimeSpan.Zero);
        player.Logger.LogInformation("Game master {player} entered a test run of {event}, which starts in {startsIn}.", player, source.Name.ValueInNeutralLanguage, startsIn);
        await player.ShowLocalizedBlueMessageAsync(
            source.RequiresMasterClass ? nameof(PlayerMessage.TestRunEnteredMasterClassFormat) : nameof(PlayerMessage.TestRunEnteredFormat),
            sourceName,
            minimumLevel,
            maximumLevel,
            FormatDuration(startsIn)).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Selects the definition of the event level to test.
    /// </summary>
    /// <param name="player">The game master's player.</param>
    /// <param name="miniGameType">The type of the event.</param>
    /// <param name="gameLevel">The requested event level; <c>null</c> to take the level which matches the character, like a player would enter it.</param>
    /// <returns>The definition, or <c>null</c> if there is no available one.</returns>
    internal static MiniGameDefinition? SelectDefinition(Player player, MiniGameType miniGameType, byte? gameLevel)
    {
        if (gameLevel is { } level)
        {
            return player.GameContext.Configuration.MiniGameDefinitions
                .FirstOrDefault(def => def.Type == miniGameType && def.GameLevel == level && def.IsAvailable());
        }

        // There is no event level 0, so this returns only a definition which matches the character.
        return player.GetSuitableMiniGameDefinition(miniGameType, 0);
    }

    /// <summary>
    /// Gets the duration of the entering phase, so that the event starts after the
    /// requested time: the entering phase is followed by the start countdown.
    /// Both phases have a minimum duration.
    /// </summary>
    /// <param name="timeUntilStart">The requested time until the event starts.</param>
    /// <returns>The duration of the entering phase.</returns>
    internal static TimeSpan GetEnterDuration(TimeSpan timeUntilStart)
    {
        var countdown = MiniGameContext.CountdownMessageDuration;
        return (timeUntilStart.AtMost(MaximumTimeUntilStart) - countdown).AtLeast(countdown);
    }

    /// <summary>
    /// Gets the level range of the event level which applies to the character class of the player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="definition">The definition of the event level.</param>
    /// <returns>The minimum and maximum character level.</returns>
    internal static (int Minimum, int Maximum) GetLevelRange(Player player, MiniGameDefinition definition)
    {
        return player.SelectedCharacter?.IsSpecialCharacter() is true
            ? (definition.MinimumSpecialCharacterLevel, definition.MaximumSpecialCharacterLevel)
            : (definition.MinimumCharacterLevel, definition.MaximumCharacterLevel);
    }

    private static bool IsJoinableTestRun(MiniGameContext miniGame)
    {
        // A game under the same key which isn't a test run is a real game of the game master,
        // e.g. a Doppelganger which they entered with a ticket. It's never taken over.
        return miniGame.Definition is GameMasterTestRunDefinition
               && miniGame is { IsDisposed: false, IsDisposing: false, State: MiniGameState.Open };
    }

    private static string FormatDuration(TimeSpan duration)
    {
        var totalSeconds = (int)Math.Ceiling(duration.TotalSeconds);
        return string.Create(CultureInfo.InvariantCulture, $"{totalSeconds / 60}:{totalSeconds % 60:00}");
    }

    private static string GetEventName(MiniGameType miniGameType)
    {
        // The configured names include the level (e.g. "Devil Square 1"), so the type is shown instead.
        return Regex.Replace(miniGameType.ToString(), "(?<=[a-z])(?=[A-Z])", " ", RegexOptions.None, TimeSpan.FromSeconds(1));
    }

    private static string GetName(Player player, MiniGameDefinition definition)
    {
        return definition.Name.GetTranslation(player.Culture) ?? definition.Type.ToString();
    }
}
