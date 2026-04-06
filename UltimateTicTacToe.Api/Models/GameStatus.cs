namespace UltimateTicTacToe.Api.Models;

/// <summary>
/// Tracks the mutable lobby status of a <see cref="GameRoom"/>.
/// Kept in sync with <see cref="GamePhase"/> (stored in the immutable GameState).
/// </summary>
public enum GameStatus
{
    WaitingForPlayers = 0,
    WaitingForNames   = 1,
    CountingDown      = 2,
    InProgress        = 3,
    Finished          = 4,
}
