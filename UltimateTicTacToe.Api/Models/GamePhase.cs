namespace UltimateTicTacToe.Api.Models;

/// <summary>
/// Describes the current lifecycle phase of a game room.
/// Sent as part of every GameState snapshot so the client always knows
/// which UI screen to display without needing additional round trips.
/// </summary>
public enum GamePhase
{
    /// <summary>Room created; waiting for the second player to join.</summary>
    WaitingForPlayers = 0,

    /// <summary>Both seats filled; waiting for both players to submit their names.</summary>
    WaitingForNames   = 1,

    /// <summary>Both names received; countdown (3 → 2 → 1) is in progress.</summary>
    CountingDown      = 2,

    /// <summary>Game is actively being played.</summary>
    InProgress        = 3,

    /// <summary>Game over (win or draw). Rematch voting may be in progress.</summary>
    Finished          = 4,
}
