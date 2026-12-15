// <copyright file="GameMasterTestRunDefinition.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

/// <summary>
/// A transient copy of a mini game definition for a game master's private test run.
/// It plays like the original level - same entrance, monsters, change events and
/// rewards - but in an own game instance of the game master, which other players can't
/// enter and which isn't announced. The entering phase is sized so that the event starts
/// at the requested time, and a single participant is enough to start it.
/// </summary>
/// <remarks>
/// The copy is never added to the configuration and never persisted. The collections
/// are shared with the original definition and only read by the game.
/// </remarks>
public sealed class GameMasterTestRunDefinition : MiniGameDefinition
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GameMasterTestRunDefinition"/> class.
    /// </summary>
    /// <param name="source">The definition of the event level which is tested.</param>
    /// <param name="enterDuration">The duration of the entering phase.</param>
    public GameMasterTestRunDefinition(MiniGameDefinition source, TimeSpan enterDuration)
    {
        this.Source = source;
        this.Type = source.Type;
        this.Name = source.Name;
        this.Description = source.Description;
        this.IsActive = source.IsActive;
        this.IntroducedIn = source.IntroducedIn;
        this.GameLevel = source.GameLevel;
        this.MapCreationPolicy = MiniGameMapCreationPolicy.OnePerPlayer;
        this.EnterDuration = enterDuration;
        this.GameDuration = source.GameDuration;
        this.ExitDuration = source.ExitDuration;
        this.MaximumPlayerCount = source.MaximumPlayerCount;
        this.MinimumPlayerCount = 1;
        this.SaveRankingStatistics = false;
        this.RequiresMasterClass = source.RequiresMasterClass;
        this.MinimumCharacterLevel = source.MinimumCharacterLevel;
        this.MaximumCharacterLevel = source.MaximumCharacterLevel;
        this.MinimumSpecialCharacterLevel = source.MinimumSpecialCharacterLevel;
        this.MaximumSpecialCharacterLevel = source.MaximumSpecialCharacterLevel;
        this.TicketItemLevel = source.TicketItemLevel;
        this.EntranceFee = 0;
        this.ArePlayerKillersAllowedToEnter = source.ArePlayerKillersAllowedToEnter;
        this.AllowParty = source.AllowParty;
        this.Entrance = source.Entrance;
        this.TicketItem = source.TicketItem;
        this.FreeTicketItem = source.FreeTicketItem;
        this.Rewards = source.Rewards;
        this.SpawnWaves = source.SpawnWaves;
        this.ChangeEvents = source.ChangeEvents;
    }

    /// <summary>
    /// Gets the definition of the event level which is tested.
    /// </summary>
    public MiniGameDefinition Source { get; }
}
