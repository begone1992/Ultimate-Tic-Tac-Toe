using UltimateTicTacToe.Api.Models;

namespace UltimateTicTacToe.Api.Services;

public interface IGameService
{
    /// <summary>Creates a fresh game state for the given room.</summary>
    GameState CreateGame(string roomId);

    /// <summary>
    /// Attempts to apply a move. Returns <see cref="MoveResult.Success"/> with the
    /// new immutable state, or <see cref="MoveResult.Failure"/> with the rejection reason.
    /// The original <paramref name="state"/> is never mutated.
    /// </summary>
    MoveResult MakeMove(GameState state, int boardIndex, int cellIndex, PlayerSymbol player);

    /// <summary>
    /// Resets the board for a rematch, preserving names and scores from the
    /// previous game. The returned state has <see cref="GamePhase.WaitingForNames"/>
    /// cleared to <see cref="GamePhase.CountingDown"/> once the hub kicks off the
    /// countdown — callers apply the correct phase via a <c>with</c> expression.
    /// </summary>
    GameState ResetForRematch(GameState previous);
}
