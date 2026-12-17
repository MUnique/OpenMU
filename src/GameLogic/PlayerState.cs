// <copyright file="PlayerState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The states of a player, used by the <see cref="ITrader.PlayerState"/>.
/// </summary>
/// <remarks>
/// Every state is created first, then <see cref="WireTransitions"/> declares the complete transition
/// graph in one table. Previously the transitions were split between inline lists and later
/// <c>Add</c> calls, so the declaration order decided whether a target state was already available.
/// </remarks>
public static class PlayerState
{
    static PlayerState()
    {
        WireTransitions();
    }

    /// <summary>
    /// Gets the finished state. When this state is active, the player session was saved and the player object can be safely removed from the game.
    /// </summary>
    public static State Finished { get; } = new(new Guid("AB24C7C4-4F37-40ED-B874-0F6C7984C471"))
    {
        Name = "Finished",
    };

    /// <summary>
    /// Gets the disconnected state. When this state is active, the player disconnected from the game, but his session is not saved yet.
    /// </summary>
    public static State Disconnected { get; } = new(new Guid("DE145F30-9A3A-4895-8B15-4F34F7D203F0"))
    {
        Name = "Disconnected",
    };

    /// <summary>
    /// Gets the entered world state. When this state is active, the player entered the world with one of his characters.
    /// </summary>
    public static State EnteredWorld { get; } = new(new Guid("83005EA6-7398-4D21-A51E-1E77B85CF6F0"))
    {
        Name = "Entered World",
    };

    /// <summary>
    /// Gets the dead state. When this state is active, the player has been killed with one of his characters.
    /// </summary>
    public static State Dead { get; } = new(new Guid("171CBF68-EE19-4C99-8B89-AA8A51AE9876"))
    {
        Name = "Dead",
    };

    /// <summary>
    /// Gets the character selection state. When this state is active, the character selection screen is shown.
    /// </summary>
    public static State CharacterSelection { get; } = new(new Guid("6EB2A8EA-1B86-4622-A513-18EB8F3FE512"))
    {
        Name = "Character Selection Screen",
    };

    /// <summary>
    /// Gets the authenticated state. When this state is active, the player has been successfully authenticated.
    /// </summary>
    public static State Authenticated { get; } = new(new Guid("4D1D2157-E2BB-48EF-9F19-E1892AC49E84"))
    {
        Name = "Authenticated",
    };

    /// <summary>
    /// Gets the login screen state. When this state is active, the login screen is shown to the player.
    /// </summary>
    public static State LoginScreen { get; } = new(new Guid("C59E7072-306F-47BF-A5A0-1C9DA38143C3"))
    {
        Name = "Login Screen",
    };

    /// <summary>
    /// Gets the initial state.
    /// </summary>
    public static State Initial { get; } = new(new Guid("D93BC463-810F-46B9-A9F3-8592A055705D"))
    {
        Name = "Initial State",
    };

    /// <summary>
    /// Gets the changing map state. When this state is active, the player left its previous map and
    /// the game client is loading the new one. It's left again when the client signals that it's
    /// ready, see <see cref="Player.ClientReadyAfterMapChangeAsync"/>.
    /// </summary>
    public static State ChangingMap { get; } = new(new Guid("FF660582-460C-4B69-9D99-F5EB156E83B9"))
    {
        Name = "Changing Map",
    };

    /// <summary>
    /// Gets the trade requested state. When this state is active, a player got requested by another player to open a trade.
    /// </summary>
    public static State TradeRequested { get; } = new(new Guid("E15623A1-D125-4327-AE6A-9F36C5744BC0"))
    {
        Name = "Trade Requested",
    };

    /// <summary>
    /// Gets the trade opened state. When this state is active, the player has a trade going on.
    /// </summary>
    public static State TradeOpened { get; } = new(new Guid("F4367C99-1F11-4D42-9ADF-AD4655F022A0"))
    {
        Name = "Trade Opened",
    };

    /// <summary>
    /// Gets the trade button pressed state. When this state is active, the player pressed its trade button to close his trade.
    /// </summary>
    public static State TradeButtonPressed { get; } = new(new Guid("706A9618-1C31-4357-8C1A-0AA71B4E89E9"))
    {
        Name = "Trade Button Pressed",
    };

    /// <summary>
    /// Gets the Monster dialog opened state. When this state is active, the player has opened a Monster dialog.
    /// </summary>
    public static State NpcDialogOpened { get; } = new(new Guid("B0DFD9AC-009C-496C-A1B9-C8D6C6BFE23F"))
    {
        Name = "NPC Dialog Opened",
    };

    /// <summary>
    /// Gets the party request state. When this state is active, the player has requested for party.
    /// </summary>
    public static State PartyRequest { get; } = new(new Guid("FD96D6EC-88F3-4B0C-ADFB-D5DDF1554C48"))
    {
        Name = "Party Requested",
    };

    /// <summary>
    /// Gets the guild request state. When this state is active, the player has requested for guild.
    /// TODO: set this state.
    /// </summary>
    public static State GuildRequest { get; } = new(new Guid("B8C69D28-4CEF-45CE-9D11-37576A97E116"))
    {
        Name = "Guild Requested",
    };

    /// <summary>
    /// Determines whether the state belongs to an interaction which has to be closed before the player
    /// can die or be forcibly placed.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns><c>true</c> if the state is an interaction state; otherwise, <c>false</c>.</returns>
    public static bool IsInteractionState(this State state)
    {
        return state == TradeRequested
            || state == TradeOpened
            || state == TradeButtonPressed
            || state == NpcDialogOpened
            || state == PartyRequest
            || state == GuildRequest;
    }

    /// <summary>
    /// Determines whether the state belongs to an open or requested trade.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns><c>true</c> if the state is a trade state; otherwise, <c>false</c>.</returns>
    public static bool IsTradeState(this State state)
    {
        return state == TradeRequested || state == TradeOpened || state == TradeButtonPressed;
    }

    /// <summary>
    /// Determines whether the state is <see cref="Disconnected"/> or <see cref="Finished"/>.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>
    ///   <c>true</c> if the state is <see cref="Disconnected"/> or <see cref="Finished"/>; otherwise, <c>false</c>.
    /// </returns>
    public static bool IsDisconnectedOrFinished(this State state)
    {
        return state == Disconnected || state == Finished;
    }

    /// <summary>
    /// Determines whether a player in this state is logged in: it passed the login screen and is not disconnected.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>
    ///   <c>true</c> if a player in this state is logged in; otherwise, <c>false</c>.
    /// </returns>
    public static bool IsLoggedIn(this State state)
    {
        return !state.IsWaitingForLogin() && !state.IsDisconnectedOrFinished();
    }

    /// <summary>
    /// Determines whether a player in this state has an opened trade.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>
    ///   <c>true</c> if a player in this state has an opened trade; otherwise, <c>false</c>.
    /// </returns>
    /// <remarks>
    /// The inventory of a trader is restored from a backup when the trade is cancelled, so it must
    /// not change by other means during the trade, e.g. by dropping or picking up items.
    /// </remarks>
    public static bool IsTradeOpened(this State state)
    {
        return state == TradeOpened || state == TradeButtonPressed;
    }

    /// <summary>
    /// Determines whether a player in this state can open a personal store, or buy or sell items through one.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>
    ///   <c>true</c> if a player in this state can take part in a personal store transaction; otherwise, <c>false</c>.
    /// </returns>
    /// <remarks>
    /// A trade or a crafting dialog keeps a backup of the inventory, which is restored when the trade is
    /// cancelled or the player disconnects. Items and zen which changed hands through a personal store in
    /// the meantime would be restored, too, and would be duplicated or lost.
    /// Pending party and guild requests are allowed, because they don't touch the inventory, and a player
    /// with an open store could otherwise be kept from selling by an unanswered request.
    /// </remarks>
    public static bool AllowsPersonalStoreTransactions(this State state)
    {
        return state == EnteredWorld || state == PartyRequest || state == GuildRequest;
    }

    /// <summary>
    /// Determines whether a player in this state waits for its login: it's connected, but didn't log in yet.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>
    ///   <c>true</c> if a player in this state waits for its login; otherwise, <c>false</c>.
    /// </returns>
    public static bool IsWaitingForLogin(this State state)
    {
        return state == Initial || state == LoginScreen;
    }

    /// <summary>
    /// Declares every transition which is allowed by the state machine.
    /// </summary>
    /// <remarks>
    /// A map change can be started while the player is in the world, while it's dead (respawn on
    /// another map) and while an NPC dialog is opened, because some NPCs warp the player.
    /// A player can log out back to the character selection at any time while it's in the game,
    /// so every in-game state has to be able to advance to the authenticated state.
    /// </remarks>
    private static void WireTransitions()
    {
        (State From, State[] To)[] transitions =
        [
            (Initial, [LoginScreen]),
            (LoginScreen, [Disconnected, Authenticated]),
            (Authenticated, [Disconnected, CharacterSelection]),
            (CharacterSelection, [Disconnected, EnteredWorld]),
            (EnteredWorld,
            [
                Disconnected,
                Dead,
                CharacterSelection,
                ChangingMap,
                NpcDialogOpened,
                PartyRequest,
                GuildRequest,
                TradeRequested,
                Authenticated,
            ]),
            (Dead, [Disconnected, EnteredWorld, ChangingMap, Authenticated]),
            (ChangingMap, [Disconnected, EnteredWorld, CharacterSelection, Authenticated]),
            (NpcDialogOpened, [Disconnected, Dead, EnteredWorld, ChangingMap, Authenticated]),
            (PartyRequest, [Disconnected, Dead, EnteredWorld, Authenticated]),
            (GuildRequest, [Disconnected, Dead, EnteredWorld, Authenticated]),
            (TradeRequested, [Disconnected, Dead, TradeOpened, EnteredWorld, Authenticated]),
            (TradeOpened, [Disconnected, Dead, TradeButtonPressed, EnteredWorld, Authenticated]),
            (TradeButtonPressed, [Disconnected, Dead, TradeOpened, EnteredWorld, Authenticated]),
            (Disconnected, [Finished]),
        ];

        foreach (var (state, possibleTransitions) in transitions)
        {
            state.PossibleTransitions = new List<State>(possibleTransitions);
        }
    }
}
