namespace UltimateTicTacToe.Api.Models;

/// <summary>
/// The token a player places on the board.
/// Kept separate from <see cref="Player"/> which carries connection/lobby state.
/// </summary>
public enum PlayerSymbol
{
    X,
    O
}
